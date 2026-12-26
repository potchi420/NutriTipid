/* Runs the real wwwroot/assets/js/profile.js in a sandbox and writes ParityTests.Generated.cs.
   Usage (from tests/NutriTipid.Tests):  node gen/gen_parity.js
   Re-run it whenever profile.js changes, then run the tests: C# must match these numbers. */
"use strict";
const fs = require("fs");
const path = require("path");
const vm = require("vm");

const JS = path.join(__dirname, "..", "..", "..", "NutriTipid.Web", "wwwroot", "assets", "js", "profile.js");
const OUT = path.join(__dirname, "..", "ParityTests.Generated.cs");
const src = fs.readFileSync(JS, "utf8");

function load(profile) {
  const store = {};
  if (profile) store["nutritipid-profile"] = JSON.stringify(profile);
  const sandbox = {
    localStorage: { getItem: (k) => (k in store ? store[k] : null), setItem: () => {} },
    Math, Date, JSON, Number, String, Array, parseFloat, isNaN
  };
  sandbox.window = sandbox;
  vm.createContext(sandbox);
  vm.runInContext(src, sandbox);
  return sandbox.NutriTipid;
}

const R = (activity, label) => String(activity);
const P = (o) => Object.assign({ activity: "1.375" }, o);
const profiles = [
  ["F21Normal",      P({ age: 21, sex: "F", weight: 55, height: 164, goal: "hold", targetKg: 55, conditions: ["None"], allergies: ["None"] })],
  ["M18Under",       P({ age: 18, sex: "M", weight: 48, height: 175, activity: "1.2", goal: "gain", targetKg: 56.7, conditions: ["None"], allergies: ["Fish"] })],
  ["F35Obese",       P({ age: 35, sex: "F", weight: 98, height: 160, activity: "1.2", goal: "lose", targetKg: 63.4, conditions: ["Diabetes"], allergies: ["Shellfish", "Egg"] })],
  ["M55Hyper",       P({ age: 55, sex: "M", weight: 82, height: 170, activity: "1.55", goal: "lose", targetKg: 70, conditions: ["Hypertension"], allergies: ["Milk", "Peanut"] })],
  ["F70Anemia",      P({ age: 70, sex: "F", weight: 60, height: 155, activity: "1.2", goal: "hold", targetKg: 60, conditions: ["Anemia"], allergies: ["None"] })],
  ["M21Heavy",       P({ age: 21, sex: "M", weight: 70, height: 178, activity: "1.725", goal: "gain", targetKg: 75, conditions: ["None"], allergies: ["Wheat", "Soy"] })],
  ["F35Athlete",     P({ age: 35, sex: "F", weight: 62, height: 168, activity: "1.9", goal: "lose", targetKg: 58, conditions: ["None"], allergies: ["None"] })],
  ["Other30",        P({ age: 30, sex: "Other", weight: 75, height: 172, activity: "1.55", goal: "lose", targetKg: 68, conditions: ["Hypertension", "Anemia"], allergies: ["Fish", "Soy"] })],
  ["M70Obese",       P({ age: 70, sex: "M", weight: 105, height: 168, activity: "1.2", goal: "lose", targetKg: 70, conditions: ["Diabetes", "Hypertension"], allergies: ["None"] })],
  ["F20KidneyLose", P({ age: 20, sex: "F", weight: 66, height: 158, activity: "1.375", goal: "lose", targetKg: 55, conditions: ["Kidney disease", "Anemia"], allergies: [] })],
  ["M19HeartUnder", P({ age: 19, sex: "M", weight: 50, height: 172, activity: "1.55", goal: "gain", targetKg: 58, conditions: ["Heart disease"], allergies: [] })],
  ["ClampLow",       P({ age: 70, sex: "F", weight: 40, height: 140, activity: "1.2", goal: "lose", targetKg: 36.3, conditions: ["None"], allergies: ["None"] })],
  ["ClampHigh",      P({ age: 18, sex: "M", weight: 120, height: 200, activity: "1.9", goal: "gain", targetKg: 99.6, conditions: ["None"], allergies: ["None"] })],
  ["GoalFromTarget", { age: 40, sex: "F", weight: 70, height: 165, activity: "1.375", targetKg: 62, conditions: [], allergies: [] }],
  ["GoalHoldEdge",   P({ age: 26, sex: "M", weight: 72, height: 176, goal: "hold", targetKg: 72.4 })],
  ["TargetBoundary", P({ age: 29, sex: "F", weight: 51.3, height: 160, goal: "lose", targetKg: 47.4, conditions: ["none", " Anemia "], allergies: ["shrimp", "FISH", "x"] })],
  ["NoSex",          { age: 33, weight: 66, height: 169, activity: "1.55", goal: "lose", targetKg: 62 }],
  ["BadActivity",    { age: 33, sex: "M", weight: 66, height: 169, activity: "abc", goal: "gain", targetKg: 70 }],
  ["Under16",        P({ age: 17, sex: "F", weight: 50, height: 160, goal: "gain", targetKg: 52 })],
  ["Empty",          {}],
  ["ZeroAge",        { age: 0, sex: "M", weight: 70, height: 170 }]
];

