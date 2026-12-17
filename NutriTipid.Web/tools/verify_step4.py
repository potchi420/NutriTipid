#!/usr/bin/env python3
"""Static check of step 4 (admin food board and console on the database). No .NET SDK needed.

Checks: Admin controller role gate and antiforgery on every POST, the views send the token header on every call, no
leftover reads or writes of the old admin localStorage keys (only the bridge cleanup may name them), the JSON field
names the C# side sends equal the fields board.js, the planner, the assistant and the two admin pages read, every
endpoint the pages call exists, inline page scripts parse (node --check), braces balance, usings cover the types used,
BOM and CRLF on .cs/.cshtml, and the test project covers the rule helpers.
Usage: python3 tools/verify_step4.py
"""
import os, re, subprocess, sys, tempfile

WEB = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ROOT = os.path.dirname(WEB)
errors = []


def err(m):
    errors.append(m)


def read(path, fmt=True):
    full = path if os.path.isabs(path) else os.path.join(WEB, path)
    with open(full, "rb") as f:
        raw = f.read()
    if fmt and full.endswith((".cs", ".cshtml")):
        if not raw.startswith(b"\xef\xbb\xbf"):
            err(path + ": missing UTF-8 BOM")
        if b"\r\n" not in raw:
            err(path + ": not CRLF")
        if raw.replace(b"\r\n", b"").find(b"\n") >= 0:
            err(path + ": mixed line endings")
    return raw.decode("utf-8-sig").replace("\r\n", "\n")


def strip_cs(t):
    t = re.sub(r'@"(?:[^"]|"")*"', '""', t)
    t = re.sub(r'"(?:\\.|[^"\\\n])*"', '""', t)
    t = re.sub(r"'(?:\\.|[^'\\\n])'", "''", t)
    t = re.sub(r"//[^\n]*", "", t)
    t = re.sub(r"/\*.*?\*/", "", t, flags=re.S)
    return t


def camel(n):
    return n[0].lower() + n[1:]


def class_props(src, cls):
    m = re.search(r"public class " + cls + r"\b[^{]*\{(.*?)\n\}", src, re.S)
    if not m:
        err("class " + cls + " not found")
        return set()
    return {camel(p) for p in re.findall(r"public\s+[\w<>?,\s\[\]]+?\s+(\w+)\s*\{\s*get;", m.group(1))}


# ---------- 1. controllers ----------
adm = read("Controllers/AdminController.cs")
if not re.search(r"\[Authorize\(Roles = AppRoles\.Admin\)\]\s*public class AdminController", adm):
    err("AdminController must be [Authorize(Roles = AppRoles.Admin)]")
foods = read("Controllers/FoodsController.cs")
if not re.search(r"\[Authorize\]\s*public class FoodsController", foods):
    err("FoodsController must be [Authorize]")
routes = {}
for cname, t in (("Admin", adm), ("Foods", foods)):
    for am in re.finditer(r"((?:\s*\[[^\]]+\])+)\s*public\s+(?:async\s+)?[\w<>?, ]+\s+(\w+)\(", t):
        block, action = am.group(1), am.group(2)
        hm = re.search(r'\[Http(Get|Post)\("([^"]+)"\)\]', block)
        if not hm:
            continue
        verb, route = hm.group(1), hm.group(2)
        routes[(verb.upper(), re.sub(r"\{(\w+)(?::\w+)?\}", "{id}", route))] = action
        if verb == "Post" and "ValidateAntiForgeryToken" not in block:
            err(cname + "Controller: POST " + action + " lacks [ValidateAntiForgeryToken]")
posts = [r for (v, r) in routes if v == "POST"]
if len(posts) < 9:
    err("expected at least 9 admin POST endpoints, found %d" % len(posts))
for need in (("GET", "api/admin/board"), ("GET", "api/admin/accounts"), ("GET", "api/admin/logs"), ("GET", "api/foods")):
    if need not in routes:
        err("missing endpoint " + " ".join(need))

