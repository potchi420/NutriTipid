# NutriTipid optimizer

The Flask service behind the 7-day plan (Module 3) and the swap ranking (Module 5). Python 3.10 or newer.

**Start it:** double-click `run.bat`. The first run makes `.venv` and installs the packages, then the service listens on
http://127.0.0.1:5001. Leave the window open and start NutriTipid.Web as usual. When it is not running, the web app plans
with its own C# planner, so nothing breaks.

**Test it:** `.venv\Scripts\python.exe -m unittest`

| Call | Does |
|---|---|
| GET `/health` | is it up |
| POST `/optimize` | builds the days that need meals, `optimizer.py`, `scipy.optimize.milp` |
| POST `/rank` | top 5 swaps, `ranker.py`, cosine similarity (scikit-learn) plus rules |

## The model

- **Variables:** servings of each dish per day (0 or 1) and cups of plain rice (whole numbers).
- **Hard limits:** the day's budget, daily sodium (1,500 mg with hypertension, else 2,000), a dish at most twice a week, liver
  once, processed meat twice, one breakfast, two different main meals, one or two snacks, 1 to 2 cups of rice per ulam (3 with
  extra rice). Allergens, hidden and sold out dishes are never in the pool.
- **Objective:** minimize cost and distance from the calorie target, reward protein, iron, vitamin A and vitamin C up to 100% of
  the PDRI. Dishes of the last two weeks cost a little extra.
- **How it is solved:** each day alone first, then pairs of days together until no pair improves or `OPTIMIZER_SECONDS` is up
  (`status` in the answer says which). Solving seven days in one program was too slow for a web page and gave worse plans in
  the same time. The result is a very good plan, not a proven optimum.

## Settings (environment variables)

| Name | Default | |
|---|---|---|
| `PORT`, `HOST` | 5001, 127.0.0.1 | |
| `OPTIMIZER_SECONDS` | 2.5 | time for one plan |
| `OPTIMIZER_KEY` | empty | shared secret, set the same value as `Optimizer:Key` in the web app's user secrets |

Online: `gunicorn app:app --bind 0.0.0.0:$PORT --threads 4 --timeout 30`, set `OPTIMIZER_KEY`, and point `Optimizer:BaseUrl` to it.