const days = [
  { kcal: 1500, protein: 62, iron: 12, vitA: 600, vitC: 60, sodium: 1800 },
  { kcal: 1000, protein: 30, iron: 5, vitA: 200, vitC: 20, sodium: 2600 },
  { kcal: 2400, protein: 100, iron: 30, vitA: 900, vitC: 90, sodium: 4000 },
  { kcal: 1650, protein: 71, iron: 18, vitA: 700, vitC: 70, sodium: 1500 },
  {}
];

const f = (v) => {
  if (typeof v === "number") {
    if (!isFinite(v)) throw new Error("non finite " + v);
    const s = String(v);
    return (s.indexOf(".") < 0 && s.indexOf("e") < 0 ? s + ".0" : s).replace(/^-0\.0$/, "0.0");
  }
  throw new Error("bad number " + v);
};
const cs = (s) => JSON.stringify(s);
const arr = (a) => (a.length ? "new[] { " + a.map(cs).join(", ") + " }" : "new string[0]");

function input(p) {
  const parts = [];
  if (p.age !== undefined) parts.push("Age: " + f(p.age));
  if (p.sex !== undefined) parts.push("Sex: " + cs(p.sex));
  if (p.weight !== undefined) parts.push("Weight: " + f(p.weight));
  if (p.height !== undefined) parts.push("Height: " + f(p.height));
  if (p.activity !== undefined) parts.push("Activity: " + cs(p.activity));
  if (p.goal !== undefined) parts.push("Goal: " + cs(p.goal));
  if (p.targetKg !== undefined) parts.push("TargetKg: " + f(p.targetKg));
  if (p.conditions !== undefined) parts.push("Conditions: " + arr(p.conditions));
  if (p.allergies !== undefined) parts.push("Allergies: " + arr(p.allergies));
  return "new ProfileInput(" + parts.join(", ") + ")";
}
function dayIn(d) {
  const parts = [];
  ["kcal", "protein", "iron", "vitA", "vitC", "sodium"].forEach((k) => {
    if (d[k] !== undefined) parts.push(k[0].toUpperCase() + k.slice(1) + ": " + f(d[k]));
  });
  return "new DayIntake(" + parts.join(", ") + ")";
}

const L = [];
const w = (s) => L.push(s);
w("// <auto-generated>");
w("// Written by gen/gen_parity.js from the real wwwroot/assets/js/profile.js. Do not edit by hand; re-run the script.");
w("// </auto-generated>");
w("using NutriTipid.Web.Services;");
w("using Xunit;");
w("");
w("namespace NutriTipid.Tests;");
w("");
w("public class ParityTests");
w("{");
w("    private readonly NutritionService _n = new();");
w("");
w("    private static void Same(double expected, double actual) => Assert.Equal(expected, actual, 9);");
w("");