# ---------- 2. views call real endpoints with the token ----------
VIEWS = ("Views/Admin/Index.cshtml", "Views/Admin/Console.cshtml")
for rel in VIEWS:
    t = read(rel)
    if t.count("fetch(") != 1:
        err(rel + ": expected exactly one fetch( (inside the api helper), found %d" % t.count("fetch("))
    if '"RequestVerificationToken"' not in t or "__RequestVerificationToken" not in t:
        err(rel + ": api helper does not send the antiforgery token header")
    for m in re.finditer(r'api\("(GET|POST)",\s*"(/api/[^"]*)"((?:\s*\+\s*[\w.]+\s*\+\s*"[^"]*")*)', t):
        verb, url, rest = m.group(1), m.group(2), m.group(3)
        key = (verb, (url.lstrip("/") + ("{id}" + "".join(re.findall(r'"([^"]*)"\s*$', rest.strip()) or [""]) if rest else "")))
        if rest:
            tail = re.findall(r'"([^"]*)"', rest)
            key = (verb, url.lstrip("/") + "{id}" + (tail[-1] if tail else ""))
        if key not in routes:
            err(rel + ": calls " + verb + " " + key[1] + " but no controller action has that route")
    # old keys
adm_head = read("Views/Shared/_AdminHeader.cshtml")
if "@Html.AntiForgeryToken()" not in adm_head:
    err("_AdminHeader.cshtml no longer renders the antiforgery token the admin scripts read")

# ---------- 3. old localStorage keys ----------
OLD = ("nutritipid-usermeta", "nutritipid-deactivated", "nutritipid-deleted", "nutritipid-pricehistory")
for base in ("Views", "wwwroot/assets/js"):
    for root, _, files in os.walk(os.path.join(WEB, base)):
        for fn in files:
            if not fn.endswith((".cshtml", ".js")):
                continue
            rel = os.path.relpath(os.path.join(root, fn), WEB).replace(os.sep, "/")
            t = read(rel, False)
            for k in OLD:
                if k in t and rel != "Views/Shared/_SessionBridge.cshtml":
                    err(rel + ": still names " + k)
bridge = read("Views/Shared/_SessionBridge.cshtml")
for k in OLD:
    if 'localStorage.removeItem' not in bridge or k not in bridge:
        err("bridge does not clean up " + k)
for fn in ("setPrice", "toggleActive", "toggleDeactivated", "addExtra", "setDishMeta", "updateExtra", "addAllergen", "removeAllergen"):
    if re.search(r"\b" + fn + r"\b", read("wwwroot/assets/js/board.js", False)):
        err("board.js still has the writer " + fn)
for rel in VIEWS:
    t = read(rel)
    for w in re.findall(r"localStorage\.(?:setItem|removeItem)\(\s*\"([\w-]+)\"", t):
        err(rel + ": still writes localStorage key " + w)

# ---------- 4. JSON field names ----------
models = read("Models/AdminModels.cs")
P = {c: class_props(models, c) for c in (
    "ApiResult", "BoardDish", "BoardAllergen", "BoardSnapshot", "ClientBoard", "ClientPriceBoard", "ClientExtras",
    "ClientExtraDish", "ClientMetas", "ClientMeta", "ClientAllergens", "AccountRow", "PriceLogRow", "AccessLogRow", "LogsData")}
if P["ApiResult"] != {"ok", "message", "field", "data"}:
    err("ApiResult fields are %s, want ok/message/field/data" % sorted(P["ApiResult"]))
if P["ClientBoard"] != {"priceboard", "dishes", "dishmeta", "allergens"}:
    err("ClientBoard fields %s do not match the four bridge keys" % sorted(P["ClientBoard"]))
bridge_keys = set(re.findall(r'(\w+):\s*"nutritipid-(\w+)"', bridge))
if {a for a, b in bridge_keys} != {"priceboard", "dishes", "dishmeta", "allergens"} or any(a != b for a, b in bridge_keys):
    err("bridge KEYS do not map the four board keys: %s" % sorted(bridge_keys))

