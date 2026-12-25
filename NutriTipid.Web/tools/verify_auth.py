#!/usr/bin/env python3
"""Static check of the Identity wiring (no .NET SDK needed).

Checks: [Authorize]/[AllowAnonymous] on every controller, antiforgery on every POST action, tokens in the auth
views' forms/fetch calls, no GET Log out link, balanced braces in .cs, unescaped @ in .cshtml, required usings.
Usage: python3 tools/verify_auth.py
"""
import os, re, sys

WEB = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
errors = []


def err(m):
    errors.append(m)


def read(rel):
    with open(os.path.join(WEB, rel), "rb") as f:
        raw = f.read()
    if not raw.startswith(b"\xef\xbb\xbf"):
        err(rel + ": missing UTF-8 BOM") if rel.endswith((".cs", ".cshtml")) else None
    if b"\r\n" not in raw and rel.endswith((".cs", ".cshtml")):
        err(rel + ": not CRLF")
    return raw.decode("utf-8-sig")


# 1. controllers
EXPECT = {
    "Account": "AllowAnonymous", "Home": "AllowAnonymous", "Error": "AllowAnonymous",
    "Dashboard": "Authorize(Roles = AppRoles.Student)", "Planner": "Authorize(Roles = AppRoles.Student)",
    "Progress": "Authorize(Roles = AppRoles.Student)", "Profile": "Authorize(Roles = AppRoles.Student)",
    "Clinic": "Authorize(Roles = AppRoles.Clinic)", "Admin": "Authorize(Roles = AppRoles.Admin)",
    "Foods": "Authorize", "Intake": "Authorize(Roles = AppRoles.Student)", "Stats": "Authorize(Roles = AppRoles.Student)",
}
cdir = os.path.join(WEB, "Controllers")
for fn in sorted(os.listdir(cdir)):
    if not fn.endswith(".cs"):
        continue
    name = fn[:-len("Controller.cs")]
    t = read("Controllers/" + fn)
    want = EXPECT.get(name)
    if want is None:
        err(fn + ": no expectation, add it to EXPECT")
        continue
    m = re.search(r"((?:\[[^\]]+\]\s*)*)public class " + name + "Controller", t)
    attrs = m.group(1) if m else ""
    if "[" + want + "]" not in attrs:
        err(fn + ": expected [" + want + "] on the class")
    if "using Microsoft.AspNetCore.Authorization;" not in t:
        err(fn + ": missing using Microsoft.AspNetCore.Authorization")
    if "AppRoles." in t and "using NutriTipid.Web.Data;" not in t:
        err(fn + ": uses AppRoles without using NutriTipid.Web.Data")
    # 2. antiforgery on every POST/PUT/DELETE/PATCH
    for am in re.finditer(r"((?:\s*\[[^\]]+\])+)\s*public\s+(?:async\s+)?[\w<>?, ]+\s+(\w+)\(", t):
        block, action = am.group(1), am.group(2)
        if re.search(r"\[Http(Post|Put|Delete|Patch)\b", block) and "ValidateAntiForgeryToken" not in block:
            err(fn + ": POST action " + action + " lacks [ValidateAntiForgeryToken]")

acct = read("Controllers/AccountController.cs")
for route in ("login", "signup", "logout", "forgot-password/request", "forgot-password/reset"):
    if '[HttpPost("' + route + '")]' not in acct:
        err("AccountController: missing POST " + route)
for route in ("login", "signup", "forgot-password", "access-denied"):
    if '[HttpGet("' + route + '")]' not in acct:
        err("AccountController: missing GET " + route)

# 3. tokens in views
for view in ("Login", "Signup", "ForgotPassword"):
    t = read("Views/Account/" + view + ".cshtml")
    forms = len(re.findall(r"<form\b", t))
    tokens = t.count("@Html.AntiForgeryToken()")
    if tokens < forms or forms == 0:
        err(view + ".cshtml: " + str(forms) + " forms but " + str(tokens) + " antiforgery tokens")
    n_fetch = len(re.findall(r"\bfetch\(", t))
    n_hdr = t.count('"RequestVerificationToken"')
    if n_fetch == 0 or n_hdr < n_fetch:
        err(view + ".cshtml: " + str(n_fetch) + " fetch calls, " + str(n_hdr) + " send the token header")
    if "setTimeout(function () {\n        loginBtn" in t:
        err(view + ".cshtml: leftover mock timer")
    if "localStorage.setItem(\"nutritipid-account\"" in t:
        err(view + ".cshtml: still writes the account key client-side")
prog = read("Program.cs")
if 'HeaderName = "RequestVerificationToken"' not in prog:
    err("Program.cs: antiforgery HeaderName not set")

# 4. Log out links
for root, _, files in os.walk(os.path.join(WEB, "Views")):
    for fn in files:
        if not fn.endswith(".cshtml") or fn == "Report.cshtml":  # Report is real Razor, @ everywhere
            continue
        rel = os.path.relpath(os.path.join(root, fn), WEB).replace(os.sep, "/")
        t = read(rel)
        for m in re.finditer(r"<a\b[^>]*>(?:(?!</a>).)*?Log out(?:(?!</a>).)*?</a>", t, re.S):
            err(rel + ": Log out is a link (GET)")
        for m in re.finditer(r"Log out", t):
            before = t[:m.start()]
            if "<form" not in before[-700:] or before[-700:].rfind("<form") < before[-700:].rfind("</form>"):
                if rel.startswith("Views/Shared/_") and "Header" in rel:
                    err(rel + ": Log out outside a form")

# 5. braces
cs_files = []
for root, _, files in os.walk(WEB):
    if any(x in root for x in ("bin", "obj", "Migrations")) and os.sep + "Migrations" in root + os.sep or root.endswith("bin") or root.endswith("obj"):
        continue
    for fn in files:
        if fn.endswith(".cs"):
            cs_files.append(os.path.relpath(os.path.join(root, fn), WEB).replace(os.sep, "/"))


