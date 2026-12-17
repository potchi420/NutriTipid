#!/usr/bin/env python3
"""Static verification of the ASP.NET Core port (no .NET SDK needed).

Run from anywhere:  python3 NutriTipid.Web/tools/verify_port.py
Checks: page coverage, view files, leftover .html links, asset paths,
every Razor '@', and a string emulation of _Layout + view vs the original page.
"""
import os, re, sys, glob, difflib, html

HERE = os.path.dirname(os.path.abspath(__file__))
WEB = os.path.dirname(HERE)
ROOT = os.path.dirname(WEB)
VIEWS = os.path.join(WEB, 'Views')
WWW = os.path.join(WEB, 'wwwroot')

URLMAP = {'index': '/', 'login': '/login', 'signup': '/signup', 'forgot-password': '/forgot-password',
          'onboard': '/onboard', 'profiler': '/profiler', 'dashboard': '/dashboard', 'planner': '/planner',
          'progress': '/progress', 'clinic': '/clinic', 'clinic-patient': '/clinic/patient', 'admin': '/admin',
          'admin-console': '/admin/console', 'admin-users': '/admin/users', 'admin-logs': '/admin/logs',
          'weight-tracker': '/weight-tracker', 'terms': '/terms', 'privacy': '/privacy'}
REDIRECTS = {'admin-users': '/admin/console', 'admin-logs': '/admin/console', 'weight-tracker': '/progress'}
VIEWFOR = {'index': 'Home/Index', 'terms': 'Home/Terms', 'privacy': 'Home/Privacy', 'login': 'Account/Login',
           'signup': 'Account/Signup', 'forgot-password': 'Account/ForgotPassword', 'onboard': 'Profile/Onboard',
           'profiler': 'Profile/Profiler', 'dashboard': 'Dashboard/Index', 'planner': 'Planner/Index',
           'progress': 'Progress/Index', 'clinic': 'Clinic/Index', 'clinic-patient': 'Clinic/Patient',
           'admin': 'Admin/Index', 'admin-console': 'Admin/Console'}

problems = 0
def bad(msg):
    global problems
    problems += 1
    print('  PROBLEM:', msg)

def rd(p):
    return open(p, encoding='utf-8-sig', newline='').read().replace('\r\n', '\n')

# ---------------------------------------------------------------- 1, 2
print('== 1/2. Controllers and views')
actions = {}   # route -> (controller, action, redirect target or None)
for f in glob.glob(os.path.join(WEB, 'Controllers', '*Controller.cs')):
    src = rd(f)
    ctl = os.path.basename(f)[:-len('Controller.cs')]
    for m in re.finditer(r'\[(?:HttpGet|Route)\("([^"]*)"\)\]\s*(?:\[[^\]]*\]\s*)*public IActionResult (\w+)\(\)\s*\{(.*?)\n    \}', src, re.S):
        route, act, bodytxt = m.groups()
        red = re.search(r'RedirectPermanent\("([^"]+)"\)', bodytxt)
        vw = re.search(r'return View\(([^)]*)\)', bodytxt)
        actions['/' + route] = (ctl, act, red.group(1) if red else None, bool(vw))
        if vw and 'Error' not in vw.group(1):
            p = os.path.join(VIEWS, ctl, act + '.cshtml')
            if not os.path.isfile(p): bad('missing view ' + p)
        if vw and 'Error' in vw.group(1):
            if not os.path.isfile(os.path.join(VIEWS, 'Shared', 'Error.cshtml')): bad('missing Error view')
pages = ['index'] + [os.path.basename(p)[:-5] for p in sorted(glob.glob(os.path.join(ROOT, 'pages', '*.html')))]
for n in pages:
    url = URLMAP.get(n)
    if url is None: bad('page %s has no URL mapping' % n); continue
    a = actions.get(url)
    if a is None: bad('no action for %s (%s)' % (n, url)); continue
    if n in REDIRECTS:
        if a[2] != REDIRECTS[n]: bad('%s should redirect to %s' % (n, REDIRECTS[n]))
        else: print('  %-16s -> %-18s redirect to %s' % (n + '.html', url, a[2]))
    else:
        if not a[3]: bad('%s action does not return a view' % n)
        if not os.path.isfile(os.path.join(VIEWS, VIEWFOR[n] + '.cshtml')): bad('missing view for ' + n)
        print('  %-16s -> %-18s %s.%s -> Views/%s.cshtml' % (n + '.html', url, a[0], a[1], VIEWFOR[n]))
for need in ['_Layout', '_ViewImports', '_ViewStart']:
    p = os.path.join(VIEWS, 'Shared' if need == '_Layout' else '', need + '.cshtml')
    if not os.path.isfile(p): bad('missing ' + p)