board_js = read("wwwroot/assets/js/board.js", False)
# board.js reads
reads_b = set(re.findall(r"\bb\.(\w+)", board_js))          # priceboard
reads_a = set(re.findall(r"\ba\.(\w+)", board_js))          # allergens store
reads_d = set(re.findall(r"\bd\.(\w+)", board_js))          # dishes store
reads_m = set(re.findall(r"\bm\.(\w+)", board_js))          # dishmeta store
if not reads_b <= P["ClientPriceBoard"] | {"v"}:
    err("board.js reads priceboard fields the server does not send: %s" % sorted(reads_b - P["ClientPriceBoard"]))
if not reads_a <= P["ClientAllergens"]:
    err("board.js reads allergens fields the server does not send: %s" % sorted(reads_a - P["ClientAllergens"]))
if not reads_d <= P["ClientExtras"]:
    err("board.js reads dishes fields the server does not send: %s" % sorted(reads_d - P["ClientExtras"]))
if not reads_m <= P["ClientMetas"]:
    err("board.js reads dishmeta fields the server does not send: %s" % sorted(reads_m - P["ClientMetas"]))
for need, have, nm in (({"prices", "inactive", "v"}, P["ClientPriceBoard"], "priceboard"), ({"list", "v"}, P["ClientAllergens"], "allergens"),
                       ({"edits", "v"}, P["ClientMetas"], "dishmeta"), ({"extras"}, P["ClientExtras"], "dishes")):
    if need - have:
        err("%s JSON lacks %s" % (nm, sorted(need - have)))

def slice_after(text, marker, n):
    i = text.find(marker)
    if i < 0:
        err("marker not found: " + marker)
        return ""
    return text[i:i + n]

planner = read("Views/Planner/Index.cshtml", False)
assistant = read("wwwroot/assets/js/assistant.js", False)
OPTIONAL = {"serving", "grams", "method", "source"}
meta_reads = set(re.findall(r"\bm\.(\w+)", slice_after(planner, "var m = NutriTipidBoard.metaOf", 420))) | \
             set(re.findall(r"\bm\.(\w+)", slice_after(assistant, "var m = B.metaOf", 420)))
if not meta_reads or not meta_reads <= P["ClientMeta"]:
    err("planner/assistant read dishmeta fields the server does not send: %s" % sorted(meta_reads - P["ClientMeta"]))
extra_reads = set(re.findall(r"\bd\.(\w+)", slice_after(planner, "NutriTipidBoard.extraDishes().forEach", 520))) | \
              set(re.findall(r"\bx\.(\w+)", slice_after(assistant, "B.extraDishes().forEach", 360)))
if not extra_reads or not extra_reads <= (P["ClientExtraDish"] | OPTIONAL):
    err("planner/assistant read extra-dish fields the server does not send: %s" % sorted(extra_reads - P["ClientExtraDish"] - OPTIONAL))

idx = read("Views/Admin/Index.cshtml")
dl = slice_after(idx, "function dishList()", 700)
row_in = set(re.findall(r"\bd\.(\w+)", dl.split("return {")[0])) if "return {" in dl else set()
row_in = set(re.findall(r"\bd\.(\w+)", dl))
if not row_in <= P["BoardDish"]:
    err("Index.cshtml dishList reads board fields the server does not send: %s" % sorted(row_in - P["BoardDish"]))
for w in ("id", "key", "name", "price", "kcal", "protein", "cat", "rawCat", "al", "nsrc", "active", "base"):
    if w not in P["BoardDish"]:
        err("BoardDish lacks " + w)
al_reads = set(re.findall(r"\bitem\.(\w+)", idx))
if not al_reads <= P["BoardAllergen"]:
    err("Index.cshtml reads allergen fields the server does not send: %s" % sorted(al_reads - P["BoardAllergen"]))
for fld in ("dishes", "allergens"):
    if fld not in P["BoardSnapshot"] or ("res.data." + fld) not in idx:
        err("board snapshot field " + fld + " is not wired between server and Index.cshtml")

con = read("Views/Admin/Console.cshtml")
acct_in = set(re.findall(r"\bu\.(\w+)", slice_after(con, "function takeAccounts", 420)))
if not acct_in <= P["AccountRow"]:
    err("Console.cshtml reads account fields the server does not send: %s" % sorted(acct_in - P["AccountRow"]))
