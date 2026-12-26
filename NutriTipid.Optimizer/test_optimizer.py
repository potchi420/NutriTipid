"""Run with: .venv\\Scripts\\python.exe -m unittest"""
import copy
import unittest

import app as service
from optimizer import InputError, WeekOptimizer, fnri_score, parse
from ranker import parse_rank, rank


def food(id, kind, price, kcal, protein, sodium=200, iron=2, vitA=80, vitC=8, tag=None, **more):
    return dict(id=id, kind=kind, price=price, kcal=kcal, protein=protein, sodium=sodium, iron=iron, vitA=vitA,
                vitC=vitC, tag=tag, **more)


BODY = {
    "refs": dict(kcal=1800, protein=62, iron=28, vitA=600, vitC=60, sodiumLimit=2000, ironWeight=1),
    "base": dict(kcal=450, protein=15.5, sodium=300, iron=7, vitA=150, vitC=15),
    "rice": dict(price=12, kcal=206, protein=3.4, sodium=2, iron=0.6, vitA=0, vitC=0),
    "maxCups": 2,
    "dishes": [food(i, "ulam", 20 + 5 * (i % 9), 120 + 17 * i, 8 + i, sodium=150 + 30 * (i % 8), iron=1 + i % 6)
               for i in range(1, 17)]
              + [food(20, "ulam", 45, 220, 24, iron=13, vitA=4000, tag="liver"),
                 food(21, "ulam", 40, 230, 22, iron=11, vitA=3000, tag="liver")]
              + [food(i, "ricemeal", 20 + 5 * (i % 4), 190 + 20 * (i % 5), 5) for i in range(30, 35)]
              + [food(i, "snack", 10 + (i % 3) * 5, 110 + 10 * (i % 6), 2) for i in range(40, 48)],
    "days": [dict(budget=120) for _ in range(7)],
}
STAY = food(99, "ulam", 60, 500, 25)


def body(**changes):
    out = copy.deepcopy(BODY)
    out.update(copy.deepcopy(changes))
    return out


def run(b, seconds=0.8):
    return WeekOptimizer(parse(b)).run(seconds)


def picks(result):
    return [[s["id"] for s in d["slots"] if "id" in s] for d in result["days"]]


class Plans(unittest.TestCase):
    def test_every_limit_holds(self):
        result = run(body())
        self.assertEqual(7, len(result["days"]))
        tags = {d["id"]: d["tag"] for d in BODY["dishes"]}
        week = [i for day in picks(result) for i in day]
        self.assertTrue(all(week.count(i) <= 2 for i in week))
        self.assertLessEqual(sum(tags[i] == "liver" for i in week), 1)
        for day, ids in zip(result["days"], picks(result)):
            self.assertLessEqual(day["price"], 120)
            self.assertLessEqual(day["sodium"], 2000)
            self.assertIn(len(day["slots"]), (4, 5))
            self.assertEqual(len(ids), len(set(ids)))
            self.assertEqual({"packed": True}, day["slots"][0])
            for s in day["slots"][1:3]:
                self.assertIn(s["cups"], (1, 2) if s["id"] < 30 else (0,))
            for s in day["slots"][3:]:
                self.assertEqual(0, s["cups"])

    def test_the_totals_are_the_sum_of_the_servings(self):
        by_id = {d["id"]: d for d in BODY["dishes"]}
        for day in run(body())["days"]:
            price = sum(by_id[s["id"]]["price"] + 12 * s["cups"] for s in day["slots"] if "id" in s)
            kcal = 450 + sum(by_id[s["id"]]["kcal"] + 206 * s["cups"] for s in day["slots"] if "id" in s)
            self.assertAlmostEqual(price, day["price"], 1)
            self.assertAlmostEqual(kcal, day["kcal"], 1)

    def test_no_money_means_meals_from_home(self):
        days = [dict(budget=0)] + [dict(budget=120)] * 6
        result = run(body(days=days))
        self.assertEqual([{"packed": True}] * 4, result["days"][0]["slots"])
        self.assertEqual(0, result["days"][0]["price"])

    def test_no_dishes_at_all(self):
        result = run(body(dishes=[]))
        self.assertTrue(all(s == {"packed": True} for d in result["days"] for s in d["slots"]))

    def test_no_rice_leaves_the_rice_meals(self):
        ids = [i for day in picks(run(body(rice=None))) for i in day]
        self.assertTrue(ids and all(i >= 30 for i in ids))

    def test_a_campus_breakfast_is_bought(self):
        result = run(body(days=[dict(budget=120, homeBreakfast=False)] + [dict(budget=120)] * 6))
        self.assertIn(result["days"][0]["slots"][0]["id"], range(30, 35))
        self.assertLessEqual(result["days"][0]["price"], 120)

    def test_an_earlier_week_makes_a_dish_rare(self):
        first = picks(run(body()))
        used = {i for day in first for i in day}
        dishes = copy.deepcopy(BODY["dishes"])
        for d in dishes:
            d["recent"] = 1.5 if d["id"] in used else 0
        again = [i for day in picks(run(body(dishes=dishes))) for i in day]
        self.assertLess(sum(i in used for i in again), sum(len(d) for d in first))