# ---------------------------------------------------------------- 3
print('== 3. Leftover .html page links')
files = glob.glob(os.path.join(VIEWS, '**', '*.cshtml'), recursive=True) + glob.glob(os.path.join(WWW, 'assets', 'js', '*.js'))
for f in files:
    for i, line in enumerate(rd(f).split('\n'), 1):
        for m in re.finditer(r'[\w./-]*\.html?\b', line):
            if re.search(r'https?://', line[max(0, m.start() - 12):m.start() + 1]): continue
            bad('%s:%d %s' % (os.path.relpath(f, WEB), i, line.strip()[:120]))
print('  checked %d files' % len(files))

# ---------------------------------------------------------------- 4
print('== 4. Asset paths exist')
n = 0
for f in files:
    txt = rd(f)
    for m in re.finditer(r'(~?/assets/[^"\'`<>)\n]*)', txt):
        ref = m.group(1)
        rel = ref.lstrip('~')[1:]
        p = os.path.join(WWW, rel)
        n += 1
        ok = os.path.isdir(p) if rel.endswith('/') else os.path.isfile(p)
        if not ok: bad('%s -> %s not found' % (os.path.relpath(f, WEB), ref))
    if f.endswith('.cshtml'):
        for m in re.finditer(r'(?:href|src)="((?!https?:|/|#|~/|mailto:|data:)[^"]*assets/[^"]*)"', txt):
            bad('%s relative asset path %s' % (os.path.relpath(f, WEB), m.group(1)))
print('  checked %d asset references' % n)
if not os.path.isfile(os.path.join(WWW, 'assets/img/logo_tight.svg')): bad('favicon missing')

# ---------------------------------------------------------------- 5
print('== 5. Razor @ occurrences (single @, i.e. real Razor code)')
KNOWN = re.compile(r'@(\{|model\b|using\b|addTagHelper\b|section\b|if\b|RenderBody\(\)|await (Html\.PartialAsync\("_\w+"\)|RenderSectionAsync\("\w+", required: false\))|Html\.Raw\(|Model\.\w+|Cls\("[^"]*"\)|Cur\("[^"]*"\)|TabCls\("[^"]*"\))')
counts = {}
for f in sorted(glob.glob(os.path.join(VIEWS, '**', '*.cshtml'), recursive=True)):
    txt = rd(f)
    for m in re.finditer(r'(?<!@)@(?!@)', txt):
        # skip the second half of an '@@' pair is handled by lookarounds
        ctx = txt[m.start():m.start() + 60].split('\n')[0]
        if KNOWN.match(txt[m.start():]):
            k = KNOWN.match(txt[m.start():]).group(0)
            counts[k] = counts.get(k, 0) + 1
        else:
            bad('%s:%d unrecognised @: %r' % (os.path.relpath(f, WEB), txt[:m.start()].count('\n') + 1, ctx))
    # triple-@ or odd runs
    for m in re.finditer(r'@{3,}', txt):
        print('  note: run of @ in', os.path.relpath(f, WEB), repr(txt[m.start() - 10:m.end() + 10]))
    if re.search(r'<text\b|@:', txt): bad('%s has <text> or @: ' % f)
    # script sanity
    if len(re.findall(r'<script\b', txt)) != len(re.findall(r'</script>', txt)): bad('unbalanced script tags in ' + f)
    for sm in re.finditer(r'<script\b[^>]*>(.*?)</script>', txt, re.S):
        if '<!--' in sm.group(1) or '<text' in sm.group(1): bad('suspicious markup inside script in ' + f)
for k, v in sorted(counts.items()): print('  %4d x %s' % (v, k))
esc = sum(len(re.findall(r'@@', rd(f))) for f in files if f.endswith('.cshtml'))
print('  escaped literal @ (@@) total:', esc)

# ---------------------------------------------------------------- 6
print('== 6. Rendered output vs original page')
def strip_bom(s): return s.replace('\ufeff', '')
LAYOUT = strip_bom(rd(os.path.join(VIEWS, 'Shared', '_Layout.cshtml')))
def partial_text(name): return strip_bom(rd(os.path.join(VIEWS, 'Shared', name + '.cshtml')))

def unq(s): return s.replace('\\"', '"').replace('\\\\', '\\')
def parse_view(v):
    v = strip_bom(v)
    m = re.match(r'@\{\n(.*?)\n\}\n', v, re.S)
    vd = {}
    for k, val in re.findall(r'ViewData\["(\w+)"\] = ("(?:[^"\\]|\\.)*"|true);', m.group(1)):
        vd[k] = True if val == 'true' else unq(val[1:-1])
    rest = v[m.end():]
    secs = {}
    out = ''
    while rest:
        sm = re.match(r'@section (\w+) \{\n', rest)
        if sm:
            name = sm.group(1)
            body_start = sm.end()
            if name == 'Scripts':
                end = rest.rindex('\n}')
                after = rest[end + 2:]
                if after.strip(): bad('content after Scripts section')
                secs[name] = rest[body_start:end + 1]
                rest = ''
            else:
                end = rest.index('\n}\n', body_start - 1)
                secs[name] = rest[body_start:end + 1]
                rest = rest[end + 3:]
        else:
            nxt = rest.find('\n@section ')
            if nxt == -1: out += rest; rest = ''
            else: out += rest[:nxt + 1]; rest = rest[nxt + 1:]
    return vd, secs, out