profiles.forEach(([name, p]) => {
  const N = load(p);
  const k = N.kcalParts(p);
  const hr = N.healthyRange(p.height);
  const eta = N.planEta(p, "2026-01-15");
  const pd = N.pdri(p);
  w("    [Fact]");
  w("    public void Profile_" + name + "()");
  w("    {");
  w("        var p = " + input(p) + ";");
  w("        var k = _n.KcalParts(p);");
  w("        Assert.Equal(" + k.bmr + ", k.Bmr);");
  w("        Assert.Equal(" + k.tdee + ", k.Tdee);");
  w("        Assert.Equal(" + k.target + ", k.Target);");
  w("        Assert.Equal(" + k.deficit + ", k.Deficit);");
  w("        Assert.Equal(" + k.has + ", k.Has);".replace("true", "true"));
  w("        Assert.Equal(" + k.target + ", _n.KcalTarget(p));");
  w("        Same(" + f(N.planRate(p)) + ", _n.PlanRate(p));");
  if (eta) {
    w("        var eta = _n.PlanEta(p, \"2026-01-15\");");
    w("        Assert.NotNull(eta);");
    w("        Assert.Equal(" + cs(eta.date) + ", eta!.Date);");
    w("        Same(" + f(eta.weeks) + ", eta.Weeks);");
    w("        Assert.Equal(" + eta.far + ", eta.Far);");
  } else {
    w("        Assert.Null(_n.PlanEta(p, \"2026-01-15\"));");
  }
  if (p.height !== undefined) {
    w("        var r = _n.HealthyRange(" + f(p.height) + ");");
    w("        Same(" + f(hr.minKg) + ", r.MinKg);");
    w("        Same(" + f(hr.maxKg) + ", r.MaxKg);");
    if (p.weight !== undefined) w("        Same(" + f(N.suggestTarget(p.weight, p.height)) + ", _n.SuggestTarget(" + f(p.weight) + ", " + f(p.height) + "));");
  }
  if (p.weight !== undefined && p.targetKg !== undefined) {
    w("        Assert.Equal(" + cs(N.goalFromTarget(p.weight, p.targetKg)) + ", _n.GoalFromTarget(" + f(p.weight) + ", " + f(p.targetKg) + "));");
  }
  w("        var d = _n.Pdri(p);");
  w("        Assert.Equal(" + pd.kcal + ", d.Kcal);");
  w("        Same(" + f(pd.protein) + ", d.Protein);");
  w("        Same(" + f(pd.vitA) + ", d.VitA);");
  w("        Same(" + f(pd.vitC) + ", d.VitC);");
  w("        Same(" + f(pd.iron) + ", d.Iron);");
  w("        Same(" + f(pd.sodiumLimit) + ", d.SodiumLimit);");
  w("        Assert.Equal(" + pd.hypertension + ", d.Hypertension);");
  w("        Same(" + pd.amdr.protein[0] + ", d.Amdr.Protein.Min); Same(" + pd.amdr.protein[1] + ", d.Amdr.Protein.Max);");
  w("        Same(" + pd.amdr.fat[0] + ", d.Amdr.Fat.Min); Same(" + pd.amdr.fat[1] + ", d.Amdr.Fat.Max);");
  w("        Same(" + pd.amdr.carb[0] + ", d.Amdr.Carb.Min); Same(" + pd.amdr.carb[1] + ", d.Amdr.Carb.Max);");
  const refs = N.pdri(p);
  days.forEach((day, i) => {
    const fp = N.fnriParts(day, refs);
    w("        var f" + i + " = _n.FnriParts(" + dayIn(day) + ", d);");
    w("        Same(" + f(fp.energy) + ", f" + i + ".Energy); Same(" + f(fp.protein) + ", f" + i + ".Protein); Same(" + f(fp.iron) + ", f" + i + ".Iron);");
    w("        Same(" + f(fp.vitA) + ", f" + i + ".VitA); Same(" + f(fp.vitC) + ", f" + i + ".VitC);");
    w("        Same(" + f(N.fnriScore(day, refs)) + ", _n.FnriScore(" + dayIn(day) + ", d));");
  });
  w("        Assert.Equal(" + arr(N.referral(p)) + ", _n.Referral(p).ToArray());");
  w("        Assert.Equal(" + cs(N.referralText(p)) + ", _n.ReferralText(p));");
  w("        Assert.Equal(" + (N.healthGoal(p, p.goal) === undefined ? "null" : cs(N.healthGoal(p, p.goal))) + ", _n.HealthGoal(p, p.Goal));");
  w("        Assert.Equal(" + cs(N.healthHold(p)) + ", _n.HealthHold(p));");
  if (p.allergies) {
    w("        Assert.Equal(" + arr(N.normalizeAllergens(p.allergies)) + ", _n.NormalizeAllergens(p.Allergies).ToArray());");
  }
  w("    }");
  w("");
});