class MealsThatStay(unittest.TestCase):
    def day(self, stay, **more):
        days = [dict(budget=120, build=False, stay=[dict(BODY["base"], price=0, packed=True)] * 4 + [None])] * 6
        return run(body(days=[dict(budget=120, stay=stay, **more)] + days))["days"][0]

    def test_a_kept_lunch(self):
        day = self.day([None, STAY, None, None, None])
        self.assertEqual({"stay": 1}, day["slots"][1])
        self.assertLessEqual(day["price"], 120)
        self.assertIn("id", day["slots"][2])

    def test_over_the_budget_fills_with_packed_meals(self):
        day = self.day([None, dict(STAY, price=200), None, None, None])
        self.assertEqual([{"packed": True}, {"stay": 1}, {"packed": True}, {"packed": True}], day["slots"])

    def test_a_second_snack_moves_up_when_nothing_fits_before_it(self):
        snack = food(98, "snack", 60, 100, 2)
        self.assertEqual([{"packed": True}, {"stay": 1}, {"packed": True}, {"stay": 4}],
                         self.day([None, dict(STAY, price=60), None, None, snack])["slots"])

    def test_one_snack(self):
        snack = food(98, "snack", 10, 100, 2)
        self.assertEqual(4, len(self.day([None, None, None, snack, None], oneSnack=True, )["slots"]))

    def test_unavailable_dishes_are_skipped_that_day(self):
        gone = list(range(1, 17))
        day = self.day([None] * 5, unavailable=gone)
        self.assertFalse(set(gone) & {s.get("id") for s in day["slots"]})

    def test_sodium_already_over_still_plans(self):
        day = self.day([None, dict(STAY, sodium=2500), None, None, None])
        self.assertIn("id", day["slots"][2])

    def test_a_full_day_is_left_alone(self):
        packed = dict(BODY["base"], price=0, packed=True)
        self.assertEqual([], self.day([packed, STAY, packed, packed, None])["slots"])


class Score(unittest.TestCase):
    REFS = BODY["refs"]

    def test_all_met(self):
        t = dict(kcal=1800, protein=62, iron=28, vitA=600, vitC=60, sodium=2000)
        self.assertEqual(100, fnri_score(t, self.REFS))
        self.assertEqual(90, fnri_score(dict(t, sodium=2100), self.REFS))
        self.assertEqual(70, fnri_score(dict(t, sodium=9000), self.REFS))
        self.assertEqual(90, fnri_score(dict(t, iron=14), self.REFS))


class Rank(unittest.TestCase):
    @staticmethod
    def row(**v):
        base = dict(kcal=400, protein=15, carbs=60, fat=10, sodium=300, iron=3, vitA=100, vitC=10, price=50)
        return {**base, **v}

    def candidates(self):
        return [self.row(id=1, cups=1, dayScore=3.0, carbShare=0.6), self.row(id=1, cups=2, dayScore=2.9, carbShare=0.65),
                self.row(id=2, cups=1, dayScore=3.0, carbShare=0.6, protein=40, sodium=900, price=90),
                self.row(id=3, cups=1, dayScore=1.0, carbShare=0.6), self.row(id=4, cups=1, dayScore=0.5, carbShare=0.9)]

    def test_each_dish_once_and_the_similar_one_wins_a_tie(self):
        out = rank(parse_rank(dict(current=self.row(), candidates=self.candidates())))
        self.assertEqual([1, 2], [r["id"] for r in out][:2])
        self.assertEqual(4, len(out))
        self.assertEqual(4, out[-1]["id"])

    def test_what_the_student_eats_moves_the_order(self):
        rows = [self.row(id=1, cups=1, dayScore=1, carbShare=0.6, protein=5), self.row(id=2, cups=1, dayScore=1, carbShare=0.6, protein=40)]
        # the replaced meal sits exactly in the middle, so only the taste decides
        for liked, middle, best in ((5, 12, 1), (40, 33, 2)):
            data = parse_rank(dict(current=self.row(protein=middle), candidates=rows, liked=[self.row(protein=liked)] * 3))
            self.assertEqual(best, rank(data)[0]["id"])

    def test_top_and_nothing(self):
        self.assertEqual(2, len(rank(parse_rank(dict(current=self.row(), candidates=self.candidates(), top=2)))))
        self.assertEqual([], rank(parse_rank(dict(current=self.row(), candidates=[]))))


class Service(unittest.TestCase):
    def setUp(self):
        self.client = service.app.test_client()
        service.SECONDS = 0.5

    def tearDown(self):
        service.KEY = ""

    def test_optimize(self):
        r = self.client.post("/optimize", json=body())
        self.assertEqual(200, r.status_code)
        self.assertTrue(r.json["ok"])
        self.assertEqual("scipy.optimize.milp", r.json["solver"])

    def test_bad_requests_say_why(self):
        for bad in (None, [], {}, body(days=[]), body(days=[dict(budget=-1)]), body(days=[dict(budget="x")]),
                    body(dishes=[{}]), body(dishes=BODY["dishes"] * 2), body(maxCups=0), body(rice=5),
                    body(days=[dict(budget=1, stay=[None])])):
            r = self.client.post("/optimize", json=bad)
            self.assertEqual(400, r.status_code, bad if bad is None else str(bad)[:80])
            self.assertTrue(r.json["message"])
        self.assertEqual(400, self.client.post("/optimize", data="not json").status_code)
        self.assertEqual(400, self.client.post("/rank", json={}).status_code)

    def test_nan_is_refused(self):
        with self.assertRaises(InputError):
            parse(body(days=[dict(budget=float("nan"))]))

    def test_key(self):
        service.KEY = "secret"
        self.assertEqual(401, self.client.post("/optimize", json=body()).status_code)
        self.assertEqual(200, self.client.get("/health").status_code)
        self.assertEqual(200, self.client.post("/optimize", json=body(), headers={"X-Optimizer-Key": "secret"}).status_code)


if __name__ == "__main__":
    unittest.main()
