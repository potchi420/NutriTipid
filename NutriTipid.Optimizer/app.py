"""NutriTipid optimization service: POST /optimize, POST /rank, GET /health.

Run it with run.bat (Windows) or `python app.py`. The web app calls it on port
5001 and plans with its own C# planner when it is not running.
"""
import hmac
import os

from flask import Flask, jsonify, request

from optimizer import InputError, WeekOptimizer, parse
from ranker import parse_rank, rank

app = Flask(__name__)
app.config["MAX_CONTENT_LENGTH"] = 2 * 1024 * 1024

# Seconds for one plan. The paper's limit is 5 for the whole request.
SECONDS = float(os.environ.get("OPTIMIZER_SECONDS", "2.5"))
# Shared secret with the web app. Empty = no check, fine on your own computer only.
KEY = os.environ.get("OPTIMIZER_KEY", "")


@app.before_request
def check_key():
    if KEY and request.path != "/health" and not hmac.compare_digest(
            request.headers.get("X-Optimizer-Key", "").encode(), KEY.encode()):
        return jsonify(ok=False, message="Wrong or missing key."), 401


@app.errorhandler(InputError)
def bad_input(error):
    return jsonify(ok=False, message=str(error)), 400


@app.get("/health")
def health():
    return jsonify(ok=True, solver="scipy.optimize.milp")


@app.post("/optimize")
def optimize():
    result = WeekOptimizer(parse(request.get_json(silent=True))).run(SECONDS)
    return jsonify(ok=True, **result)


@app.post("/rank")
def rank_swaps():
    return jsonify(ok=True, items=rank(parse_rank(request.get_json(silent=True))))


if __name__ == "__main__":
    port = int(os.environ.get("PORT", "5001"))
    print(f"NutriTipid optimizer on http://127.0.0.1:{port}  (Ctrl+C to stop)", flush=True)
    from waitress import serve
    serve(app, host=os.environ.get("HOST", "127.0.0.1"), port=port, threads=4)
