# NutriTipid.Web - ASP.NET Core 8 MVC port (Phase 1)

Phase 1 is a straight port of the static prototype (`index.html`, `pages/`, `assets/`) into a real
ASP.NET Core 8 MVC project. Same markup, same CSS, same JavaScript behaviour. No database, no
authentication, no models: the pages still keep everything in the browser. (Step 2 since added real accounts:
see "Accounts" below.)

The original static files are untouched and still open straight from disk.

## Open and run (Visual Studio 2022)

1. Install Visual Studio 2022 17.8 or newer with the "ASP.NET and web development" workload (this brings
   the .NET 8 SDK). Or install the .NET 8 SDK on its own.
2. Open `NutriTipid.sln` in the repo root.
3. Pick the `http` launch profile and press F5 (or Ctrl+F5). The site runs on **http://localhost:5000**.
   The `https` profile uses https://localhost:7000 and http://localhost:5000.
4. From a terminal instead: `dotnet run --project NutriTipid.Web --launch-profile http`

This port was written without a .NET SDK on the machine, so it has not been compiled yet. If the first
build reports anything, it should be a small typo-level fix. `tools/verify_port.py` checks the port
statically (see below).

## Layout

```
NutriTipid.sln
NutriTipid.Web/
  Program.cs                  minimal hosting, attribute routing, lowercase URLs, static files
  Controllers/                one controller per area, attribute routes (clean URLs)
  Models/ErrorViewModel.cs
  Views/
    _ViewImports.cshtml  _ViewStart.cshtml
    Shared/
      _Layout.cshtml          doctype, <head> (title, description, favicon, font preload, theme init, styles.css)
      _ThemeInit.cshtml       the saved-theme snippet
      _AppHeader / _AppTabBar         dashboard, planner, progress, profiler (active link via ViewData["Nav"])
      _AdminHeader / _AdminTabBar     admin board and console
      _ClinicHeader                   clinic list and patient report
      _LegalHeader                    terms and privacy
      Error.cshtml
    Home/ Account/ Profile/ Dashboard/ Planner/ Progress/ Clinic/ Admin/
  wwwroot/assets/             copy of the repo's assets/ (css, js, img, fonts)
  tools/verify_port.py
```

Page-specific stylesheets go in `@section Styles`, page scripts in `@section Scripts`, extra head scripts
(legal pages "embed" switch, landing `js` class) in `@section HeadScripts`. `<body>` attributes come from
`ViewData["BodyAttrs"]`.

Razor note: a literal `@` in a view (emails, regexes, CSS at-rules) must be written `@@`.

## URL map (old file -> new URL)

| Old file | New URL | Controller.Action |
| --- | --- | --- |
| index.html | `/` | Home.Index |
| pages/terms.html | `/terms` | Home.Terms |
| pages/privacy.html | `/privacy` | Home.Privacy |
| pages/login.html | `/login` | Account.Login |
| pages/signup.html | `/signup` | Account.Signup |
| pages/forgot-password.html | `/forgot-password` | Account.ForgotPassword |
| pages/onboard.html | `/onboard` | Profile.Onboard |
| pages/profiler.html | `/profiler` | Profile.Profiler |
| pages/dashboard.html | `/dashboard` | Dashboard.Index |
| pages/planner.html | `/planner` | Planner.Index |
| pages/progress.html | `/progress` | Progress.Index |
| pages/weight-tracker.html | `/weight-tracker` -> 301 `/progress` | Progress.WeightTracker |
| pages/clinic.html | `/clinic` | Clinic.Index |
| pages/clinic-patient.html?p=maria | `/clinic/patient?p=maria` | Clinic.Patient |
| pages/admin.html | `/admin` | Admin.Index |
| pages/admin-console.html | `/admin/console` | Admin.Console |
| pages/admin-users.html | `/admin/users` -> 301 `/admin/console` | Admin.Users |
| pages/admin-logs.html | `/admin/logs` -> 301 `/admin/console` | Admin.Logs |
| (new) | `/error` | Error.Index |

The three old stub pages were client-side redirects, so they are server redirects now.
Static assets keep the `/assets/...` structure.

## Accounts (step 2: ASP.NET Identity)

