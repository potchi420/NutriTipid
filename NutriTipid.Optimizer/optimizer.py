"""The 7-day meal plan as a mixed integer linear program (scipy.optimize.milp).

Decision variables are whole servings: every dish is bought once or not at all
in a day, and plain rice in whole cups. The model minimizes cost and rewards
FNRI fulfillment under the budget, sodium and serving limits.

Solving all seven days in one program is too slow for a web page, because the
days are interchangeable. So each day is solved on its own first, and then
pairs of days are solved again together until no pair improves the week or the
time is up. Every solve is the same model, `_solve`, on one or two days.
"""
import itertools
import math
import time

import numpy as np
from scipy.optimize import Bounds, LinearConstraint, milp
from scipy.sparse import coo_matrix

SLOTS = 5  # breakfast, lunch, dinner, snack, second snack
REWARDED = ("protein", "iron", "vitA", "vitC")
NUTRIENTS = ("kcal", "protein", "sodium", "iron", "vitA", "vitC")

# Objective weights, the same scale as the planner in the web app.
W_COST = 0.5         # the whole budget spent
W_SHARE = 0.15       # one slot taking more than its share of the budget
W_REPEAT = 0.4       # a second serving of the same dish in the week
W_UNDER = 60.0       # energy under 90% of the target
W_OVER = 10.0        # energy over 110%
W_OFF = 0.8          # energy off the target inside that band
W_PACKED = 5.0       # a meal nothing on the board fits
W_NO_BREAKFAST = 50.0  # a campus breakfast that could not be bought
W_SODIUM = 60.0      # sodium over the limit, only when meals that stay cause it
SHARE = {"main": 0.4, "snack": 0.2}

MAX_PER_WEEK = 2
TAG_LIMITS = {"liver": 1, "processed": 2}


class InputError(ValueError):
    """The request cannot be used, the message says why."""


class _Model:
    """Rows and columns collected one by one, then handed to milp."""

    def __init__(self):
        self.cost, self.low, self.high, self.whole = [], [], [], []
        self.rows, self.cols, self.vals, self.lb, self.ub = [], [], [], [], []

    def var(self, cost=0.0, high=1.0, whole=True):
        self.cost.append(cost)
        self.low.append(0.0)
        self.high.append(high)
        self.whole.append(1 if whole else 0)
        return len(self.cost) - 1

    def add(self, terms, low, high):
        row = len(self.lb)
        for col, val in terms:
            self.rows.append(row)
            self.cols.append(col)
            self.vals.append(val)
        self.lb.append(low)
        self.ub.append(high)

    def solve(self, seconds, gap):
        shape = (len(self.lb), len(self.cost))
        matrix = coo_matrix((self.vals, (self.rows, self.cols)), shape=shape).tocsr()
        result = milp(
            np.array(self.cost),
            constraints=LinearConstraint(matrix, self.lb, self.ub),
            integrality=np.array(self.whole),
            bounds=Bounds(np.array(self.low), np.array(self.high)),
            options={"time_limit": max(0.05, seconds), "mip_rel_gap": gap},
        )
        return None if result.x is None else result.x


