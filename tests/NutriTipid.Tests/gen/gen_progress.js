/* Runs the real functions of Views/Progress/Index.cshtml (with profile.js) in a sandbox and writes
   ProgressParityTests.Generated.cs. Usage (from tests/NutriTipid.Tests):  node gen/gen_progress.js
   Re-run it whenever the page script changes, then run the tests: C# must match these numbers and sentences. */
"use strict";
const fs = require("fs");
const path = require("path");
const vm = require("vm");

const WEB = path.join(__dirname, "..", "..", "..", "NutriTipid.Web");
const PROFILE_JS = fs.readFileSync(path.join(WEB, "wwwroot", "assets", "js", "profile.js"), "utf8");
const PAGE = fs.readFileSync(path.join(WEB, "Views", "Progress", "Index.cshtml"), "utf8")
  .replace(/^\uFEFF/, "").replace(/\r\n/g, "\n");
const OUT = path.join(__dirname, "..", "ProgressParityTests.Generated.cs");

/* source of one top level function of the page script (two space indent) */
function fn(name) {
  const start = PAGE.indexOf("\n  function " + name + "(");
  if (start < 0) throw new Error("page function missing: " + name);
  const end = PAGE.indexOf("\n  }\n", start);
  if (end < 0) throw new Error("no end for " + name);
  return PAGE.slice(start, end + 4);
}
const NAMES = ["dayNumber", "isoFromDay", "fmtDate", "goalReached", "weightForecast", "chartEta", "buildPath",
  "readProfile", "planInfo", "signedKg", "planWho", "planText", "plural", "plateauApplies", "pairRate",
  "weightCall", "weightNote", "projectPaths", "jumpFrom"];
const caps = PAGE.match(/var WEEK_CAP = \d+;\n  var WEEK_DEFAULT = \d+;/);
if (!caps) throw new Error("week caps not found");
const SCRIPT = caps[0] + "\n" + NAMES.map(fn).join("\n") +
  "\nthis.api = {" + NAMES.map((n) => n + ": " + n).join(", ") + "};";

function load(profile) {
  const store = {};
  if (profile) store["nutritipid-profile"] = JSON.stringify(profile);
  const sandbox = {
    localStorage: { getItem: (k) => (k in store ? store[k] : null), setItem: () => {} },
    Math, Date, JSON, Number, String, Array, parseFloat, isNaN, isFinite
  };
  sandbox.window = sandbox;
  vm.createContext(sandbox);
  vm.runInContext(PROFILE_JS, sandbox);
  vm.runInContext(SCRIPT, sandbox);
  return sandbox.api;
}

const TODAY = "2026-12-22";
const DAY = 86400000;
const iso = (offset) => new Date(Date.parse(TODAY + "T00:00:00Z") + offset * DAY).toISOString().slice(0, 10);
/* rows from [day offset, kg] pairs */
const rows = (...pairs) => pairs.map((p) => [iso(p[0]), p[1]]);

const F = { age: 21, sex: "F", weight: 70, height: 164, activity: "1.375", goal: "lose", targetKg: 57 };
const M = { age: 24, sex: "M", weight: 60, height: 176, activity: "1.55", goal: "gain", targetKg: 68 };
const P = (base, o) => Object.assign({}, base, o || {});