Login, signup, forgot password and logout are real now (`AccountController`, JSON endpoints called by the auth pages
with the antiforgery token in the `RequestVerificationToken` header). The database is required, see `DB-SETUP.md`
(test accounts, roles, the `AddDisplayName` migration).

- Student: `/dashboard`, `/planner`, `/progress`, `/onboard`, `/profiler`. Clinic: `/clinic`. Admin: `/admin`, `/admin/console`.
- Anonymous: `/`, `/terms`, `/privacy`, `/login`, `/signup`, `/forgot-password`, `/access-denied`, `/error`.
- `Views/Shared/_SessionBridge.cshtml` (rendered in `_Layout`) mirrors the signed-in account into the
  `nutritipid-account` localStorage key for the pages that are still client-side, and removes it when signed out.
- Log out is a POST form to `/logout` (header menus). `python3 tools/verify_auth.py` checks the wiring.

## Verify

```
python3 NutriTipid.Web/tools/verify_port.py
```

Checks that every old page has an action, every view file exists, no `.html` links remain, every asset path
resolves, lists every Razor `@`, and string-merges `_Layout` + view (+ partials) for each page and diffs it
against the original page after whitespace normalisation and the link rewrites.

## Profile and nutrition (step 3: moved to the server)

- `Services/NutritionService.cs` (singleton, no database) is a C# port of every calculation in `wwwroot/assets/js/profile.js`:
  kcal target (Mifflin-St Jeor), healthy range, suggested target, goal, plan rate and date, allergen rules and messages,
  FNRI PDRI references, FNRI score, referral reasons and text. Each method names the JavaScript function it mirrors.
- `GET /api/profile` returns the signed-in student's profile in exactly the shape of the old `nutritipid-profile`
  localStorage object (404 when none). `POST /api/profile` (antiforgery header) validates with the prototype's rules and
  messages, computes the goal and `CalorieTarget` on the server, upserts `UserProfile` (clinic sharing tick = `ClinicAccess`)
  and replaces the `UserAllergy` / `UserHealthCondition` rows. The browser still converts lb and ft; the server stores metric.
- The onboarding and profiler forms POST to the server first and only continue when it says ok; server errors show in the
  existing message line. They still write localStorage afterwards so the client-side pages keep working.
- `_SessionBridge` writes the database profile into `nutritipid-profile` on every page, so dashboard, planner, progress and
  assistant see it on any device. Another user signing in on the same browser clears the old profile; signing out removes it.
  The unit the form showed (kg/lb, cm/ft) is kept from the local copy because only metric is stored.
- Known limits: the progress page's "switch to hold" still only edits the local copy (kept until the next profile save);
  allergens the admin board adds only in localStorage are refused by the server until they are in the `Allergy` table.
- Tests: `tests/NutriTipid.Tests` (xUnit) compares the C# port with the real `profile.js` output. Regenerate the expected values
  with `node tests/NutriTipid.Tests/gen/gen_parity.js` after any change to `profile.js`. Static check: `python3 NutriTipid.Web/tools/verify_step3.py`.

## Still client-side (localStorage) - Phase 2 work

localStorage keys in use: `nutritipid-theme`, `-profile`, `-account`, `-first`, `-onboard`, `-planner`, `-intake`, `-weight`,
`-allergens`, `-dishes`, `-dishmeta`, `-foods`, `-priceboard`, `-pricehistory`, `-usermeta`, `-deactivated`, `-deleted`,
`-accesslog` (all prefixed `nutritipid`). `nutritipid-legal` is a postMessage type, not storage.

Everything below lives in the browser only and needs a real backend, database and authentication:

- `nutritipid-theme` - light/dark choice (can stay client-side).
- `nutritipid-profile` - now saved in the database and mirrored into localStorage (see step 3 above); the pages still read the local copy.
- `nutritipid-account` - name, email, member-since.
- The mock session / role (student, clinic, admin) used by login, signup and `theme.js` to route the logo and guard pages.
- Meal plan, diary / meal log, weight entries and targets (planner, dashboard, progress).
- Food and price board data (`board.js`, `foods.js`, admin board edits) and the admin console's user and audit lists.
- Clinic patient list and reports (`clinic.js`), consent flags.
- Sign-up, login and forgot-password are real now (Identity). There is still no email service: the reset key shows on the page.
- The assistant (`assistant.js`) answers from local data only.
