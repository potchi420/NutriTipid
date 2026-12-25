#!/usr/bin/env python3
"""Static check of step 5 (meal planner on the server). No .NET SDK needed.

Checks: PlannerController is Student-only, every POST has [ValidateAntiForgeryToken] and the pages send the token,
every URL the pages call has an action, the JSON field names the API sends (camelCased properties of PlannerModels)
cover every field the page scripts read and every request field the scripts send has a property, the planner script
no longer generates anything, inline scripts parse (node --check), braces balance, usings, BOM and CRLF, and the
generated parity test matches its generator.
Usage: python3 tools/verify_step5.py
"""
import os, re, subprocess, sys, tempfile

WEB = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ROOT = os.path.dirname(WEB)
errors = []


def err(m):
    errors.append(m)


def read(path):
    full = path if os.path.isabs(path) else os.path.join(WEB, path)
    with open(full, "rb") as f:
        raw = f.read()
    if full.endswith((".cs", ".cshtml")):
        if not raw.startswith(b"\xef\xbb\xbf"):
            err(path + ": missing UTF-8 BOM")
        if b"\n" in raw.replace(b"\r\n", b""):
            err(path + ": has LF-only line endings")
    return raw.decode("utf-8-sig").replace("\r\n", "\n")


def strip_cs(t):
    t = re.sub(r'"(?:\\.|[^"\\\n])*"', '""', t)
    t = re.sub(r"'(?:\\.|[^'\\\n])'", "''", t)
    t = re.sub(r"//[^\n]*", "", t)
    return re.sub(r"/\*.*?\*/", "", t, flags=re.S)


def camel(n):
    return n[0].lower() + n[1:]


# ---------- 1. controller ----------
ctl = read("Controllers/PlannerController.cs")
if not re.search(r"\[Authorize\(Roles = AppRoles\.Student\)\]\s*public class PlannerController", ctl):
    err("PlannerController must be [Authorize(Roles = AppRoles.Student)]")
if "AllowAnonymous" in ctl:
    err("PlannerController has an anonymous action")
routes = set()
for m in re.finditer(r'((?:[ \t]*\[[^\n]+\]\n)+)[ \t]*public', ctl):
    block = m.group(1)
    for verb, route in re.findall(r'\[Http(Get|Post)\("([^"]+)"\)\]', block):
        routes.add((verb.upper(), "/" + route))
        if verb == "Post" and "ValidateAntiForgeryToken" not in block:
            err("POST " + route + " lacks [ValidateAntiForgeryToken]")
for need in (("GET", "/api/planner/current"), ("POST", "/api/planner/generate"), ("GET", "/api/planner/swap"),
             ("POST", "/api/planner/swap"), ("POST", "/api/planner/breakfast")):
    if need not in routes:
        err("missing endpoint %s %s" % need)

# ---------- 2. page scripts ----------
planner = read("Views/Planner/Index.cshtml")
onboard = read("Views/Profile/Onboard.cshtml")
for name, t in (("Planner", planner), ("Onboard", onboard)):
    if "@Html.AntiForgeryToken()" not in t or '"RequestVerificationToken"' not in t:
        err(name + " view does not render and send the antiforgery token")
    for verb, url in re.findall(r'api\("(GET|POST)", "(/api/planner/[a-z]+)', t):
        if (verb, url) not in routes:
            err("%s view calls %s %s which has no action" % (name, verb, url))
    for url in re.findall(r'fetch\("(/api/planner/[a-z]+)"', t):
        if ("POST", url) not in routes:
            err("%s view posts to %s which has no action" % (name, url))
script = max(re.findall(r"<script>(.*?)</script>", planner, re.S), key=len)
script_code = re.sub(r"/\*.*?\*/", "", script, flags=re.S)
for gone in ("buildDay", "buildPools", "shortlist", "dayEval", "budgetNeeded", "NutriTipidFoods.map", "Math.random"):
    if gone in script_code:
        err("planner script still generates in the browser: " + gone)
for key in ('"nutritipid-week"', '"nutritipid-first-plan"', "acc.onboarded = true", '"nutritipid-planner-prefs"'):
    if key not in script:
        err("planner script lost " + key)