hist = slice_after(con, "function renderHistory", 1100)
pr = set(re.findall(r"\ben\.(\w+)", hist))
if not pr <= P["PriceLogRow"]:
    err("Console.cshtml reads price log fields the server does not send: %s" % sorted(pr - P["PriceLogRow"]))
acc = slice_after(con, "function renderAccess", 1200)
ar = set(re.findall(r"\ben\.(\w+)", acc))
if not ar <= P["AccessLogRow"]:
    err("Console.cshtml reads access log fields the server does not send: %s" % sorted(ar - P["AccessLogRow"]))
for w in ("priceHistory", "access"):
    if w not in P["LogsData"] or ("d." + w) not in con:
        err("logs field " + w + " not wired")
for rel in VIEWS:
    t = read(rel)
    for w in set(re.findall(r"\bres\.(\w+)", t)):
        if w not in P["ApiResult"] and w != "json":
            err(rel + ": reads res." + w + " which ApiResult does not send")

# ---------- 5. inline scripts parse ----------
def inline_scripts(t):
    out = []
    for m in re.finditer(r"<script>(.*?)</script>", t, re.S):
        out.append(m.group(1).replace("@@", "@").replace("@Html.Raw(boardJson)", "null"))
    return out

for rel in VIEWS + ("Views/Shared/_SessionBridge.cshtml",):
    for i, src in enumerate(inline_scripts(read(rel))):
        with tempfile.NamedTemporaryFile("w", suffix=".js", delete=False, encoding="utf-8") as f:
            f.write(src.replace("@Html.Raw(accountJson)", "null").replace("@Html.Raw(profileJson)", "null"))
            tmp = f.name
        try:
            r = subprocess.run(["node", "--check", tmp], capture_output=True, text=True)
            if r.returncode != 0:
                err(rel + " script %d does not parse: %s" % (i, r.stderr.strip().splitlines()[-1] if r.stderr.strip() else r.returncode))
        except FileNotFoundError:
            print("note: node not found, skipped JS syntax check")
            break
        finally:
            os.unlink(tmp)
    t = read(rel)
    for sm in re.finditer(r"<script>(.*?)</script>", t, re.S):
        body = sm.group(1)
        if rel.endswith("_SessionBridge.cshtml"):
            body = body.replace("@Html.Raw(", "")
        if re.search(r"(?<!@)@(?![@{(])[A-Za-z]", body.replace("@Html.Raw", "")):
            err(rel + ": unescaped @ inside a script block")
try:
    r = subprocess.run(["node", "--check", os.path.join(WEB, "wwwroot/assets/js/board.js")], capture_output=True, text=True)
    if r.returncode != 0:
        err("board.js does not parse: " + r.stderr.strip())
except FileNotFoundError:
    pass

# ---------- 6. C# hygiene ----------
CS = ["Controllers/AdminController.cs", "Controllers/FoodsController.cs", "Models/AdminModels.cs", "Services/BoardRules.cs",
      "Services/AccountRules.cs", "Services/FoodBoardService.cs", "Services/AccountAdminService.cs", "Services/SessionGuard.cs", "Program.cs"]