class WeekOptimizer:
    def __init__(self, data):
        self.refs = data["refs"]
        self.base = data["base"]
        self.rice = data["rice"]
        self.max_cups = data["maxCups"]
        self.dishes = data["dishes"]
        self.days = data["days"]
        self.by_id = {d["id"]: d for d in self.dishes}
        self.solves = 0

    # ---------- the model ----------

    def _solve(self, which, used, tags, seconds, gap=1e-3):
        """Solve the given days together. used and tags count the servings on the other days."""
        m = _Model()
        plans = [self._add_day(m, day, used) for day in which]

        for dish in self.dishes:
            cols = [p["use"][k] for p in plans for k in p["use"] if k[1] == dish["id"]]
            if len(cols) < 2:
                continue
            m.add([(c, 1) for c in cols], 0, max(0, MAX_PER_WEEK - used.get(dish["id"], 0)))
            if len(which) > 1:
                extra = m.var(W_REPEAT, len(which), whole=False)
                m.add([(c, 1) for c in cols] + [(extra, -1)], -math.inf, 1)
        for tag, limit in TAG_LIMITS.items():
            cols = [c for p in plans for k, c in p["use"].items() if self.by_id[k[1]]["tag"] == tag]
            if cols:
                m.add([(c, 1) for c in cols], 0, max(0, limit - tags.get(tag, 0)))

        self.solves += 1
        x = m.solve(seconds, gap)
        if x is None:
            return None
        return [self._read_day(p, x) for p in plans]

    def _add_day(self, m, index, used):
        day = self.days[index]
        stay = day["stay"]
        budget = max(1.0, day["budget"])
        limit = max(day["budget"], sum(s["price"] for s in stay if s))
        fixed = {n: 0.0 for n in NUTRIENTS}
        price = 0.0
        for s in stay:
            if s:
                price += s["price"]
                for n in NUTRIENTS:
                    fixed[n] += s[n]
        buys_breakfast = stay[0] is None and not day["homeBreakfast"]
        if stay[0] is None and day["homeBreakfast"]:
            for n in NUTRIENTS:
                fixed[n] += self.base[n]

        blocked = set(day["unavailable"]) | {s["id"] for s in stay if s and s["id"] is not None}
        free = [d for d in self.dishes
                if d["id"] not in blocked and used.get(d["id"], 0) < MAX_PER_WEEK and d["price"] <= limit]
        use = {}      # (part, dish id) -> column
        price_terms = []
        totals = {n: [] for n in NUTRIENTS}

        def serving(part, dish, share):
            cost = (W_COST + W_SHARE / share) * dish["price"] / budget
            cost += W_REPEAT * used.get(dish["id"], 0) + dish["recent"]
            col = use[(part, dish["id"])] = m.var(cost)
            price_terms.append((col, dish["price"]))
            for n in NUTRIENTS:
                totals[n].append((col, dish[n]))
            return col

        # lunch and dinner: two different dishes, ulam with rice or a rice meal
        need = sum(1 for s in stay[1:3] if s is None)
        ulam, cups = [], None
        if need:
            mains = [d for d in free if d["kind"] == "ricemeal" or (d["kind"] == "ulam" and self.rice)]
            cols = [serving("main", d, SHARE["main"]) for d in mains]
            packed = m.var(W_PACKED, need)
            m.add([(c, 1) for c in cols] + [(packed, 1)], need, need)
            ulam = [use[("main", d["id"])] for d in mains if d["kind"] == "ulam"]
            if ulam:
                cost = (W_COST + W_SHARE / SHARE["main"]) * self.rice["price"] / budget
                cups = m.var(cost, need * self.max_cups)
                price_terms.append((cups, self.rice["price"]))
                for n in NUTRIENTS:
                    totals[n].append((cups, self.rice[n]))
                # every ulam comes with 1 to max_cups cups
                m.add([(cups, 1)] + [(c, -1) for c in ulam], 0, math.inf)
                m.add([(cups, 1)] + [(c, -self.max_cups) for c in ulam], -math.inf, 0)

        # one or two snacks
        first, second = stay[3], stay[4]
        most = 0
        if first is None:
            most = 1 if second or day["oneSnack"] else 2
        elif second is None and not first["packed"] and not day["oneSnack"]:
            most = 1
        if most:
            cols = [serving("snack", d, SHARE["snack"]) for d in free if d["kind"] == "snack"]
            if first is None and second is None:
                packed = m.var(W_PACKED, 1)
                m.add([(c, 1) for c in cols] + [(packed, 1)], 1, most)
                m.add([(c, 1) for c in cols] + [(packed, most)], 0, most)
            elif cols:
                m.add([(c, 1) for c in cols], 0, most)

        # breakfast on campus: a rice meal, not the one eaten later that day
        if buys_breakfast:
            meals = [d for d in free if d["kind"] == "ricemeal"]
            cols = [serving("breakfast", d, SHARE["main"]) for d in meals]
            home = m.var(W_NO_BREAKFAST)
            for n in NUTRIENTS:
                totals[n].append((home, self.base[n]))
            m.add([(c, 1) for c in cols] + [(home, 1)], 1, 1)
            for d in meals:
                later = use.get(("main", d["id"]))
                if later is not None:
                    m.add([(use[("breakfast", d["id"])], 1), (later, 1)], 0, 1)

        # budget: a hard limit
        m.add(price_terms, 0, max(0.0, limit - price))

        # sodium: a hard limit, unless meals that stay already break it
        cap = self.refs["sodiumLimit"]
        if any(s and not s["packed"] for s in stay):
            over = m.var(W_SODIUM, math.inf, whole=False)
            m.add([(c, v / cap) for c, v in totals["sodium"]] + [(over, -1)], -math.inf, 1 - fixed["sodium"] / cap)
        else:
            m.add(totals["sodium"], 0, max(0.0, cap - fixed["sodium"]))

        # FNRI fulfillment: each nutrient is rewarded up to 100% of its target
        for n in REWARDED:
            weight = self.refs["ironWeight"] if n == "iron" else 1.0
            met = m.var(-weight, 1.0, whole=False)
            target = self.refs[n]
            m.add([(c, v / target) for c, v in totals[n]] + [(met, -1)], -fixed[n] / target, math.inf)

        # energy: close to the target, far below it costs most
        target = self.refs["kcal"]
        share = [(c, v / target) for c, v in totals["kcal"]]
        have = fixed["kcal"] / target
        under, over = m.var(W_UNDER, math.inf, False), m.var(W_OVER, math.inf, False)
        up, down = m.var(W_OFF, math.inf, False), m.var(W_OFF, math.inf, False)
        m.add(share + [(under, 1)], 0.9 - have, math.inf)
        m.add(share + [(over, -1)], -math.inf, 1.1 - have)
        m.add(share + [(up, -1), (down, 1)], 1 - have, 1 - have)
        return {"use": use, "cups": cups}

    def _read_day(self, plan, x):
        picked = {"breakfast": [], "main": [], "snack": []}
        for (part, dish), col in plan["use"].items():
            if x[col] > 0.5:
                picked[part].append(dish)
        picked["cups"] = int(round(x[plan["cups"]])) if plan["cups"] is not None else 0
        return picked

    # ---------- the week ----------

    def run(self, seconds):
        start = time.perf_counter()
        end = start + seconds
        build = [i for i, d in enumerate(self.days) if d["build"] and any(s is None for s in d["stay"][:4])]
        nothing = {"breakfast": [], "main": [], "snack": [], "cups": 0}
        week = {i: nothing for i in build}
        for n, i in enumerate(build):
            left = end - time.perf_counter()
            solved = self._solve([i], *self._counts(week, {i}), seconds=max(0.3, left / (len(build) - n)))
            if solved:
                week[i] = solved[0]
        best = self.value(week)

        pairs = list(itertools.combinations(build, 2))
        np.random.default_rng(7).shuffle(pairs)
        quiet, turn = 0, 0
        while quiet < len(pairs) and time.perf_counter() < end:
            pair = [int(i) for i in pairs[turn % len(pairs)]]
            turn += 1
            quiet += 1
            solved = self._solve(pair, *self._counts(week, set(pair)), seconds=end - time.perf_counter())
            if solved:
                trial = {**week, **dict(zip(pair, solved))}
                value = self.value(trial)
                if value < best - 1e-6:
                    week, best, quiet = trial, value, 0
        settled = quiet >= len(pairs)
        days = [self._describe(i, week.get(i)) for i in range(len(self.days))]
        return {
            "solver": "scipy.optimize.milp",
            "status": "settled" if settled else "time limit",
            "objective": round(best, 4),
            "solves": self.solves,
            "ms": round((time.perf_counter() - start) * 1000),
            "days": days,
        }

    def _counts(self, week, skip):
        """Servings per dish and per tag, meals that stay included, without the picks of the skipped days."""
        used, tags = {}, {}

        def count(dish, tag):
            if dish is None:
                return
            used[dish] = used.get(dish, 0) + 1
            if tag:
                tags[tag] = tags.get(tag, 0) + 1

        for i, day in enumerate(self.days):
            for s in day["stay"]:
                if s:
                    count(s["id"], s["tag"])
            if i in week and i not in skip:
                for part in ("breakfast", "main", "snack"):
                    for dish in week[i][part]:
                        count(dish, self.by_id[dish]["tag"])
        return used, tags

    def _totals(self, i, picked):
        """What the day comes to. A breakfast that is not bought is the one from home."""
        day = self.days[i]
        t = {n: 0.0 for n in NUTRIENTS + ("price",)}
        for s in day["stay"]:
            if s:
                for n in t:
                    t[n] += s[n]
        picked = picked or {"breakfast": [], "main": [], "snack": [], "cups": 0}
        for part in ("breakfast", "main", "snack"):
            for dish in picked[part]:
                for n in t:
                    t[n] += self.by_id[dish][n]
        if picked["cups"]:
            for n in t:
                t[n] += picked["cups"] * self.rice[n]
        if day["stay"][0] is None and not picked["breakfast"]:
            for n in NUTRIENTS:
                t[n] += self.base[n]
        return t

    def value(self, week):
        """The objective of the whole week, lower is better."""
        total = 0.0
        servings = {}
        for day in self.days:
            for s in day["stay"]:
                if s and s["id"] is not None:
                    servings[s["id"]] = servings.get(s["id"], 0) + 1
        for i, picked in week.items():
            day, t = self.days[i], self._totals(i, picked)
            budget, stay = max(1.0, day["budget"]), day["stay"]
            for part, share in (("breakfast", 0.4), ("main", 0.4), ("snack", 0.2)):
                for dish in picked[part]:
                    d = self.by_id[dish]
                    total += (W_COST + W_SHARE / share) * d["price"] / budget + d["recent"]
                    servings[dish] = servings.get(dish, 0) + 1
            if picked["cups"]:
                total += picked["cups"] * (W_COST + W_SHARE / 0.4) * self.rice["price"] / budget
            total += W_PACKED * (sum(1 for s in stay[1:3] if s is None) - len(picked["main"]))
            if stay[3] is None and stay[4] is None and not picked["snack"]:
                total += W_PACKED
            if stay[0] is None and not day["homeBreakfast"] and not picked["breakfast"]:
                total += W_NO_BREAKFAST
            for n in REWARDED:
                total -= (self.refs["ironWeight"] if n == "iron" else 1) * min(1, t[n] / self.refs[n])
            energy = t["kcal"] / self.refs["kcal"]
            total += W_OFF * abs(energy - 1) + W_UNDER * max(0, 0.9 - energy) + W_OVER * max(0, energy - 1.1)
            total += W_SODIUM * max(0, t["sodium"] / self.refs["sodiumLimit"] - 1)
        return total + W_REPEAT * sum(max(0, n - 1) for n in servings.values())

    def _describe(self, i, picked):
        """Slots in order: {stay: slot}, {id, cups} or {packed: true}, with the day's totals and FNRI score."""
        t = self._totals(i, picked)
        out = {"built": picked is not None, "slots": [], "fnri": fnri_score(t, self.refs)}
        out.update({k: round(v, 2) for k, v in t.items()})
        if picked is None:
            return out
        stay = self.days[i]["stay"]
        mains = sorted(picked["main"], key=lambda d: (-self.by_id[d]["kcal"], d))
        ulam = [d for d in mains if self.by_id[d]["kind"] == "ulam"]
        share, extra = divmod(picked["cups"], len(ulam)) if ulam else (0, 0)
        cups = {d: share + (1 if n < extra else 0) for n, d in enumerate(ulam)}
        snacks = sorted(picked["snack"], key=lambda d: (-self.by_id[d]["price"], d))

        def slot(source, index):
            if stay[index] is not None:
                return {"stay": index}
            if not source:
                return {"packed": True}
            dish = source.pop(0)
            return {"id": dish, "cups": cups.get(dish, 0)}

        out["slots"] = [slot(list(picked["breakfast"]), 0), slot(mains, 1), slot(mains, 2)]
        if stay[3] is None and not snacks and stay[4] is not None:
            out["slots"].append({"stay": 4})  # nothing before the second snack: it moves up
            return out
        out["slots"].append(slot(snacks, 3))
        if stay[4] is not None or snacks:
            out["slots"].append(slot(snacks, 4))
        return out


