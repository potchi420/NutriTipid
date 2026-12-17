# Database setup (Neon PostgreSQL) - Windows, Visual Studio 2022

The app runs without a database (it just logs a warning and the pages stay client-side). Follow these steps to
create the database, apply the schema and load the seed data (67 dishes with PhilFCT nutrient values, lookups).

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

## Troubleshooting

- "Connection string 'NutriTipid' was not found": run the `user-secrets set` command from inside `NutriTipid.Web`.
- "Database has pending migrations": run `dotnet ef database update`, then start the app again.
- SSL or timeout errors: Neon free projects suspend when idle, the first connection can take a few seconds. Retry.
- Changing the model later: `dotnet ef migrations add <Name>` then `dotnet ef database update`.
- Regenerating dish seed data: `python3 tools/gen_seed.py`, then add a new migration.
- Static model check (no SDK needed): `python3 tools/verify_model.py`.