USING = [
    (r"\bAppDbContext\b", "NutriTipid.Web.Data"), (r"\bAppRoles\b", "NutriTipid.Web.Data"),
    (r"\b(FoodItem|FoodNutrient|FoodAllergen|Allergy|PriceHistory|AppUser|FoodCategory|FoodSource|Nutrient)\b(?!\s*[={])", "NutriTipid.Web.Data.Entities"),
    (r"\bFoodSeed\b", "NutriTipid.Web.Data.Seed"),
    (r"\b(ApiResult|DishRequest|BoardDish|BoardSnapshot|ClientBoard|AccountRow|LogsData|PriceRequest|ActiveRequest|NameRequest|RoleRequest)\b", "NutriTipid.Web.Models"),
    (r"\b(FoodBoardService|AccountAdminService|BoardRules|AccountRules|SessionGuard)\b", "NutriTipid.Web.Services"),
    (r"\bUserManager<", "Microsoft.AspNetCore.Identity"),
    (r"\.(ToListAsync|FirstOrDefaultAsync|AnyAsync|Include|AsNoTracking|AsSplitQuery|ExecuteSqlRawAsync|BeginTransactionAsync)\(", "Microsoft.EntityFrameworkCore"),
    (r"\bJsonSerializerOptions\b", "System.Text.Json"),
    (r"\bJsonIgnore\b", "System.Text.Json.Serialization"),
    (r"\bClaimTypes\b", "System.Security.Claims"),
    (r"\bNumberStyles\b", "System.Globalization"),
    (r"\bCookieValidatePrincipalContext\b", "Microsoft.AspNetCore.Authentication.Cookies"),
    (r"\bSignOutAsync\b", "Microsoft.AspNetCore.Authentication"),
    (r"\[Authorize", "Microsoft.AspNetCore.Authorization"),
    (r"\b(Controller|IActionResult|HttpGet|HttpPost|FromBody|FromQuery|ValidateAntiForgeryToken)\b", "Microsoft.AspNetCore.Mvc"),
    (r"\bIdentityConstants\b", "Microsoft.AspNetCore.Identity"),
]
for rel in CS:
    t = read(rel)
    code = strip_cs(t)
    if code.count("{") != code.count("}"):
        err("%s: braces unbalanced (%d open, %d close)" % (rel, code.count("{"), code.count("}")))
    if code.count("(") != code.count(")"):
        err("%s: parentheses unbalanced" % rel)
    own_ns = re.search(r"namespace\s+([\w.]+)", t)
    for pat, ns in USING:
        if re.search(pat, code) and ("using " + ns + ";") not in t and not (own_ns and own_ns.group(1) == ns):
            # class names defined in the same file do not need their own namespace
            defined = set(re.findall(r"public (?:static )?class (\w+)", t))
            hit = set(m if isinstance(m, str) else m for m in re.findall(pat, code))
            if not (hit and all(h in defined for h in hit if isinstance(h, str))):
                err("%s: uses a type from %s without the using" % (rel, ns))
# interface of the pure rules the tests call
rules = read("Services/BoardRules.cs") + read("Services/AccountRules.cs")
members = set(re.findall(r"public static [\w<>?,()\s]+?\s+(\w+)\(", rules)) | set(re.findall(r"public const \w+ (\w+)", rules))
for tf in ("BoardRulesTests.cs", "AccountRulesTests.cs"):
    tt = read(os.path.join(ROOT, "tests", "NutriTipid.Tests", tf))
    for cls, name in re.findall(r"\b(BoardRules|AccountRules)\.(\w+)", tt):
        if name not in members:
            err(tf + ": calls %s.%s which does not exist" % (cls, name))
    if tt.count("[Fact]") + tt.count("[Theory]") < 6:
        err(tf + ": fewer than 6 tests")

# program wiring
prog = read("Program.cs")
for needle in ("ValidationInterval = TimeSpan.FromMinutes(1)", "SessionGuard.RejectInactiveAsync", "AddScoped<FoodBoardService>", "AddScoped<AccountAdminService>"):
    if needle not in prog:
        err("Program.cs lacks: " + needle)
svc = read("Services/AccountAdminService.cs")
if svc.count("UpdateSecurityStampAsync") < 3:
    err("AccountAdminService must update the security stamp on role change, deactivate and remove")
for need in ("SelfDeactivateError", "SelfRemoveError", "SelfRoleError"):
    if need not in svc:
        err("AccountAdminService does not apply " + need)
fb = read("Services/FoodBoardService.cs")
for need in ("PriceHistories.Add", "UpdatedBy = adminId", "FoodAllergens.AnyAsync", "UserAllergies.AnyAsync", "IsActive = active"):
    if need not in fb:
        err("FoodBoardService lacks: " + need)

if errors:
    print("verify_step4: %d problem(s)" % len(errors))
    for e in errors:
        print("  - " + e)
    sys.exit(1)
print("verify_step4: all checks passed (%d admin POST endpoints, %d GET endpoints)" % (len(posts), len([1 for v, r in routes if v == "GET" and "api" in r])))