def fnri_score(totals, refs):
    """0 to 100: energy, protein, iron, vitamins A and C, less a penalty for sodium over the limit.

    The same formula as NutritionService.FnriScore in the web app.
    """
    ratio = totals["kcal"] / refs["kcal"]
    parts = [100.0 if 0.9 <= ratio <= 1.1 else max(0.0, 100 - abs(ratio - 1) * 200)]
    parts += [min(100.0, 100 * totals[n] / refs[n]) for n in REWARDED]
    score = sum(parts) / len(parts)
    over = totals["sodium"] - refs["sodiumLimit"]
    if over > 0:
        score = max(0.0, score - min(30.0, over / 10))
    return math.floor(score * 10 + 0.5) / 10


# ---------- reading the request ----------

def _number(source, key, where, low=0.0, high=1e6):
    value = source.get(key)
    if isinstance(value, bool) or not isinstance(value, (int, float)) or not math.isfinite(value) or not low <= value <= high:
        raise InputError(f"{where}.{key} must be a number from {low:g} to {high:g}")
    return float(value)


def _object(value, where):
    if not isinstance(value, dict):
        raise InputError(f"{where} must be an object")
    return value


def _food(source, where):
    source = _object(source, where)
    out = {n: _number(source, n, where) for n in NUTRIENTS}
    out["price"] = _number(source, "price", where)
    return out


