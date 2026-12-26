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

## Admin food board and console (step 4: moved to the database)

- `Services/FoodBoardService.cs` (scoped): dish list with category, price, kcal, protein, allergens, source and on/off flag;
  price edit (positive multiple of 5, writes a `PriceHistory` row with old and new price, the admin's user id and the time);
  add and edit dish (name required and new, price multiple of 5, kcal and protein whole numbers, allergens from the `Allergy`
  table; nutrients the form does not collect stay absent; source "Surveyed" and method Estimate unless a table is picked);
  on/off switch (`FoodItem.IsActive`, off dishes stay in the database); allergen lookup add and remove (a name in use by a
  dish or a student's allergy list cannot be removed). Messages are the prototype's. Pure rules live in `Services/BoardRules.cs`.
- `Services/AccountAdminService.cs` (scoped): account list with search, one role per user, deactivate or activate
  (`IsActive`), soft delete (`RemovedAt`, the row stays), and the price history and clinic access log lists. An admin cannot
  deactivate, delete or demote their own account. Pure rules live in `Services/AccountRules.cs`.
- `Controllers/AdminController.cs` (`[Authorize(Roles = AppRoles.Admin)]`): JSON API, every POST has `[ValidateAntiForgeryToken]`
  (token in the `RequestVerificationToken` header) and answers `{ ok, message, field, data }`.

  | Method and URL | What it does |
  | --- | --- |
  | GET `/api/admin/board` | all dishes (off ones too) and the allergen lookup |
  | POST `/api/admin/dishes` | add dish |
  | POST `/api/admin/dishes/{id}/edit` | edit dish (name, category, price, kcal, protein, allergens, source, soldAt, carbs, fat, sodium, iron, vitA, vitC) |
  | POST `/api/admin/dishes/{id}/price` | set price |
  | POST `/api/admin/dishes/{id}/active` | switch on or off `{ active }` |
  | POST `/api/admin/allergens` and `/api/admin/allergens/remove` | add or remove an allergen `{ name }` |
  | GET `/api/admin/accounts?q=` | accounts (removed ones flagged) |
  | POST `/api/admin/accounts/{id}/role` | set the one role `{ role }` (Student, Clinic viewer, Admin) |
  | POST `/api/admin/accounts/{id}/active` | deactivate or activate `{ active }` |
  | POST `/api/admin/accounts/{id}/remove` | soft delete (the confirm dialog stays in the page) |
  | GET `/api/admin/logs` | price history and clinic access log, newest first |
  | GET `/api/foods` | any signed-in user: the board in the localStorage shapes below |

- `Views/Admin/Index.cshtml` and `Console.cshtml` call this API, show server messages in their existing message lines and redraw
  from the lists the server returns. They no longer touch any localStorage key.
- Students see the board: `_SessionBridge` writes the current board into the keys `board.js` already reads on every page:
  `nutritipid-priceboard` `{v:2, prices, inactive}`, `nutritipid-dishes` `{extras}` (admin-added dishes),
  `nutritipid-dishmeta` `{v:2, edits}` (the 67 catalogue dishes by original name, so a rename keeps photos, prices and flags) and
  `nutritipid-allergens` `{v:2, list}` (the `Allergy` table, the same list `ProfileController` validates against).
  Switched-off dishes are in `inactive`, so the planner and assistant skip them as before. `board.js` is read-only now.
  The bridge also deletes the old `nutritipid-usermeta`, `-deactivated`, `-deleted` and `-pricehistory` keys.
- Live sessions: `SecurityStampValidatorOptions.ValidationInterval` is one minute, role changes, deactivate and delete all
  call `UserManager.UpdateSecurityStampAsync`, and `Services/SessionGuard.cs` (chained into the cookie's `OnValidatePrincipal`)
  signs out any account that is inactive or removed on its next request. A changed role applies at the next sign-in.
- No schema change, no migration. Tests: `tests/NutriTipid.Tests/BoardRulesTests.cs` and `AccountRulesTests.cs` (pure rules).
  Static check: `python3 NutriTipid.Web/tools/verify_step4.py`.
- Known limits: a deleted account keeps its email, so that email cannot sign up again; custom student foods
  (`nutritipid-foods`), the clinic access log writes and the clinic patient list are still client-side (step 6 and later).

## Meal planner (step 5: moved to the server)

- `Services/PlannerEngine.cs` is a pure C# port of the planner script (static original: `pages/planner.html`): pools,
  variety caps, energy-first scoring, day builder, swap ranking, budget probe, boost card and messages. No randomness:
  the same board, profile and extra rice choice always give the same week.
- `Services/PlannerService.cs` (scoped) loads the profile, the board (`FoodBoardService.GetFoodsAsync`) and the allergy
  names, and stores the week in `MealPlan`, `MealPlanDetail` and `SwapHistory`. No schema change, no migration.
- `Controllers/PlannerController.cs` (Student only, POSTs need the antiforgery header):

  | Method and URL | What it does |
  | --- | --- |
  | GET `/api/planner/current?extraRice=&hold=` | the active week, 404 when there is none or it no longer fits |
  | POST `/api/planner/generate` | `{ extraRice, hold, fromHome? }` build and save a new week, archive the old one |
  | GET `/api/planner/swap?day=&slot=&extraRice=&hold=` | swap list: 3 safe and 3 blocked meals with reasons (day 0-6, slot 1-4) |
  | POST `/api/planner/swap` | `{ day, slot, foodId, cups }` replace a meal and write `SwapHistory` |
  | POST `/api/planner/breakfast` | `{ day, fromHome }` rebuild one day with breakfast from home or bought |

- How a week is stored: a rice meal is two detail rows (Plain rice with `Servings` = cups, and the dish). Packed-from-home
  slots have no row, because `FoodId` is required. Status is `Active` or `Archived`.
- A new week is built when: none is stored, the profile was saved (old plans are archived), a dish in the plan was switched
  off, repriced or now carries one of the student's allergens, or the plan's Monday to Sunday week (Philippine time) has
  ended. Swaps belong to the old plan. Dishes added to the board later only show up in the next week built, and in swap lists.
- `_SessionBridge` mirrors the student's stored week into `nutritipid-week` (same rows as `window.NutriTipidPlan()`). Nothing
  reads that key yet: the dashboard reads the plan through its own API, and the assistant reads the plan only on the planner page.
- Still in the browser: the extra rice tick (`nutritipid-planner-prefs`) and a goal switched to hold on the progress page.
- Known limit: if a day is set to "bought" breakfast but the planner still picks breakfast from home, nothing is stored for
  that slot, so after a reload the day reads as "from home" and the "packed from home" note for it is gone.
- Tests: `tests/NutriTipid.Tests/PlannerParityTests.Generated.cs` compares the engine with the original script. Regenerate with
  `node tests/NutriTipid.Tests/gen/gen_planner.js`. Database reads and writes have no tests in the repo.
  Static check: `python3 NutriTipid.Web/tools/verify_step5.py`.

## Still client-side (localStorage) - Phase 2 work

localStorage keys in use: `nutritipid-theme`, `-profile`, `-account`, `-first`, `-onboard`, `-planner`, `-intake`, `-weight`,
`-allergens`, `-dishes`, `-dishmeta`, `-foods`, `-priceboard` (these four board keys are now mirrored from the database by the bridge),
`-accesslog` (all prefixed `nutritipid`). `-pricehistory`, `-usermeta`, `-deactivated` and `-deleted` are gone. `nutritipid-legal` is a postMessage type, not storage.

Everything below lives in the browser only and needs a real backend, database and authentication:

- `nutritipid-theme` - light/dark choice (can stay client-side).
- `nutritipid-profile` - now saved in the database and mirrored into localStorage (see step 3 above); the pages still read the local copy.
- `nutritipid-account` - name, email, member-since.
- The mock session / role (student, clinic, admin) used by login, signup and `theme.js` to route the logo and guard pages.
- Diary / meal log, weight entries and targets (dashboard, progress). The meal plan is in the database since step 5.
- (Done in step 4) Food and price board edits and the admin console's account and audit lists are in the database; `foods.js` stays as the static catalogue the pages start from.
- Clinic patient list and reports (`clinic.js`), consent flags.
- Sign-up, login and forgot-password are real now (Identity). The reset key is emailed, it never goes to the page (step 11).
- The assistant (`assistant.js`) answers from local data only.

## Step 6: food log, weigh-ins, dashboard and clinic view

Moved to the database
- Food log: IntakeLog. API: GET /api/intake?date=, GET /api/intake/foods, POST /api/intake, POST /api/intake/{logId}/remove, POST /api/intake/foods, POST /api/intake/foods/{foodId}/remove (Student).
- Own foods: private FoodItem rows (OwnerUserId), hidden from the board, other users and the planner. Pandesal is stored the same way.
- Weigh-ins: ProgressLog. API: GET /api/progress, POST /api/progress/weighins, POST /api/progress/hold (Student). The forecast is ported in Services/ProgressService.cs.
- Dashboard meals, pesos and calories come from the saved plan and the food log.
- Clinic: GET /api/clinic/patients?q=, GET /api/clinic/patients/{id}, GET /api/clinic/log (Clinic). Consented students only; each report view writes AccessLog.

localStorage keys still written, as copies for client-side readers: nutritipid-intake, nutritipid-foods, nutritipid-weight, nutritipid-week, nutritipid-profile.

Still sample data or client-side (as of step 7)
- Nothing shown to signed-in users is sample data. The landing page keeps its marketing demo.
- The home page contact form sends nothing (it only shows a thank-you message).

Checks: python3 tools/verify_step6.py

## Step 7: meal confirmation and real figures

A planned meal counts as eaten only after the student confirms it on the dashboard ("I followed today's plan", or one tick
per meal). Confirmed meals and added servings are both IntakeLog rows; a confirmed one has `PlanSlot` 0 to 4.

API (Student): GET /api/stats, POST /api/intake/confirm, POST /api/intake/unconfirm (body {date, slot}; slot null = whole day).

All figures come from Services/StatsService.cs (loading) and Services/StatsRules.cs (pure rules), used by the dashboard,
progress page, clinic report and assistant.

- Logged day: a day with at least one confirmed or added item. Averages use logged days only.
- Meals as planned: confirmed / planned meals from the later of Monday and the first plan date through yesterday; today joins once something is confirmed today.
- Budget adherence: logged days with spend within the daily budget / logged days.
- Calories: average over logged days; "days on target" = within 10% of the calorie target; calorie goal % = average / target.
- Protein target hit: logged days that reached the PDRI protein value / logged days.
- FNRI score: the daily score averaged over logged days.
- Vitamin A, Vitamin C, Iron: share of the PDRI (weekly figure = average day / PDRI). Calcium is not in the database.
- Swaps line: swaps accepted this week and their net price difference.
- Trend: the last four calendar weeks; a week with nothing eaten shows "No data".
- "Your week" strip on the dashboard: planned spend plus added items (not what was eaten).

Rules to know
- Only the current week can be confirmed, so Sunday cannot be confirmed from Monday on.
- Future days cannot be confirmed or added to. Days before the first plan cannot be confirmed.
- Swapping a meal or toggling breakfast clears that meal's confirmation. A regenerated plan keeps past confirmations.
- Own foods have calories and price only; pages say so when protein and vitamins may read low.
- Figures use the current nutrient values of each food, so editing a dish's nutrients changes past figures too.
- ActivityLevel.Factor keeps two decimals (1.38, 1.73); ProfileMapper.ExactFactor reads them back as 1.375 and 1.725.

Checks: python3 tools/verify_step7.py. Tests: tests/NutriTipid.Tests/StatsRulesTests.cs.

## Step 8: core planning features

- **Health rule** (`NutritionService.HealthGoal`, mirrored in `profile.js`): diabetes = maintenance only, no cut and no surplus.
  Anemia = no cut, iron counts four times in the planner. BMI under 18.5 = gain, unless diabetes. Hypertension = 1,500 mg
  sodium limit, as before. The profile form disables the target weight while a condition holds it.
- **Weigh-ins** set the profile's weight and calorie target. Reaching the target switches the goal to maintenance. A hold turns
  back into a cut or a gain once the weight is more than 2 kg off the target. When the goal or the target changes, the plans are
  archived and the planner rebuilds the meals still to come.
- **Plans** are per week (`MealPlan.StartDate`). Next week's plan becomes the current one on Monday by itself. Past days, confirmed
  meals and kept meals carry over every rebuild; past and confirmed ones keep the price they were planned at.
- **Variety**: dishes of last week and of two weeks ago are marked down (`PlannerOptions.Recent`). On a low budget few dishes are
  affordable, so there it is mostly the days that change.
- **Weekly report**: `/report?week=yyyy-MM-dd` (student) and `/clinic/report?p=&week=` (clinic, consent checked, each open is
  written to AccessLog). Last four weeks. Same figures as the other pages (`StatsService`).
- **Sold at**: set per dish on the admin board. Only Pork sisig is filled in, it is the one dish the canteen interview names.
- **Less money today** (`DayBudget`): "Today I only have P..." on the planner refits the ticked meals of today. The stored amount
  is those pesos plus what today's other meals cost, so every later rebuild stays inside it. Only the planner and the dashboard's
  day view use it, budget adherence keeps using the usual budget.
- **Not available today** (`DishReport`): in the swap list and the dish sheet of today's meals. The dish is replaced for that
  student for that day only, and the admin board lists it (number of students, no names) for seven days or until it is cleared.
- **Dish nutrients**: the admin form takes all eight. Blank = not known (no `FoodNutrient` row). A dish without a sodium value is
  left out of plans for students with hypertension, because it would count as 0 mg.
- Unknown pages show `Views/Shared/NotFound.cshtml`. API calls keep their bare status codes.

  | Call | Does |
  |---|---|
  | GET `/api/planner/current?next=true` | next week, `next` also works on every planner call below and in the table above |
  | POST `/api/planner/generate` | new field `fresh`: the "Rebuild the rest" button, avoids the dishes it replaces |
  | POST `/api/planner/keep` | `{ day, slot, keep }` keep a meal when the week is rebuilt |
  | POST `/api/planner/hide` | `{ foodId, hide }` leave a dish out of plans and swaps, or allow it again |
  | POST `/api/planner/today` | `{ amount, slots }` less money today, slots 0 to 3 (3 = snacks), amount null = usual budget |
  | POST `/api/planner/unavailable` | `{ foodId }` sold out: replace it today and report it |
  | POST `/api/admin/dishes/{id}/reports/clear` | the admin has seen to a report |

Tests: `tests/NutriTipid.Tests/CorePlanningTests.cs`.

## Step 10: Flask optimizer

- The service is in `NutriTipid.Optimizer/` (see its README). Start it with `run.bat`, port 5001.
- `PlannerService` asks it first for a new week, a rebuilt day and the swap order. `OptimizerClient` answers null when it is off,
  slow (8 s) or wrong, and `PlannerEngine` (C#) does the work instead. After a failed call it is left alone for 30 seconds.
- `PlannerEngine.Optimizer.cs` builds the request from the dishes the student may have and checks every answer against the budget,
  allergens and variety rules. A plan that breaks one is thrown away.
- `MealPlan.Solver` and `SolveMs` record who built each plan. The admin console shows if the service is running
  (GET `/api/admin/optimizer`).
- Swaps show the best 5 (was 3).
- Settings: the `Optimizer` section of appsettings.json. `Optimizer:Key` belongs in user secrets.

Tests: `tests/NutriTipid.Tests/OptimizerTests.cs` and `NutriTipid.Optimizer/test_optimizer.py`.

## Step 11: reset emails, serving size, conditions, study export

- **Password reset**: `EmailService.cs` sends the key in the background (SMTP, `Email` section, secrets in user secrets). The page
  gets the same answer for a known and an unknown email. `KeyThrottle`: one key a minute and five an hour per address, two hundred an
  hour per visitor. It is kept in memory, so it counts per running copy of the app. A second email says when a password changed.
- **Serving size**: the admin dish form edits the description and grams of one serving, the planner's dish sheet reads both from
  the database.
- **Conditions**: kidney disease, heart disease, fatty liver and "another serious illness" work like diabetes: calories stay at
  maintenance and the student is referred. No nutrient limits are applied for them. The list is in `NutritionService.Therapeutic`,
  `profile.js` and `LookupSeed`.
- **Study export**: students opt in on the profile page (`StudyConsent`). The admin console links to
  `/admin/study/participants.csv` and `/admin/study/days.csv` (last four weeks). A random `StudyCode` replaces the name, age is a
  range, BMI a class, and only the planner's rule is given, not the condition. The code can still be traced in the database, so the
  data is pseudonymized, not anonymous.

Tests: `tests/NutriTipid.Tests/EmailServingStudyTests.cs`.

## Step 12: account settings and email check

- `/account` (`SettingsController`, every role): change name, change password (other sessions end within a minute). Students can
  delete their account, which removes every row about them, the clinic's access log of their report included. An account that made
  price changes or clinic views cannot delete itself.
- **Sign-up** makes the account but does not sign in. `/confirm-email` takes the emailed "NT-" key and sets `EmailConfirmed`. Log in
  with an unconfirmed email sends a new key and goes there. Signing up again with an unconfirmed email replaces the first try.
- The admin cannot change the role of an account until its email is confirmed. The console shows "Email not confirmed".
- Accounts from before this step that have a profile or a staff role are marked confirmed at startup (`DbSeeder`). No migration.
