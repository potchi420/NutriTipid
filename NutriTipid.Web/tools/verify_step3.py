#!/usr/bin/env python3
"""Static check of step 3 (profile and nutrition on the server). No .NET SDK needed.

Checks: every profile.js export has a C# member in NutritionService, the profile POST has antiforgery and the forms carry
the token, braces balance, usings cover the types used, the profile JSON field names equal the localStorage field names
found in profile.js / the profiler scripts, the test project is wired into the solution with matching GUIDs, and every
service method the generated parity tests call exists.
Usage: python3 tools/verify_step3.py
"""
import os, re, sys

WEB = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ROOT = os.path.dirname(WEB)
errors = []


def err(m):
    errors.append(m)


def read(path, check_format=True):
    full = path if os.path.isabs(path) else os.path.join(WEB, path)
    with open(full, "rb") as f:
        raw = f.read()
    if check_format and full.endswith((".cs", ".cshtml", ".csproj")):
        if full.endswith((".cs", ".cshtml")) and not raw.startswith(b"\xef\xbb\xbf"):
            err(path + ": missing UTF-8 BOM")
        if b"\r\n" not in raw:
            err(path + ": not CRLF")
        if raw.replace(b"\r\n", b"").find(b"\n") >= 0:
            err(path + ": mixed line endings")
    return raw.decode("utf-8-sig")


def strip_cs(t):
    """Remove comments and string/char literals so brace counting is honest."""
    t = re.sub(r'@"(?:[^"]|"")*"', '""', t)
    t = re.sub(r'"(?:\\.|[^"\\\n])*"', '""', t)
    t = re.sub(r"'(?:\\.|[^'\\\n])'", "''", t)
    t = re.sub(r"//[^\n]*", "", t)
    t = re.sub(r"/\*.*?\*/", "", t, flags=re.S)
    return t


def pascal(n):
    return n[0].upper() + n[1:]


# 1. every profile.js export has a C# member
js = read("wwwroot/assets/js/profile.js", False)
m = re.search(r"window\.NutriTipid\s*=\s*\{(.*?)\};", js, re.S)
exports = re.findall(r"^\s*(\w+)\s*:", m.group(1), re.M) if m else []
if len(exports) < 15:
    err("could not read the window.NutriTipid export list from profile.js (%d found)" % len(exports))
svc = read("Services/NutritionService.cs")
members = set(re.findall(r"public\s+(?:static\s+)?[\w<>?,\[\] ]+?\s+(\w+)\s*(?:\(|=>|\{)", svc))
for e in exports:
    if pascal(e) not in members:
        err("profile.js export %s has no NutritionService.%s" % (e, pascal(e)))
for h in ("referralParts", "round1", "KCAL_PER_KG"):
    pass
if "referralParts" in js and "ReferralParts" not in members:
    err("referralParts helper not ported")
if "singleton" not in read("Program.cs").lower() and "AddSingleton<NutritionService>" not in read("Program.cs"):
    err("Program.cs: NutritionService not registered as singleton")

# 2. antiforgery on POST, token in the forms
ctl = read("Controllers/ProfileController.cs")
for am in re.finditer(r"((?:\s*\[[^\]]+\])+)\s*public\s+(?:async\s+)?[\w<>?, ]+\s+(\w+)\(", ctl):
    block, action = am.group(1), am.group(2)
    if re.search(r"\[Http(Post|Put|Delete|Patch)\b", block) and "ValidateAntiForgeryToken" not in block:
        err("ProfileController." + action + ": POST without [ValidateAntiForgeryToken]")
if '[HttpPost("api/profile")]' not in ctl or '[HttpGet("api/profile")]' not in ctl:
    err("ProfileController: api/profile GET and POST routes missing")
if "[Authorize(Roles = AppRoles.Student)]" not in ctl:
    err("ProfileController: Student role gate missing")
for v in ("Views/Profile/Onboard.cshtml", "Views/Profile/Profiler.cshtml"):
    t = read(v)
    if "@Html.AntiForgeryToken()" not in t:
        err(v + ": no antiforgery token input")
    if 'fetch("/api/profile"' not in t or '"RequestVerificationToken"' not in t:
        err(v + ": does not POST /api/profile with the RequestVerificationToken header")
    if t.find("saveToServer(rec)") > t.find('localStorage.setItem("nutritipid-profile"'):
        err(v + ": localStorage write comes before the server save")

# 3. braces balanced
for f in ("Services/NutritionService.cs", "Controllers/ProfileController.cs", "Models/ProfileModels.cs", "Program.cs",
          os.path.join(ROOT, "tests/NutriTipid.Tests/ParityTests.Generated.cs")):
    t = strip_cs(read(f))
    for a, b in ("{}", "()", "[]"):
        if t.count(a) != t.count(b):
            err("%s: unbalanced %s%s (%d vs %d)" % (os.path.basename(f), a, b, t.count(a), t.count(b)))