/* no-profile defaults: pdri() and fnri with an empty store */
{
  const N = load(null);
  const pd = N.pdri();
  w("    [Fact]");
  w("    public void NoProfile_Defaults()");
  w("    {");
  w("        Assert.Equal(" + N.kcalParts().target + ", _n.KcalParts(null).Target);");
  w("        Assert.False(_n.KcalParts(null).Has);");
  w("        Assert.Null(_n.PlanEta(null));");
  w("        var d = _n.Pdri(null);");
  w("        Assert.Equal(" + pd.kcal + ", d.Kcal);");
  w("        Same(" + f(pd.protein) + ", d.Protein); Same(" + f(pd.iron) + ", d.Iron); Same(" + f(pd.vitA) + ", d.VitA);");
  const day = days[0];
  w("        Same(" + f(N.fnriScore(day)) + ", _n.FnriScore(" + dayIn(day) + "));");
  w("        Assert.Equal(\"\", _n.ReferralText(null));");
  w("    }");
  w("");
}

/* planEta without hold / moving the wrong way, range-bound edge cases */
[
  ["Eta_FarAway", { age: 30, sex: "F", weight: 90, height: 160, activity: "1.2", goal: "lose", targetKg: 63 }],
  ["Eta_Wrong_Way", { age: 30, sex: "F", weight: 60, height: 160, activity: "1.2", goal: "gain", targetKg: 55 }],
  ["Eta_Hold", { age: 30, sex: "F", weight: 60, height: 160, activity: "1.2", goal: "hold", targetKg: 60.3 }]
].forEach(([name, p]) => {
  const N = load(p);
  const eta = N.planEta(p, "2026-12-31");
  w("    [Fact]");
  w("    public void " + name + "()");
  w("    {");
  w("        var p = " + input(p) + ";");
  if (eta) {
    w("        var eta = _n.PlanEta(p, \"2026-12-31\");");
    w("        Assert.NotNull(eta);");
    w("        Assert.Equal(" + cs(eta.date) + ", eta!.Date);");
    w("        Same(" + f(eta.weeks) + ", eta.Weeks);");
    w("        Assert.Equal(" + eta.far + ", eta.Far);");
  } else {
    w("        Assert.Null(_n.PlanEta(p, \"2026-12-31\"));");
  }
  w("    }");
  w("");
});