# ---------- 3. JSON field names ----------
models = read("Models/PlannerModels.cs")
classes = {}
for m in re.finditer(r"public class (\w+)(?:\s*:\s*(\w+))?\s*\{(.*?)\n\}", models, re.S):
    props = {camel(p) for p in re.findall(r"public\s+[\w<>?\[\], ]+?\s+(\w+)\s*\{\s*get;", m.group(3))}
    if m.group(2):
        props |= classes.get(m.group(2), set())
    classes[m.group(1)] = props
api = {camel(p) for p in re.findall(r"public\s+[\w<>?\[\]]+\s+(\w+)\s*\{\s*get;",
                                    re.search(r"public class ApiResult\b.*?\n\}", read("Models/AdminModels.cs"), re.S).group(0))}


def need_fields(label, have, reads):
    missing = sorted(reads - have)
    if missing:
        err("page reads %s fields the server does not send: %s" % (label, missing))
    if not reads:
        err("no %s reads found, the check is out of date" % label)


def reads_of(pattern, text=script_code):
    return set(re.findall(pattern, text))


def fn(name):
    i = script_code.find("function " + name + "(")
    if i < 0:
        err("function %s not found in the planner script" % name)
        return ""
    j = script_code.find("\n  function ", i + 10)
    return script_code[i:j if j > 0 else None]


array = {"length", "forEach", "map", "slice", "indexOf", "join"}
need_fields("week", classes["WeekDto"], reads_of(r"\bdata\.(\w+)"))
need_fields("week messages", classes["WeekMessagesDto"], reads_of(r"\bmessages\.(\w+)"))
need_fields("boost", classes["BoostDto"], reads_of(r"\bboost\.(\w+)"))
need_fields("refs", classes["RefsDto"], reads_of(r"\bREF\.(\w+)"))
need_fields("row", classes["RowDto"], reads_of(r"\b(?:r|row0)\.(\w+)", fn("renderDay") + fn("openSwap") + fn("planView") + fn("totals")) - array - {"setAttribute", "appendChild", "className"})
meal = classes["MealDto"] | {"blocked"}
meal_reads = reads_of(r"\b(?:r|row0)\.dish\.(\w+)") | reads_of(r"\bm\.(\w+)", fn("planView") + fn("openDish")) | \
    reads_of(r"\bd\.(\w+)", fn("showCandidates") + fn("renderBoost") + fn("acceptSwap"))
need_fields("meal", meal, meal_reads)
need_fields("meal part", classes["PartDto"], reads_of(r"\bp\.(\w+)", fn("openDish")))
need_fields("base", classes["BaseDto"], reads_of(r"\.base\.(\w+)"))
need_fields("swap list", classes["SwapOptionsDto"], reads_of(r"\bres\.(\w+)", fn("showCandidates")))
need_fields("candidate", classes["CandidateDto"], reads_of(r"\bc\.(\w+)", fn("showCandidates")))
need_fields("result", api | classes["WeekDto"] | classes["SwapOptionsDto"] | {"notFound"}, reads_of(r"\bres\.(\w+)") - {"status", "json"})  # status, json: the fetch Response
amdr = reads_of(r'\["(protein|carb|fat)", "')
need_fields("amdr", classes["AmdrDto"], amdr)

# request bodies
sent = {"extraRice", "hold", "next"}
if "{ extraRice: extraRice, hold: holdSwitch, next: next }" not in script:
    err("choices() changed, update this check")
for url, cls in (("breakfast", "BreakfastRequest"), ("swap", "SwapRequest")):
    m = re.search(r'api\("POST", "/api/planner/%s", choices\(\{(.*?)\}\)\)' % url, script)
    if not m:
        err("no POST body found for " + url)
        continue
    keys = set(re.findall(r"(\w+):", m.group(1)))
    need_fields(url + " request", classes[cls] | classes["PlannerRequest"], keys | sent)
for keys in re.findall(r"generate\(\{(.*?)\}\)", script):
    need_fields("generate request", classes["GenerateRequest"] | classes["PlannerRequest"], set(re.findall(r"(\w+):", keys)) | sent)