const CASES = [
  ["OneEntry", F, "lose", 57, rows([-3, 70])],
  ["NoTrendNoProfile", null, "lose", 57, rows([-3, 70])],
  ["TwoEntries", F, "lose", 57, rows([-10, 70.6], [-3, 70])],
  ["ShortSpan", F, "lose", 57, rows([-6, 70.6], [-4, 70.4], [-1, 70.2])],
  ["SampleWeeks", F, "lose", 57, rows([-56, 72.5], [-38, 71.8], [-31, 71.1], [-24, 71], [-17, 70.4], [-10, 70.4], [-3, 69.9])],
  ["OnTrackNear", F, "lose", 66, rows([-21, 70], [-14, 69.3], [-7, 68.5], [0, 67.9])],
  ["OnTrackNoProfile", null, "lose", 57, rows([-21, 70], [-14, 69.5], [-7, 69], [0, 68.5])],
  ["OnTrackPastChart", F, "lose", 57, rows([-21, 70], [-14, 69.8], [-7, 69.6], [0, 69.4])],
  ["FarAway", F, "lose", 40, rows([-42, 70], [-21, 69.6], [0, 69.3])],
  ["OffTrack", F, "lose", 57, rows([-21, 68], [-14, 68.5], [-7, 69.1], [0, 69.5])],
  ["OffTrackNoProfile", null, "gain", 68, rows([-21, 61], [-14, 60.5], [-7, 60.1], [0, 59.6])],
  ["Stalled", F, "lose", 57, rows([-35, 70], [-28, 70.3], [-21, 69.8], [0, 69.9])],
  ["Plateau", F, "lose", 57, rows([-21, 71], [-12, 70], [-5, 70.1], [0, 70])],
  ["PlateauNoProfile", null, "lose", 57, rows([-9, 70], [0, 70])],
  ["Holding", P(F, { goal: "hold", targetKg: 57 }), "hold", 57, rows([-21, 57.2], [-14, 57], [-7, 57.3], [0, 57.1])],
  ["Drifting", P(F, { goal: "hold" }), "hold", 57, rows([-21, 57], [-14, 57.6], [-7, 58.1], [0, 58.8])],
  ["DriftingDown", null, "hold", 57, rows([-21, 59], [-14, 58.4], [-7, 57.9], [0, 57.2])],
  ["Reached", F, "lose", 57, rows([-21, 59], [-14, 58], [-7, 57.4], [0, 56.9])],
  ["ReachedGain", M, "gain", 68, rows([-14, 66.9], [-7, 67.5], [0, 68.2])],
  ["FastTrend", F, "lose", 57, rows([-21, 75], [-14, 73.6], [-7, 72.1], [0, 70.4])],
  ["FastPair", F, "lose", 57, rows([-30, 70], [-4, 70.1], [0, 68.9])],
  ["Stale", F, "lose", 57, rows([-40, 72], [-30, 71.4], [-18, 70.6])],
  ["PlanOnly", F, "lose", 57, rows([-2, 70])],
  ["PlanOnlyNear", F, "lose", 68, rows([-2, 70])],
  ["PlanOnlyHold", P(F, { goal: "hold" }), "hold", 57, rows([-2, 58])],
  ["PlanOnlyGain", M, "gain", 68, rows([-20, 60], [-2, 60.4])],
  ["GainOnTrack", M, "gain", 68, rows([-21, 60], [-14, 60.6], [-7, 61.1], [0, 61.8])],
  ["WrongWayPlan", M, "gain", 50, rows([-2, 60])],
  ["SteepClamp", null, "gain", 200, rows([-14, 195], [-7, 198], [0, 199.5])],
  ["OldOutsideWindow", F, "lose", 57, rows([-100, 90], [-80, 85], [-9, 70.2], [-5, 70], [0, 69.6])],
  ["TieRounding", F, "lose", 57.25, rows([-28, 70.25], [-21, 70], [-14, 69.75], [-7, 69.5], [0, 69.25])]
];

const num = (v) => {
  if (!isFinite(v)) throw new Error("non finite " + v);
  const s = String(v);
  return s.indexOf(".") < 0 && s.indexOf("e") < 0 ? s + ".0" : s;
};
const str = (s) => (s === null || s === undefined ? "null" : JSON.stringify(s));
const date = (d) => 'D("' + d + '")';

function profileInput(p) {
  if (!p) return "null";
  return "new ProfileInput(Age: " + num(p.age) + ", Sex: " + str(p.sex) + ", Weight: " + num(p.weight) + ", Height: " +
    num(p.height) + ", Activity: " + str(p.activity) + ", Goal: " + str(p.goal) + ", TargetKg: " + num(p.targetKg) + ")";
}

function pathChecks(lines, name, js) {
  if (!js) { lines.push("Assert.Null(" + name + ");"); return; }
  lines.push("Assert.NotNull(" + name + ");");
  lines.push("Assert.Equal(" + js.days + ", " + name + "!.Days);");
  lines.push("Assert.Equal(" + str(js.pts.map((q) => [q.days, q.week, q.kg.toFixed(1), q.date, q.cross ? 1 : 0].join(",")).join(";")) +
    ", Points(" + name + "));");
}