/* healthy range and target suggestion across heights and weights */
{
  const N = load(null);
  const cases = [];
  [130, 145, 150.5, 160, 164, 170, 183, 195, 220].forEach((h) => [30, 42, 55, 64.9, 80, 130, 200].forEach((wt) => cases.push([wt, h])));
  w("    [Fact]");
  w("    public void HealthyRange_And_SuggestTarget_Grid()");
  w("    {");
  cases.forEach(([wt, h]) => {
    const r = N.healthyRange(h);
    w("        Same(" + f(r.minKg) + ", _n.HealthyRange(" + f(h) + ").MinKg); Same(" + f(r.maxKg) + ", _n.HealthyRange(" + f(h) + ").MaxKg); Same(" + f(N.suggestTarget(wt, h)) + ", _n.SuggestTarget(" + f(wt) + ", " + f(h) + "));");
  });
  w("    }");
  w("");
  const gs = [[70, 69.5], [70, 69.4], [70, 70.5], [70, 70.6], [70, 62], [70, 80], [55, 55]];
  w("    [Fact]");
  w("    public void GoalFromTarget_Bands()");
  w("    {");
  gs.forEach(([a, b]) => w("        Assert.Equal(" + cs(N.goalFromTarget(a, b)) + ", _n.GoalFromTarget(" + f(a) + ", " + f(b) + "));"));
  w("    }");
  w("");

  const norm = [
    ["Shrimp", " fish ", "EGG", "None", "", "milk", "Milk", "Banana", "peanut", "Wheat", "SOY", "shellfish"],
    [], ["none"], ["Shellfish", "Shrimp"]
  ];
  w("    [Fact]");
  w("    public void Allergens_Normalize_Conflicts_Reason()");
  w("    {");
  norm.forEach((l) => w("        Assert.Equal(" + arr(N.normalizeAllergens(l)) + ", _n.NormalizeAllergens(" + arr(l) + ").ToArray());"));
  norm.forEach((l) => { const A = load({ allergies: l }); w("        Assert.Equal(" + arr(A.allergies()) + ", _n.Allergies(" + arr(l) + ").ToArray());"); });
  const mixes = [
    [["Fish", "Soy"], ["Soy", "Wheat", "Egg"]],
    [["Fish"], ["Milk"]],
    [[], ["Milk"]],
    [["Shellfish", "Egg", "Milk"], ["shrimp", "MILK", "Egg"]]
  ];
  mixes.forEach(([mine, dish]) => {
    const M = load({ allergies: mine });
    const c = M.allergenConflicts(dish);
    w("        Assert.Equal(" + arr(c) + ", _n.AllergenConflicts(" + arr(mine) + ", " + arr(dish) + ").ToArray());");
    w("        Assert.Equal(" + cs(M.allergenReason(c)) + ", _n.AllergenReason(" + arr(c) + "));");
  });
  w("        Assert.Equal(" + cs(N.allergenReason([])) + ", _n.AllergenReason(new string[0]));");
  w("        Assert.Equal(" + arr(N.allergenGroups) + ", _n.AllergenGroups.ToArray());");
  Object.keys(N.allergenHints).forEach((k) => w("        Assert.Equal(" + cs(N.allergenHints[k]) + ", _n.AllergenHints[" + cs(k) + "]);"));
  w("    }");
  w("");

  w("    [Fact]");
  w("    public void JoinReasons_Forms()");
  w("    {");
  [[], ["a"], ["a", "b"], ["a", "b", "c"], ["a", "b", "c", "d"]].forEach((l) => w("        Assert.Equal(" + cs(N.joinReasons(l)) + ", _n.JoinReasons(" + arr(l) + "));"));
  w("    }");
  w("");

  /* referral: BMI bands away from the exact thresholds, text variants */
  const refs = [
    { weight: 45, height: 170, conditions: [] },
    { weight: 95, height: 165, conditions: [] },
    { weight: 60, height: 165, conditions: ["Diabetes"] },
    { weight: 45, height: 170, conditions: ["Diabetes", "Hypertension", "None", "diabetes"] },
    { weight: 95, height: 165, conditions: ["Anemia"] },
    { weight: 29, height: 165, conditions: [] },
    { weight: 201, height: 165, conditions: [] },
    { weight: 60, height: 129, conditions: ["None"] },
    { conditions: ["Hypertension", "Diabetes", "Anemia"] },
    { weight: 70, height: 165, conditions: ["Kidney disease"] },
    { weight: 45, height: 170, conditions: ["Fatty liver", "Anemia"] },
    { conditions: ["Another serious illness", "Heart disease"] },
    { weight: 60, height: 165 }
  ];
  w("    [Fact]");
  w("    public void Referral_Variants()");
  w("    {");
  refs.forEach((p) => {
    w("        { var p = " + input(p) + ";");
    w("          Assert.Equal(" + arr(N.referral(p)) + ", _n.Referral(p).ToArray());");
    w("          Assert.Equal(" + cs(N.referralText(p)) + ", _n.ReferralText(p)); }");
  });
  w("    }");
}
w("}");
fs.writeFileSync(OUT, "\uFEFF" + L.join("\r\n") + "\r\n");
console.log("wrote " + OUT + " (" + L.length + " lines)");