def _id(value, where):
    if isinstance(value, bool) or not isinstance(value, int):
        raise InputError(f"{where} must be a whole number")
    return value


def parse(body):
    """Check the JSON body and fill in the optional parts. Raises InputError."""
    body = _object(body, "body")
    refs = _object(body.get("refs"), "refs")
    data = {
        "refs": {n: _number(refs, n, "refs", 0.001) for n in ("kcal", "protein", "iron", "vitA", "vitC", "sodiumLimit")},
        "base": {n: _number(_object(body.get("base"), "base"), n, "base") for n in NUTRIENTS},
        "rice": _food(body["rice"], "rice") if body.get("rice") else None,
        "maxCups": _id(body.get("maxCups", 2), "maxCups"),
        "dishes": [],
        "days": [],
    }
    data["refs"]["ironWeight"] = _number(refs, "ironWeight", "refs", 0, 100) if "ironWeight" in refs else 1.0
    if not 1 <= data["maxCups"] <= 5:
        raise InputError("maxCups must be from 1 to 5")

    dishes = body.get("dishes")
    if not isinstance(dishes, list) or len(dishes) > 500:
        raise InputError("dishes must be a list of at most 500")
    for i, d in enumerate(dishes):
        where = f"dishes[{i}]"
        dish = _food(d, where)
        dish["id"] = _id(d.get("id"), where + ".id")
        dish["kind"] = d.get("kind")
        if dish["kind"] not in ("ulam", "ricemeal", "snack"):
            raise InputError(where + ".kind must be ulam, ricemeal or snack")
        dish["tag"] = d.get("tag")
        dish["recent"] = _number(d, "recent", where, 0, 100) if "recent" in d else 0.0
        data["dishes"].append(dish)
    if len({d["id"] for d in data["dishes"]}) != len(data["dishes"]):
        raise InputError("dishes must have different ids")

    days = body.get("days")
    if not isinstance(days, list) or not 1 <= len(days) <= 7:
        raise InputError("days must be a list of 1 to 7")
    for i, d in enumerate(days):
        where = f"days[{i}]"
        d = _object(d, where)
        stay = d.get("stay") or [None] * SLOTS
        if not isinstance(stay, list) or len(stay) != SLOTS:
            raise InputError(f"{where}.stay must have {SLOTS} entries")
        meals = []
        for n, s in enumerate(stay):
            if s is None:
                meals.append(None)
                continue
            meal = _food(s, f"{where}.stay[{n}]")
            meal["id"] = None if s.get("id") is None else _id(s["id"], f"{where}.stay[{n}].id")
            meal["tag"] = s.get("tag")
            meal["packed"] = bool(s.get("packed"))
            meals.append(meal)
        out = d.get("unavailable") or []
        if not isinstance(out, list):
            raise InputError(where + ".unavailable must be a list")
        data["days"].append({
            "build": bool(d.get("build", True)),
            "budget": _number(d, "budget", where),
            "homeBreakfast": bool(d.get("homeBreakfast", True)),
            "oneSnack": bool(d.get("oneSnack", False)),
            "unavailable": [_id(x, where + ".unavailable") for x in out],
            "stay": meals,
        })
    return data