def strip_cs(s):
    s = re.sub(r"//[^\n]*", "", s)
    s = re.sub(r"/\*.*?\*/", "", s, flags=re.S)
    s = re.sub(r'@"(?:[^"]|"")*"', '""', s)
    s = re.sub(r'"(?:\\.|[^"\\\n])*"', '""', s)
    s = re.sub(r"'(?:\\.|[^'\\\n])'", "''", s)
    return s


for rel in cs_files:
    if rel.startswith(("Migrations/", "tools/", "obj/", "bin/", "Data/Seed/")):
        continue
    t = strip_cs(read(rel))
    for a, b in ("{}", "()", "[]"):
        if t.count(a) != t.count(b):
            err(rel + ": unbalanced " + a + b + " (" + str(t.count(a)) + " vs " + str(t.count(b)) + ")")

# 6. unescaped @ in cshtml
OK_AFTER = ("@", "{", "(", "Html.", "section ", "await ", "using ", "inject ", "ViewData", "Cls(", "Cur(", "TabCls(", "if ", "if(",
            "foreach", "model ", "Model", "Url.", "bodyClass", "bodyApp", "homeUrl", "homeLabel", "RenderSection", "RenderBody", "functions", "code", "addTagHelper")
for root, _, files in os.walk(os.path.join(WEB, "Views")):
    for fn in files:
        if not fn.endswith(".cshtml") or fn == "Report.cshtml":
            continue
        rel = os.path.relpath(os.path.join(root, fn), WEB).replace(os.sep, "/")
        t = read(rel)
        i = 0
        while i < len(t):
            if t[i] == "@":
                if t[i + 1:i + 2] == "@":
                    i += 2
                    continue
                rest = t[i + 1:i + 40]
                if not rest.startswith(OK_AFTER):
                    line = t.count("\n", 0, i) + 1
                    err(rel + ":" + str(line) + ": suspicious unescaped @ before '" + rest[:20].replace("\n", " ") + "'")
            i += 1

# 7. usings
NEED = [
    (r"\b(UserManager|SignInManager|IdentityResult|TokenOptions|IdentityUser|IdentityRole)\b", "using Microsoft.AspNetCore.Identity;"),
    (r"\bAppUser\b", "using NutriTipid.Web.Data.Entities;"),
    (r"\bAppRole\b(?!s)", "using NutriTipid.Web.Data.Entities;"),
    (r"\b(AppRoles|AppDbContext)\b", "using NutriTipid.Web.Data;"),
    (r"\[(Authorize|AllowAnonymous)\b", "using Microsoft.AspNetCore.Authorization;"),
    (r"\bRegex\b", "using System.Text.RegularExpressions;"),
    (r"\bRandomNumberGenerator\b", "using System.Security.Cryptography;"),
    (r"\.(AnyAsync|FirstOrDefaultAsync|ToListAsync)\(", "using Microsoft.EntityFrameworkCore;"),
    (r"\b(LoginRequest|SignupRequest|ForgotKeyRequest|ResetRequest|AuthResult)\b", "using NutriTipid.Web.Models;"),
    (r"\bController\b", "using Microsoft.AspNetCore.Mvc;"),
]
NS_OWN = {"using NutriTipid.Web.Data;": "namespace NutriTipid.Web.Data", "using NutriTipid.Web.Data.Entities;": "namespace NutriTipid.Web.Data.Entities",
          "using NutriTipid.Web.Models;": "namespace NutriTipid.Web.Models"}
for rel in cs_files:
    if rel.startswith(("Migrations/", "tools/", "obj/", "bin/")) or rel == "Program.cs":
        continue
    t = read(rel)
    code = strip_cs(t)
    for pat, use in NEED:
        if re.search(pat, code) and use not in t:
            own = NS_OWN.get(use)
            if own and re.search(re.escape(own) + r"\b", t) and (own != "namespace NutriTipid.Web.Data" or "namespace NutriTipid.Web.Data;" in t):
                continue
            if own and "namespace NutriTipid.Web.Data.Entities" in t and use == "using NutriTipid.Web.Data;":
                err(rel + ": check " + use)
                continue
            err(rel + ": needs " + use)
p = read("Program.cs")
for use in ("using Microsoft.AspNetCore.Identity;", "using Microsoft.EntityFrameworkCore;", "using NutriTipid.Web.Data;", "using NutriTipid.Web.Data.Entities;"):
    if use not in p:
        err("Program.cs: missing " + use)
if "SameSiteMode.Lax" not in p or '"NutriTipid.Auth"' not in p:
    err("Program.cs: cookie options incomplete")
if "databaseConfigured" in p:
    err("Program.cs: still has the optional-database branch")
bridge = read("Views/Shared/_SessionBridge.cshtml")
for use in ("@using Microsoft.AspNetCore.Identity", "@using Microsoft.EntityFrameworkCore", "@using NutriTipid.Web.Data", "@using NutriTipid.Web.Data.Entities", "@using System.Text.Json"):
    if use not in bridge:
        err("_SessionBridge.cshtml: missing " + use)
if '<partial name="_SessionBridge" />' not in read("Views/Shared/_Layout.cshtml"):
    err("_Layout.cshtml: bridge not rendered")
for v in ("Views/Account/LoggedOut.cshtml", "Views/Account/AccessDenied.cshtml"):
    if not os.path.exists(os.path.join(WEB, v)):
        err("missing " + v)

if errors:
    print("FAIL (%d)" % len(errors))
    for e in errors:
        print(" -", e)
    sys.exit(1)
print("OK: auth wiring checks passed")
