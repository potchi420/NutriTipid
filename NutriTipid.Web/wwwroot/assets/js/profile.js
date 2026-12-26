/* shared profile helpers, one source of truth for the kcal target and
   allergy list so pages cant drift apart
   */
(function () {
  "use strict";

  function readProfile() {
    try {
      var v = JSON.parse(localStorage.getItem("nutritipid-profile") || "null");
      if (v && typeof v === "object") return v;
    } catch (e) {}
    return null;
  }

  /* conditions that need a diet from a professional */
  var THERAPEUTIC = ["Diabetes", "Kidney disease", "Heart disease", "Fatty liver", "Another serious illness"];
  function therapeutic(p) {
    return THERAPEUTIC.filter(function (c) { return hasCondition(p, c.toLowerCase()); })[0] || "";
  }
  /* the health rule (see NutritionService.HealthGoal). therapeutic: no cut and
     no surplus. anemia: no cut, and a surplus only when underweight.
     underweight (BMI under 18.5): always gain
   */
  function hasCondition(p, name) {
    return (Array.isArray(p.conditions) ? p.conditions : []).some(function (c) {
      return String(c).trim().toLowerCase() === name;
    });
  }
  function underweight(p) {
    var w = Number(p.weight);
    var h = Number(p.height);
    return w > 0 && h > 0 && w / Math.pow(h / 100, 2) < 18.5;
  }
  function healthGoal(src, goal) {
    var p = src || readProfile() || {};
    if (therapeutic(p)) return "hold";
    if (underweight(p)) return "gain";
    if (hasCondition(p, "anemia")) return "hold";
    return goal;
  }
  /* the condition that keeps the calories at maintenance, "" for none */
  function healthHold(src) {
    var p = src || readProfile();
    if (!p) return "";
    if (therapeutic(p)) return therapeutic(p);
    return hasCondition(p, "anemia") && !underweight(p) ? "Anemia" : "";
  }

  /* mifflin-st jeor BMR x activity, then a goal step in the locked 300-500
     band (lose -300, hold 0, gain +300), rounded to 50, clamped 1200-2500.
     no profile saved = 1,500, every sample page's math is built on that
     number so dont casually change it. kcalParts() has the breakdown
   */
  function kcalParts(src) {
    var empty = { bmr: 0, tdee: 0, target: 1500, deficit: 0, has: false };
    var p = src || readProfile();
    if (!p) return empty;
    var w = Number(p.weight);
    var h = Number(p.height);
    var a = Number(p.age);
    if (!(w > 0) || !(h > 0) || !(a > 0)) return empty;
    var sex = p.sex;
    /* goal stays authoritative, targetKg only fills in when it is missing */
    var goal = p.goal;
    if (!goal && Number(p.targetKg) > 0) goal = goalFromTarget(w, Number(p.targetKg));
    goal = healthGoal(p, goal);
    var bmr = 10 * w + 6.25 * h - 5 * a + (sex === "M" ? 5 : sex === "F" ? -161 : -78);
    var tdee = bmr * (parseFloat(p.activity) || 1.2);
    var target = goal === "gain" ? tdee + 300 : goal === "hold" ? tdee : tdee - 300;
    target = Math.round(target / 50) * 50;
    if (target < 1200) target = 1200;
    if (target > 2500) target = 2500;
    return {
      bmr: Math.round(bmr),
      tdee: Math.round(tdee),
      target: target,
      deficit: Math.round(tdee) - target,
      has: true
    };
  }

  function kcalTarget(src) {
    return kcalParts(src).target;
  }

  /* BMI 18.5 to 24.9 as kg for a height, rounded to 0.1
   */
  function round1(n) {
    return Math.round(n * 10) / 10;
  }
  function healthyRange(heightCm) {
    var m = Number(heightCm) / 100;
    return { minKg: round1(18.5 * m * m), maxKg: round1(24.9 * m * m) };
  }

  /* nearest healthy weight, rounded toward the healthy side so the
     suggestion always passes the range check
   */
  function suggestTarget(weightKg, heightCm) {
    var w = Number(weightKg);
    var m = Number(heightCm) / 100;
    var r = healthyRange(heightCm);
    if (w > r.maxKg) return Math.floor(24.9 * m * m * 10 + 1e-9) / 10;
    if (w < r.minKg) return Math.ceil(18.5 * m * m * 10 - 1e-9) / 10;
    return round1(w);
  }

  function goalFromTarget(weightKg, targetKg) {
    var w = Number(weightKg);
    var t = Number(targetKg);
    if (t < w - 0.5) return "lose";
    if (t > w + 0.5) return "gain";
    return "hold";
  }

  /* kcal per kg of body weight, a rule-of-thumb approximation */
  var KCAL_PER_KG = 7700;

  /* kg per week the plan implies, negative = losing
   */
  function planRate(src) {
    var k = kcalParts(src);
    return -(k.deficit) * 7 / KCAL_PER_KG;
  }

  /* date the target is reached at that pace, from today unless fromIso is
     given. null = hold, no pace, or the pace moves away from the target
   */
  function planEta(src, fromIso) {
    var p = src || readProfile();
    if (!p) return null;
    var w = Number(p.weight);
    var t = Number(p.targetKg);
    if (!(w > 0) || !(t > 0)) return null;
    if (goalFromTarget(w, t) === "hold") return null;
    var rate = planRate(p);
    if (Math.abs(rate) < 0.02 || (t - w) * rate <= 0) return null;
    var weeks = (t - w) / rate;
    var d = fromIso ? new Date(fromIso + "T00:00:00") : new Date();
    if (isNaN(d.getTime())) return null;
    d.setDate(d.getDate() + Math.ceil(weeks * 7));
    var mm = d.getMonth() + 1;
    var dd = d.getDate();
    var iso = d.getFullYear() + "-" + (mm < 10 ? "0" : "") + mm + "-" + (dd < 10 ? "0" : "") + dd;
    return { date: iso, weeks: Math.round(weeks * 10) / 10, far: weeks > 52 };
  }

  /* the seven general allergen groups, in display order. hints are the
     one-line help text for the pickers
   */
  var ALLERGEN_GROUPS = ["Shellfish", "Fish", "Egg", "Milk", "Peanut", "Wheat", "Soy"];
  var ALLERGEN_HINTS = {
    Shellfish: "shrimp (hipon), crab, squid, mussels (tahong), bagoong alamang, oyster sauce",
    Fish: "fish, patis (fish sauce), bagoong isda, dilis",
    Egg: "chicken egg, quail egg (itlog pugo), salted egg",
    Milk: "milk, cheese, butter, evaporated or condensed milk",
    Peanut: "peanuts, peanut sauce (kare-kare), peanut butter",
    Wheat: "bread, pancit canton/miki, breading, flour, toyo",
    Soy: "toyo (soy sauce), tokwa, taho, tausi"
  };

  /* old saved values map forward ("Shrimp" is now Shellfish). admin added
     lookups from nutritipid-allergens stay valid, anything else is dropped
   */
  function normalizeAllergens(list) {
    var known = ALLERGEN_GROUPS.slice();
    try {
      var store = JSON.parse(localStorage.getItem("nutritipid-allergens") || "null");
      if (store && Array.isArray(store.list)) {
        store.list.forEach(function (a) {
          if (typeof a === "string" && a.trim() && known.indexOf(a.trim()) < 0) known.push(a.trim());
        });
      }
    } catch (e) {}
    var res = [];
    (Array.isArray(list) ? list : []).forEach(function (v) {
      if (typeof v !== "string") return;
      var t = v.trim();
      if (!t || t.toLowerCase() === "none") return;
      if (t.toLowerCase() === "shrimp") t = "Shellfish";
      var hit = null;
      known.forEach(function (k) { if (k.toLowerCase() === t.toLowerCase()) hit = k; });
      if (hit && res.indexOf(hit) < 0) res.push(hit);
    });
    return res;
  }

  /* allergy groups currently in effect, "None" never counts
   */
  function allergies() {
    var p = readProfile();
    if (!p || !Array.isArray(p.allergies)) return [];
    return normalizeAllergens(p.allergies);
  }

  /* the user's groups that a dish carries, empty with no profile or no hit
   */
  function allergenConflicts(dishAllergens) {
    var mine = allergies();
    if (!mine.length) return [];
    var has = normalizeAllergens(dishAllergens);
    return mine.filter(function (a) { return has.indexOf(a) >= 0; });
  }

  /* one line of reason text for a blocked dish, "" when nothing conflicts
   */
  function allergenReason(conflicts) {
    if (!conflicts || !conflicts.length) return "";
    return "Contains " + conflicts.join(", ") + ", on your allergy list.";
  }

  /* daily reference values from FNRI PDRI 2015, revised Sept 2018, summary
     tables. only 16 and over is covered, anyone younger reads the 16-18
     row, a missing age reads as an adult. the energy target stays the
     Mifflin-St Jeor kcalParts target, not the PDRI REI
   */
  function pdri(src) {
    var p = src || readProfile() || {};
    var age = Number(p.age);
    var adult = !(age > 0) || age >= 19;
    var sex = p.sex === "M" || p.sex === "F" ? p.sex : null;
    function pick(m, f) {
      return sex === "M" ? m : sex === "F" ? f : Math.max(m, f);
    }
    var iron;
    if (!adult) iron = pick(14, 28);
    else if (age >= 50) iron = pick(12, 10);
    else iron = pick(12, 28);
    var cons = Array.isArray(p.conditions) ? p.conditions : [];
    var htn = cons.some(function (c) { return String(c).toLowerCase() === "hypertension"; });
    return {
      kcal: kcalParts(p).target,
      protein: adult ? pick(71, 62) : pick(72, 61),
      vitA: adult ? pick(700, 600) : pick(800, 600),
      vitC: pick(70, 60),
      iron: iron,
      amdr: adult
        ? { protein: [10, 15], fat: [15, 30], carb: [55, 75] }
        : { protein: [6, 15], fat: [15, 30], carb: [55, 79] },
      sodiumLimit: htn ? 1500 : 2000,
      hypertension: htn
    };
  }

  /* the solver's FNRI proxy for one day, 0-100. energy scores 100 within
     90-110% of the kcal target, outside it 100 minus 2 points per 1% off
     target (floor 0), then
     protein, iron, vitamin A and vitamin C each score intake over
     reference capped at 100. the five are averaged and sodium above the
     limit takes off 1 point per 10 mg, at most 30. day: kcal, protein,
     iron, vitA, vitC, sodium
   */
  function fnriParts(day, refs) {
    var r = refs || pdri();
    var d = day || {};
    function pct(v, ref) {
      return Math.min(100, 100 * (Number(v) || 0) / ref);
    }
    var ratio = (Number(d.kcal) || 0) / r.kcal;
    var kcalPts = ratio >= 0.9 && ratio <= 1.1 ? 100 : Math.max(0, 100 - Math.abs(ratio - 1) * 200);
    return { energy: kcalPts, protein: pct(d.protein, r.protein), iron: pct(d.iron, r.iron), vitA: pct(d.vitA, r.vitA), vitC: pct(d.vitC, r.vitC) };
  }

  function fnriScore(day, refs) {
    var r = refs || pdri();
    var d = day || {};
    var f = fnriParts(d, r);
    var parts = [f.energy, f.protein, f.iron, f.vitA, f.vitC];
    var score = parts.reduce(function (s, v) { return s + v; }, 0) / parts.length;
    var sod = Number(d.sodium) || 0;
    var lim = r.sodiumLimit;
    if (sod > lim) score = Math.max(0, score - Math.min(30, (sod - lim) / 10));
    return Math.round(score * 10) / 10;
  }

  /* reasons to see a professional before following a plan, empty = none.
     each is a short phrase that reads after "With" or "lists". conditions
     are the saved health conditions ("None" never counts). BMI uses the
     WHO adult BMI classification: under 18.5 underweight, 30 and over
     obese. weight kg and height cm, only when both are plausible
   */
  function referralParts(src) {
    var p = src || readProfile();
    var parts = { conditions: [], bmi: "" };
    if (!p) return parts;
    (Array.isArray(p.conditions) ? p.conditions : []).forEach(function (c) {
      var t = typeof c === "string" ? c.trim().toLowerCase() : "";
      if (t && t !== "none" && parts.conditions.indexOf(t) < 0) parts.conditions.push(t);
    });
    var w = Number(p.weight);
    var h = Number(p.height);
    if (w >= 30 && w <= 200 && h >= 130 && h <= 220) {
      var bmi = w / Math.pow(h / 100, 2);
      if (bmi < 18.5) parts.bmi = "underweight";
      else if (bmi >= 30) parts.bmi = "obese";
    }
    return parts;
  }

  function referral(src) {
    var parts = referralParts(src);
    var out = parts.conditions.slice();
    if (parts.bmi === "underweight") out.push("an underweight BMI");
    else if (parts.bmi === "obese") out.push("a BMI in the obese range");
    return out;
  }

  /* the one shared referral message, "" when there is no reason to refer */
  function referralText(src) {
    var parts = referralParts(src);
    var ask = "Please consult the PCU University Clinic or your doctor before changing your diet.";
    var general = "NutriTipid gives general meal planning only and does not replace medical advice.";
    var con = parts.conditions.length ? joinReasons(parts.conditions) : "";
    if (con && parts.bmi) return "You listed " + con + ", and your BMI is in the " + parts.bmi + " range. " + general + " " + ask;
    if (con) return "You listed " + con + ". " + general + " " + ask;
    if (parts.bmi) return "Your BMI is in the " + parts.bmi + " range. " + ask;
    return "";
  }

  /* "a", "a and b", "a, b and c" */
  function joinReasons(list) {
    if (list.length < 2) return list.join("");
    return list.slice(0, -1).join(", ") + " and " + list[list.length - 1];
  }

  window.NutriTipid = {
    healthGoal: healthGoal,
    healthHold: healthHold,
    referral: referral,
    referralText: referralText,
    joinReasons: joinReasons,
    pdri: pdri,
    fnriScore: fnriScore,
    fnriParts: fnriParts,
    kcalTarget: kcalTarget,
    kcalParts: kcalParts,
    allergies: allergies,
    normalizeAllergens: normalizeAllergens,
    allergenConflicts: allergenConflicts,
    allergenReason: allergenReason,
    allergenGroups: ALLERGEN_GROUPS.slice(),
    allergenHints: ALLERGEN_HINTS,
    healthyRange: healthyRange,
    suggestTarget: suggestTarget,
    goalFromTarget: goalFromTarget,
    planRate: planRate,
    planEta: planEta
  };
})();