# the bridge mirror has the shape of window.NutriTipidPlan()
view_keys = set(re.findall(r"(\w+):", fn("planView").split("return {")[1].split("};")[0]))
if view_keys != classes["PlanViewRow"]:
    err("PlanViewRow and planView() differ: %s" % sorted(view_keys ^ classes["PlanViewRow"]))

# ---------- 4. inline scripts parse ----------
bridge = read("Views/Shared/_SessionBridge.cshtml")
for name, t in (("Planner", planner), ("Onboard", onboard), ("_SessionBridge", bridge)):
    for i, src in enumerate(re.findall(r"<script>(.*?)</script>", t, re.S)):
        src = re.sub(r"@Html\.Raw\(\w+\)", "null", src).replace("@@", "@")
        with tempfile.NamedTemporaryFile("w", suffix=".js", delete=False, encoding="utf-8") as f:
            f.write(src)
            tmp = f.name
        r = subprocess.run(["node", "--check", tmp], capture_output=True, text=True)
        if r.returncode != 0:
            err("%s script %d does not parse: %s" % (name, i, r.stderr[:300]))
        os.unlink(tmp)

# ---------- 5. C# hygiene ----------
CS = ["Controllers/PlannerController.cs", "Controllers/ProfileController.cs", "Models/PlannerModels.cs",
      "Services/PlannerEngine.cs", "Services/PlannerService.cs", "Services/FoodBoardService.cs", "Program.cs"]
USING = [
    (r"\bAppDbContext\b", "NutriTipid.Web.Data"), (r"\bAppRoles\b", "NutriTipid.Web.Data"),
    (r"\bFoodSeed\b", "NutriTipid.Web.Data.Seed"),
    (r"\b(?:MealPlan|MealPlanDetail|SwapHistory|FoodItem|AppUser)\b", "NutriTipid.Web.Data.Entities"),
    (r"\b(?:WeekDto|ApiResult|PlannerRequest|ProfileMapper)\b", "NutriTipid.Web.Models"),
    (r"\b(?:PlannerService|NutritionService|FoodBoardService)\b", "NutriTipid.Web.Services"),
    (r"\b(?:ToListAsync|FirstOrDefaultAsync|AsNoTracking)\b", "Microsoft.EntityFrameworkCore"),
    (r"\bUserManager<", "Microsoft.AspNetCore.Identity"),
    (r"\bCultureInfo\b", "System.Globalization"),
]
for rel in CS:
    src = read(rel)
    code = strip_cs(src)
    for o, c in ("{}", "()", "[]"):
        if code.count(o) != code.count(c):
            err("%s: unbalanced %s%s" % (rel, o, c))
    ns = re.search(r"^namespace ([\w.]+);", src, re.M)
    own = ns.group(1) if ns else ""
    body = re.sub(r"^using [^\n]+;\n", "", code, flags=re.M)
    for pattern, name in USING:
        if re.search(pattern, body) and ("using %s;" % name) not in src and not own.startswith(name):
            err("%s: uses %s without 'using %s;'" % (rel, pattern, name))
if "AddScoped<PlannerService>" not in read("Program.cs"):
    err("PlannerService is not registered")

# ---------- 6. tests ----------
gen = os.path.join(ROOT, "tests", "NutriTipid.Tests", "PlannerParityTests.Generated.cs")
if not os.path.exists(gen):
    err("PlannerParityTests.Generated.cs is missing (run node gen/gen_planner.js)")
else:
    with open(gen, "rb") as f:
        before = f.read()
    r = subprocess.run(["node", "gen/gen_planner.js"], cwd=os.path.dirname(gen), capture_output=True, text=True)
    with open(gen, "rb") as f:
        after = f.read()
    if r.returncode != 0:
        err("gen_planner.js failed: " + r.stderr[:300])
    elif before != after:
        err("PlannerParityTests.Generated.cs was out of date (now regenerated)")

if errors:
    print("verify_step5: %d problem(s)" % len(errors))
    for e in errors:
        print("  - " + e)
    sys.exit(1)
print("verify_step5: all checks passed (%d endpoints)" % len(routes))
