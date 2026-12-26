# Database setup (Neon PostgreSQL) - Windows, Visual Studio 2022

The database is required: the app throws at startup if `ConnectionStrings:NutriTipid` is missing (accounts, roles
and login live in it). Follow these steps to create the database, apply the schema and load the seed data
(67 dishes with PhilFCT nutrient values, lookups).

**Never commit the connection string or the dev password.** They go in user secrets (stored under
`%APPDATA%\Microsoft\UserSecrets`, outside the repo). Do not paste them into `appsettings.json`.

## 1. Create the Neon project

1. Sign up at https://neon.tech (free tier is enough) and create a project, for example `nutritipid`.
2. Open the project dashboard and press **Connect**. Copy the connection string.
3. Neon gives a URI like `postgresql://USER:PASSWORD@ep-xxxx-pooler.region.aws.neon.tech/neondb?sslmode=require`.
   Npgsql wants the key=value form, so rewrite it as:

   ```
   Host=ep-xxxx.region.aws.neon.tech;Database=neondb;Username=USER;Password=PASSWORD;SSL Mode=Require;Trust Server Certificate=true
   ```

   Use the direct host (without `-pooler`) for migrations. If the password contains `;` wrap it in double quotes.

## 2. Store the secrets

Open a terminal in `NutriTipid.Web` (the folder that holds `NutriTipid.Web.csproj`):

```
dotnet user-secrets set "ConnectionStrings:NutriTipid" "Host=...;Database=...;Username=...;Password=...;SSL Mode=Require;Trust Server Certificate=true"
dotnet user-secrets set "Seed:DevPassword" "pick-a-password-you-will-remember"
```

`Seed:DevPassword` is the password for the three test accounts (at least 6 characters). If you skip it the app
still starts but does not create the accounts.

## 3. Install the EF tool and create the schema

```
dotnet tool install --global dotnet-ef --version 8.0.11
dotnet ef migrations add InitialCreate
dotnet ef database update
```

(If the tool is already installed, use `dotnet tool update --global dotnet-ef --version 8.0.11`.)

Package Manager Console equivalent (Tools > NuGet Package Manager > Package Manager Console, Default project
`NutriTipid.Web`, Startup project `NutriTipid.Web`):

```
Add-Migration InitialCreate
Update-Database
```

The migration files appear in `Migrations/`. Commit them (they contain no secrets). The seed data (lookups,
67 dishes, nutrients, allergens) is part of the migration.

## 4. Run and check

Press F5 (profile `http`). On start the app creates the roles `Student`, `Clinic`, `Admin` and the accounts
`student@nutritipid.test`, `clinic@nutritipid.test`, `admin@nutritipid.test` with the dev password. The student
account also gets a sample profile. The console log shows "Created development account ...".

Confirm in the Neon dashboard under **SQL Editor**:

```sql
SELECT count(*) FROM "FoodItem";            -- 67
SELECT count(*) FROM "FoodNutrient";        -- 536
SELECT count(*) FROM "FoodAllergen";        -- 105
SELECT "UserName", "IsActive" FROM "AppUsers";   -- the three test accounts
SELECT * FROM "AppRoles";                   -- Student, Clinic, Admin
```

## 5. Accounts and pages (ASP.NET Identity)

Log in at `/login` with the test accounts (password = your `Seed:DevPassword`):

| Account | Role | Lands on | Can open |
| --- | --- | --- | --- |
| `student@nutritipid.test` | Student | `/dashboard` (it has a sample profile) | `/dashboard`, `/planner`, `/progress`, `/onboard`, `/profiler` |
| `clinic@nutritipid.test` | Clinic | `/clinic` | `/clinic`, `/clinic/patient` |
| `admin@nutritipid.test` | Admin | `/admin` | `/admin`, `/admin/console` |

New sign-ups get the Student role and go to `/onboard`. A student with no profile row is sent to `/onboard` after
login. Opening a page of another role shows `/access-denied`. Five wrong passwords lock the account for 5 minutes.
Forgot password emails an "NT-" key, a 6-digit code tied to the account (see "Email for sign-ups and password resets" below).

**Display name column.** Signup stores the full name in `AppUsers.DisplayName` (max 100). After pulling this change run:

```
dotnet ef migrations add AddDisplayName
dotnet ef database update
```

Until then login fails (the column does not exist yet). The test accounts get their display names on the next start.

**Step 3 (profile API).** No schema change and no new migration: the lookup seeds already match the prototype
(3 conditions, 7 allergen groups, 5 activity levels). Nothing to run beyond building the app.