# 4. usings for the types used
NEED = {
    "Services/NutritionService.cs": [("CultureInfo", "using System.Globalization;"), ("Regex", "using System.Text.RegularExpressions;")],
    "Controllers/ProfileController.cs": [
        ("CultureInfo", "using System.Globalization;"), ("Authorize", "using Microsoft.AspNetCore.Authorization;"),
        ("UserManager", "using Microsoft.AspNetCore.Identity;"), ("Controller", "using Microsoft.AspNetCore.Mvc;"),
        ("FirstOrDefaultAsync", "using Microsoft.EntityFrameworkCore;"), ("AppRoles", "using NutriTipid.Web.Data;"),
        ("UserProfile", "using NutriTipid.Web.Data.Entities;"), ("ProfileDto", "using NutriTipid.Web.Models;"),
        ("NutritionService", "using NutriTipid.Web.Services;")],
    "Models/ProfileModels.cs": [("CultureInfo", "using System.Globalization;"), ("JsonPropertyName", "using System.Text.Json.Serialization;"),
                                ("UserProfile", "using NutriTipid.Web.Data.Entities;")],
    "Program.cs": [("NutritionService", "using NutriTipid.Web.Services;")],
}
for f, needs in NEED.items():
    t = read(f)
    for tok, use in needs:
        if re.search(r"\b" + tok + r"\b", strip_cs(t)) and use not in t:
            err("%s: uses %s but lacks '%s'" % (f, tok, use))
bridge = read("Views/Shared/_SessionBridge.cshtml")
for use in ("@using NutriTipid.Web.Models", "@using System.Text.Json", "@using Microsoft.EntityFrameworkCore"):
    if use not in bridge:
        err("_SessionBridge.cshtml: missing " + use)
if "PKEY" not in bridge or 'removeItem(PKEY)' not in bridge:
    err("_SessionBridge.cshtml: profile key handling missing")

# 5. JSON field names == localStorage field names
dto = read("Models/ProfileModels.cs")
dto_body = dto[dto.index("class ProfileDto"):dto.index("class ProfileResult")]
json_names = re.findall(r'JsonPropertyName\("(\w+)"\)', dto_body)
for v in ("Views/Profile/Profiler.cshtml", "Views/Profile/Onboard.cshtml"):
    t = read(v)
    mm = re.search(r"var rec = \{(.*?)\n    \};", t, re.S)
    if not mm:
        err(v + ": cannot find the profile record literal")
        continue
    keys = re.findall(r"(?:^|[\s,{])(\w+):", mm.group(1))
    # keys of the object literal only (values like NutriTipid.goalFromTarget( ... ) contain no "name:")
    if sorted(keys) != sorted(json_names):
        err("%s: localStorage keys %s != DTO JSON names %s" % (v, sorted(keys), sorted(json_names)))
# and every key the other page scripts read off the profile exists in the DTO
reads = set()
for f in ("wwwroot/assets/js/profile.js", "wwwroot/assets/js/assistant.js", "wwwroot/assets/js/clinic.js",
          "Views/Planner/Index.cshtml", "Views/Dashboard/Index.cshtml", "Views/Progress/Index.cshtml"):
    t = read(f, False)
    for v in re.findall(r"\b(?:saved|savedP|p|prof|profile)\.(\w+)", t):
        reads.add(v)
for k in sorted(reads & {"age", "sex", "weight", "weightUnit", "height", "heightUnit", "activity", "activityLabel", "targetKg",
                         "goal", "budget", "conditions", "allergies", "consent" }):
    if k not in json_names:
        err("page scripts read profile." + k + " but the DTO has no such field")

# 6. solution + test project
sln = read(os.path.join(ROOT, "NutriTipid.sln"), False)
tp = re.search(r'Project\("\{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC\}"\) = "NutriTipid.Tests", "tests\\NutriTipid.Tests\\NutriTipid.Tests.csproj", "(\{[0-9A-F-]+\})"', sln)
if not tp:
    err("NutriTipid.sln: test project entry missing")
else:
    g = tp.group(1)
    for c in ("Debug", "Release"):
        for k in ("ActiveCfg", "Build.0"):
            if "%s.%s|Any CPU.%s = %s|Any CPU" % (g, c, k, c) not in sln:
                err("NutriTipid.sln: missing %s %s config for the test project" % (c, k))
    guids = re.findall(r"\{[0-9A-F]{8}-[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{12}\}", sln)
    for gg in set(guids):
        pass
    projs = re.findall(r'^Project\("\{[^}]+\}"\) = "[^"]+", "[^"]+", "(\{[^}]+\})"', sln, re.M)
    if len(projs) != len(set(projs)):
        err("NutriTipid.sln: duplicate project GUIDs")
cs = read(os.path.join(ROOT, "tests/NutriTipid.Tests/NutriTipid.Tests.csproj"), False)
for needle in ('Version="17.11.1"', 'Version="2.9.2"', 'Version="2.8.2"', "net8.0", r"..\..\NutriTipid.Web\NutriTipid.Web.csproj"):
    if needle not in cs:
        err("test csproj lacks " + needle)

# 7. generated tests only call service members that exist
gen = read(os.path.join(ROOT, "tests/NutriTipid.Tests/ParityTests.Generated.cs"))
called = set(re.findall(r"_n\.(\w+)", gen))
for c in sorted(called):
    if c not in members:
        err("ParityTests.Generated.cs calls _n.%s, not in NutritionService" % c)
for e in exports:
    if pascal(e) not in called and e not in ("allergenGroups", "allergenHints"):
        err("parity tests never call %s" % pascal(e))
if len(re.findall(r"\[Fact\]", gen)) < 15:
    err("fewer than 15 generated parity cases")

# 8. no localStorage reads left in the service, no DB
if re.search(r"DbContext|localStorage", strip_cs(svc)):
    err("NutritionService must stay pure (no DbContext/localStorage)")

if errors:
    print("FAILED (%d)" % len(errors))
    for e in errors:
        print(" -", e)
    sys.exit(1)
print("verify_step3: all checks passed (%d profile.js exports, %d parity cases)" % (len(exports), len(re.findall(r"\[Fact\]", gen))))
