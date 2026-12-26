"""Ranks the dishes that can replace a meal.

Content-based filtering: every dish is a vector of its nutrients and price, and
cosine similarity compares it with the meal being replaced and with what the
student usually eats. The day score from the planner counts most, and a rice
rule keeps carbohydrates inside the PDRI share of the day's energy.
"""
import numpy as np
from sklearn.metrics.pairwise import cosine_similarity
from sklearn.preprocessing import StandardScaler

from optimizer import InputError, _id, _number, _object

FEATURES = ("kcal", "protein", "carbs", "fat", "sodium", "iron", "vitA", "vitC", "price")
W_DAY, W_MEAL, W_TASTE = 0.6, 0.25, 0.15
CARB_LOW, CARB_HIGH = 0.55, 0.75   # share of the day's energy, PDRI


def parse_rank(body):
    body = _object(body, "body")

    def vector(source, where):
        source = _object(source, where)
        return [_number(source, f, where) for f in FEATURES]

    rows = body.get("candidates")
    liked = body.get("liked") or []
    if not isinstance(rows, list) or len(rows) > 2000 or not isinstance(liked, list) or len(liked) > 2000:
        raise InputError("candidates and liked must be lists of at most 2000")
    top = _id(body.get("top", 5), "top")
    if not 1 <= top <= 50:
        raise InputError("top must be from 1 to 50")
    return {
        "current": vector(body.get("current"), "current"),
        "liked": [vector(x, f"liked[{i}]") for i, x in enumerate(liked)],
        "candidates": [{
            "id": _id(_object(c, f"candidates[{i}]").get("id"), f"candidates[{i}].id"),
            "cups": _id(c.get("cups", 0), f"candidates[{i}].cups"),
            "vector": vector(c, f"candidates[{i}]"),
            "day": _number(c, "dayScore", f"candidates[{i}]", -1e6, 1e6),
            "carbs": _number(c, "carbShare", f"candidates[{i}]", 0, 1.5),
        } for i, c in enumerate(rows)],
        "top": top,
    }


def rank(data):
    """The best dishes in order, each once with its best number of rice cups."""
    rows = data["candidates"]
    if not rows:
        return []
    vectors = np.array([r["vector"] for r in rows] + [data["current"]] + data["liked"], dtype=float)
    scaled = StandardScaler().fit_transform(vectors)
    mine, current, liked = scaled[:len(rows)], scaled[len(rows)], scaled[len(rows) + 1:]

    day = np.array([r["day"] for r in rows])
    # the few worst days would squeeze everything else together, so the scale starts at the median
    low, high = np.median(day), day.max()
    day = np.clip((day - low) / (high - low), 0, 1) if high > low else np.ones(len(rows))
    meal = (cosine_similarity(mine, current.reshape(1, -1))[:, 0] + 1) / 2
    score = W_MEAL * meal
    if len(liked):
        taste = (cosine_similarity(mine, liked.mean(axis=0).reshape(1, -1))[:, 0] + 1) / 2
        score = score + W_DAY * day + W_TASTE * taste
    else:
        score = score + (W_DAY + W_TASTE) * day
    carbs = np.array([r["carbs"] for r in rows])
    score = score - np.maximum(0, carbs - CARB_HIGH) - np.maximum(0, CARB_LOW - carbs)

    out, seen = [], set()
    for i in sorted(range(len(rows)), key=lambda i: (-round(score[i], 9), rows[i]["id"], rows[i]["cups"])):
        if rows[i]["id"] in seen:
            continue
        seen.add(rows[i]["id"])
        out.append({"id": rows[i]["id"], "cups": rows[i]["cups"], "score": round(float(score[i]), 4),
                    "similarity": round(float(meal[i]), 4)})
        if len(out) == data["top"]:
            break
    return out