def render_partial(name, vd):
    t = partial_text(name)
    m = re.match(r'@\{\n.*?\n\}\n', t, re.S)
    if m: t = t[m.end():]
    nav = vd.get('Nav')
    t = re.sub(r'class="@Cls\("([^"]*)"\)"', lambda m: 'class="%s"' % ('header-link is-active' if nav == m.group(1) else 'header-link'), t)
    t = re.sub(r' aria-current="@Cur\("([^"]*)"\)"', lambda m: ' aria-current="page"' if nav == m.group(1) else '', t)
    t = re.sub(r' class="@TabCls\("([^"]*)"\)"', lambda m: ' class="is-active"' if nav == m.group(1) else '', t)
    return t

def expand_partials(t, vd):
    return re.sub(r'@await Html\.PartialAsync\("(\w+)"\)', lambda m: render_partial(m.group(1), vd), t)

def render(viewfile):
    vd, secs, body = parse_view(rd(viewfile))
    body = expand_partials(body, vd)
    secs = {k: expand_partials(v, vd) for k, v in secs.items()}
    L = LAYOUT
    L = re.sub(r'\A@\{\n.*?\n\}\n', '', L, flags=re.S)
    L = L.replace('@Html.Raw(ViewData["Title"])', vd.get('Title', ''))
    L = L.replace('@Html.Raw(ViewData["Description"])', vd.get('Description', ''))
    theme = ''
    if not vd.get('SkipTheme'):
        theme = re.sub(r'\A@\{.*?\n\}\n', '', render_partial('_ThemeInit', vd), flags=re.S) if False else partial_text('_ThemeInit')
    L, k = re.subn(r'@if \(ViewData\["SkipTheme"\] == null\)\n\{\n    <partial name="_ThemeInit" />\n\}', lambda m: theme, L)
    if k != 1: bad('layout theme block not recognised')
    L = re.sub(r'@await RenderSectionAsync\("(\w+)", required: false\)', lambda m: secs.pop(m.group(1), ''), L)
    if secs: bad('sections not rendered by layout in %s: %s' % (viewfile, list(secs)))
    ba = vd.get('BodyAttrs')
    L = L.replace('@Html.Raw(string.IsNullOrEmpty(bodyAttrs) ? "<body>" : "<body " + bodyAttrs + ">")', '<body %s>' % ba if ba else '<body>')
    L = L.replace('@RenderBody()', body)
    for m in re.finditer(r'(?<!@)@(?!@)\S{0,30}', L):
        bad('unemulated Razor token in %s: %s' % (os.path.basename(viewfile), m.group(0)))
    L = L.replace('@@', '@')
    L = re.sub(r'(href|src)="~/', r'\1="/', L)
    return L

THEME_COMMENT = re.compile(r'/\* Theme:[^\n]*\*/')
def norm(s):
    s = strip_bom(s).replace('\r\n', '\n')
    s = THEME_COMMENT.sub('/* Theme */', s)
    s = re.sub(r'\s+', ' ', s)
    s = s.replace('> <', '><').replace('<body >', '<body>')
    return s.strip()

HTMLREF = re.compile(r'(?<![A-Za-z0-9_-])(?:/pages/|\.\./|pages/)?([a-z][a-z-]*)\.html(?![A-Za-z0-9_])')
def rewrite_original(s):
    s = HTMLREF.sub(lambda m: URLMAP.get(m.group(1), m.group(0)), s)
    s = re.sub(r'(?<![\w/.~-])(?:\.\./)?assets/', '/assets/', s)
    return s

for n, vw in VIEWFOR.items():
    orig = rd(os.path.join(ROOT, 'index.html' if n == 'index' else os.path.join('pages', n + '.html')))
    a = norm(rewrite_original(orig))
    b = norm(render(os.path.join(VIEWS, vw + '.cshtml')))
    if a == b:
        print('  %-16s IDENTICAL (%d chars after whitespace normalisation)' % (n, len(a)))
    else:
        i = next((i for i in range(min(len(a), len(b))) if a[i] != b[i]), min(len(a), len(b)))
        bad('%s differs at %d\n     original: ...%s\n     rendered: ...%s' % (n, i, a[max(0, i - 80):i + 120], b[max(0, i - 80):i + 120]))

print()
print('RESULT:', 'ALL CHECKS PASSED' if problems == 0 else '%d PROBLEM(S)' % problems)
sys.exit(1 if problems else 0)