const facts = CASES.map(([name, profile, goal, target, list]) => {
  const api = load(profile);
  const js = list.map((r) => ({ date: r[0], kg: r[1], label: api.fmtDate(r[0]) }));
  const fc = api.weightForecast(js, goal, target);
  const plan = api.planInfo(js, goal, target);
  const proj = api.projectPaths(js, fc, goal, target, plan);
  const call = api.weightCall(js, fc, goal, target, plan);
  const note = api.weightNote(js, fc, goal, target, TODAY);
  const L = [];
  L.push("var rows = Rows(" + list.map((r) => "(" + str(r[0]) + ", " + num(r[1]) + ")").join(", ") + ");");
  L.push("var fc = _p.Forecast(rows, " + str(goal) + ", " + num(target) + ");");
  L.push("Assert." + (fc.ok ? "True" : "False") + "(fc.Ok);");
  if (fc.ok) {
    L.push("Assert.Equal(" + str(fc.status) + ", fc.Status);");
    L.push("Assert.Equal(" + num(fc.weekly) + ", fc.Weekly, 9);");
    L.push("Assert.Equal(" + fc.span + ", fc.Span);");
    L.push("Assert." + (fc.reached ? "True" : "False") + "(fc.Reached);");
    L.push("Assert." + (fc.far ? "True" : "False") + "(fc.Far);");
    L.push(fc.etaDays === null ? "Assert.Null(fc.EtaDays);" : "Assert.Equal(" + fc.etaDays + ", fc.EtaDays!.Value);");
    if (fc.etaIso) L.push("Assert.Equal(" + date(fc.etaIso) + ", fc.Eta!.Value);");
  }
  L.push("var plan = _p.PlanInfo(" + profileInput(profile) + ", rows, " + str(goal) + ", " + num(target) + ");");
  if (!plan) L.push("Assert.Null(plan);");
  else {
    L.push("Assert.NotNull(plan);");
    L.push("Assert.Equal(" + num(plan.rate) + ", plan!.Rate, 9);");
    L.push(plan.etaDays === null ? "Assert.Null(plan.EtaDays);" : "Assert.Equal(" + plan.etaDays + ", plan.EtaDays!.Value);");
  }
  L.push("var proj = _p.Project(rows, fc, " + str(goal) + ", " + num(target) + ", plan);");
  pathChecks(L, "proj.Path", proj.path);
  pathChecks(L, "proj.Ghost", proj.ghost);
  L.push("var call = _p.Call(rows, fc, " + str(goal) + ", " + num(target) + ", plan)!;");
  L.push(call.tag === null ? "Assert.Null(call.Tag);" : "Assert.Equal(" + str(call.tag) + ", call.Tag);");
  L.push("Assert.Equal(" + str(call.text) + ", call.Text);");
  L.push("var note = _p.Note(rows, fc, " + str(goal) + ", " + num(target) + ", " + date(TODAY) + ");");
  if (!note) L.push("Assert.Null(note);");
  else {
    L.push("Assert.Equal(" + str(note.kind) + ", note!.Kind);");
    L.push("Assert.Equal(" + str(note.text) + ", note.Text);");
  }
  return "    [Fact]\n    public void " + name + "()\n    {\n" + L.map((l) => "        " + l).join("\n") + "\n    }\n";
});

/* the weigh-in rules: replace within 6 days, jump from the entry before the one written */
const api = load(null);
const JUMPS = [
  ["NoHistory", [], 70],
  ["NewAfterAWeek", rows([-14, 72], [-7, 70]), 73.1],
  ["ReplaceWithinSixDays", rows([-14, 72], [-6, 70]), 69.5],
  ["ReplaceOnlyEntry", rows([-2, 70]), 90],
  ["ExactlyTwo", rows([-20, 70]), 72]
];
JUMPS.forEach(([name, list, kg]) => {
  const js = list.map((r) => ({ date: r[0], kg: r[1] }));
  const last = js[js.length - 1];
  const updating = !!last && api.dayNumber(TODAY) - api.dayNumber(last.date) <= 6;
  const jump = api.jumpFrom({ rows: js, last: last, today: TODAY, updating: updating }, kg);
  const L = [
    "var rows = Rows(" + list.map((r) => "(" + str(r[0]) + ", " + num(r[1]) + ")").join(", ") + ");",
    "Assert." + (updating ? "True" : "False") + "(ProgressService.IsUpdate(rows, " + date(TODAY) + "));",
    "Assert.Equal(" + num(jump) + ", ProgressService.Jump(rows, " + date(TODAY) + ", " + num(kg) + "), 9);"
  ];
  facts.push("    [Fact]\n    public void " + name + "()\n    {\n" + L.map((l) => "        " + l).join("\n") + "\n    }\n");
});

/* toFixed(1), ties included */
const FIXED = [0, 0.05, 0.15, 0.25, 0.35, 0.45, 0.75, 1.25, 2.45, 57.25, 69.95, 70.05, -0.25, -1.35, 199.95, 0.9999];
facts.push("    [Fact]\n    public void ToFixedMatches()\n    {\n" +
  FIXED.map((v) => "        Assert.Equal(" + str(v.toFixed(1)) + ", ProgressService.Fixed1(" + num(v) + "));").join("\n") + "\n    }\n");

const out = `// <auto-generated>
// Written by gen/gen_progress.js from Views/Progress/Index.cshtml and wwwroot/assets/js/profile.js. Do not edit.
// </auto-generated>
#nullable enable
using System.Globalization;
using NutriTipid.Web.Services;
using Xunit;

namespace NutriTipid.Tests;

public class ProgressParityTests
{
    private readonly ProgressService _p = new(new NutritionService());

    private static DateOnly D(string iso) => DateOnly.ParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static List<WeighIn> Rows(params (string Date, double Kg)[] rows) =>
        rows.Select(r => new WeighIn(D(r.Date), r.Kg)).ToList();

    private static string Points(WeightPath? path) => string.Join(";", path!.Points.Select(q => string.Join(",",
        q.Days.ToString(CultureInfo.InvariantCulture), q.Week.ToString(CultureInfo.InvariantCulture), ProgressService.Fixed1(q.Kg),
        q.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), q.Cross ? "1" : "0")));

${facts.join("\n")}}
`;
fs.writeFileSync(OUT, "\uFEFF" + out.replace(/\n/g, "\r\n"));
console.log("wrote " + facts.length + " facts to " + path.basename(OUT));