**Step 4 (admin board and console).** No schema change and no new migration. Nothing to run beyond building the app.
New dishes and allergens get ids from the PostgreSQL sequences; the app moves each sequence past the seeded ids before its
first insert (`setval`), so no manual SQL is needed. Price changes write to `"PriceHistory"`, deactivate and delete set
`"AppUsers"."IsActive"` and `"RemovedAt"`. To look at them in the Neon SQL Editor:

```sql
SELECT * FROM "PriceHistory" ORDER BY "UpdatedAt" DESC;
SELECT "Email", "IsActive", "RemovedAt" FROM "AppUsers";
SELECT "Name", "Price", "IsActive" FROM "FoodItem" WHERE "FoodId" > 67;   -- dishes added on the admin board
```

**Step 5 (meal planner).** No schema change and no new migration: plans use the existing `MealPlan`, `MealPlanDetail` and
`SwapHistory` tables.

## Troubleshooting

- "ConnectionStrings:NutriTipid is not set" at startup: run the `user-secrets set` command from inside `NutriTipid.Web`.
- "Database has pending migrations": run `dotnet ef database update`, then start the app again.
- SSL or timeout errors: Neon free projects suspend when idle, the first connection can take a few seconds. Retry.
- Changing the model later: `dotnet ef migrations add <Name>` then `dotnet ef database update`.
- Regenerating dish seed data: `python3 tools/gen_seed.py`, then add a new migration.
- Static model check (no SDK needed): `python3 tools/verify_model.py`.


## Step 6 migration (required)

FoodItem gains a nullable OwnerUserId (private own foods). The unique name index now covers public foods only. This differs from the project's data dictionary, so update the dictionary.
Food queries fail until the migration is applied. From the NutriTipid.Web folder:

    dotnet ef migrations add AddPrivateFoods
    dotnet ef database update

## Step 7 migration (required)

IntakeLog gains a nullable `PlanSlot` integer (null = added by hand, 0 to 4 = a confirmed planned meal) and a unique index
on (UserId, LogDate, PlanSlot, FoodId) where PlanSlot is not null, so a double tap cannot record a meal twice. This differs
from the project's data dictionary, so update the dictionary. Existing rows stay and count as added by hand.
The app fails on food queries until the migration is applied. Stop the app, then from the NutriTipid.Web folder:

    dotnet ef migrations add AddPlanConfirmation
    dotnet ef database update

## Step 8 migration (required)

One migration for the core planning features. It adds `MealPlanDetail.Kept`, `MealPlan.ExtraRice`, `FoodItem.SoldAt`
(Canteen, Carinderia, Both or null) and three tables: `UserHiddenFood` (UserId, FoodId), `DayBudget` (UserId, BudgetDate,
Amount) and `DishReport` (ReportId, UserId, FoodId, ReportDate, ClearedAt). Existing rows stay as they are. This
differs from the project's data dictionary, so update the dictionary.
The app fails on food and plan queries until it is applied. Stop the app, then from the NutriTipid.Web folder:

    dotnet ef migrations add AddCorePlanning
    dotnet ef database update

On the next start `DbSeeder` also applies the health rule once to saved profiles: a student with diabetes or anemia who still
had a calorie cut is moved to maintenance, an underweight student to gaining.

## Step 10 migration (required)

Adds `MealPlan.Solver` (MILP or Local) and `MealPlan.SolveMs`, so the console can show who built the plans. Stop the app, then
from the NutriTipid.Web folder:

    dotnet ef migrations add AddPlanSolver
    dotnet ef database update

## Step 11 migration (same one as step 10)

`AddPlanSolver` now also adds `UserProfile.StudyConsent`, `UserProfile.StudyCode` and four health conditions. If you have not
made it yet, the command above covers both steps. If you already have, make one more:

    dotnet ef migrations add AddStudyExport
    dotnet ef database update

## Email for sign-ups and password resets

1. Use a Gmail account made for the project. Turn on 2-Step Verification, then make an app password at
   https://myaccount.google.com/apppasswords (school accounts often do not allow it).
2. In `NutriTipid.Web`:

       dotnet user-secrets set "Email:User" "your-project-account@gmail.com"
       dotnet user-secrets set "Email:Password" "the 16 letter app password"

3. Restart the app. The Gmail password itself is never used, and neither value goes in appsettings.json.

Without these the key is written to the output window in development, and sign-ups and resets are switched off anywhere else. Emails that fail
are logged as "An email could not be sent". The test accounts end in `.test`, so their keys cannot arrive: test with a real address.
