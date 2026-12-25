/* Runs the original planner script in a sandbox with a minimal fake page and writes PlannerParityTests.Generated.cs.
   Usage (from tests/NutriTipid.Tests):  node gen/gen_planner.js
   Planner code: the inline script of pages/planner.html, the static original. Views/Planner/Index.cshtml now only draws
   what the server sends. Data and helpers: the app's wwwroot profile.js, board.js and foods.js.
   The page is driven like a user would: day tabs, breakfast button, Swap, Use, the extra rice box. */
"use strict";
const fs = require("fs");
const path = require("path");
const vm = require("vm");

const ROOT = path.join(__dirname, "..", "..", "..");
const JS = path.join(ROOT, "NutriTipid.Web", "wwwroot", "assets", "js");
const OUT = path.join(__dirname, "..", "PlannerParityTests.Generated.cs");
const html = fs.readFileSync(path.join(ROOT, "pages", "planner.html"), "utf8");
const scripts = [...html.matchAll(/<script>([\s\S]*?)<\/script>/g)].map((m) => m[1]);
const planner = scripts.reduce((a, b) => (b.length > a.length ? b : a)).split("../assets/img/").join("/assets/img/");
const libs = ["profile.js", "board.js", "foods.js"].map((f) => fs.readFileSync(path.join(JS, f), "utf8"));

/* ---------- fake page ---------- */
function element(tag) {
  const classes = new Set();
  const el = {
    tagName: tag, children: [], style: {}, attrs: {}, listeners: {}, textContent: "", checked: false,
    classList: {
      add: (c) => classes.add(c), remove: (c) => classes.delete(c), contains: (c) => classes.has(c),
      toggle: (c, on) => { const want = on === undefined ? !classes.has(c) : !!on; if (want) classes.add(c); else classes.delete(c); return want; }
    },
    set className(v) { classes.clear(); String(v).split(/\s+/).filter(Boolean).forEach((c) => classes.add(c)); },
    get className() { return [...classes].join(" "); },
    set innerHTML(v) { this.children = []; },
    get innerHTML() { return ""; },
    get firstChild() { return this.children[0] || null; },
    appendChild(c) { this.children.push(c); return c; },
    removeChild(c) { this.children.splice(this.children.indexOf(c), 1); return c; },
    setAttribute(k, v) { this.attrs[k] = String(v); },
    getAttribute(k) { return k in this.attrs ? this.attrs[k] : null; },
    addEventListener(t, f) { (this.listeners[t] = this.listeners[t] || []).push(f); },
    fire(t) { (this.listeners[t] || []).forEach((f) => f({})); },
    focus() {}, scrollIntoView() {}, remove() {}, querySelector() { return null; }
  };
  return el;
}

function open(sc) {
  const store = {};
  const b = sc.board || {};
  if (sc.profile) store["nutritipid-profile"] = JSON.stringify(sc.profile);
  if (sc.extraRice) store["nutritipid-planner-prefs"] = JSON.stringify({ extraRice: true });
  store["nutritipid-priceboard"] = JSON.stringify({ v: 2, prices: b.prices || {}, inactive: b.inactive || [] });
  store["nutritipid-dishmeta"] = JSON.stringify({ v: 2, edits: b.edits || {} });
  store["nutritipid-dishes"] = JSON.stringify({ extras: b.extras || [] });
  const byId = {};
  const storage = {
    getItem: (k) => (k in store ? store[k] : null),
    setItem: (k, v) => { store[k] = String(v); },
    removeItem: (k) => { delete store[k]; }
  };
  const sandbox = {
    localStorage: storage,
    sessionStorage: { getItem: () => null, setItem: () => {}, removeItem: () => {} },
    document: {
      getElementById: (id) => byId[id] || (byId[id] = element("div")),
      createElement: element,
      addEventListener: () => {}
    },
    matchMedia: () => ({ matches: true }),
    setTimeout: () => 0
  };
  sandbox.window = sandbox;
  vm.createContext(sandbox);
  libs.forEach((src) => vm.runInContext(src, sandbox));
  vm.runInContext(planner, sandbox);
  return { win: sandbox, id: (x) => sandbox.document.getElementById(x) };
}

/* ---------- reading the page ---------- */
const num = (v) => String(v);
function shown(node) { return node.classList.contains("is-hidden") ? "" : node.textContent.trim(); }

function snapshot(page, out) {
  const N = page.win.NutriTipid;
  const ref = N.pdri();
  const week = page.win.NutriTipidPlan();
  const spend = page.id("daySpend").children.map((li) => li.children[1].textContent);
  week.forEach((rows, d) => {
    const t = { price: 0, kcal: 0, protein: 0, carbs: 0, fat: 0, sodium: 0, iron: 0, vitA: 0, vitC: 0 };
    rows.forEach((r) => {
      Object.keys(t).forEach((k) => { t[k] += r[k]; });
      out.push(["M", d, r.slot, r.meal, num(r.price), num(r.kcal), num(r.protein), num(r.carbs), num(r.fat), num(r.sodium),
        num(r.iron), num(r.vitA), num(r.vitC), r.cups, r.packed ? 1 : 0, r.al.join(",")].join("|"));
    });
    out.push(["T", d, spend[d], num(t.kcal), num(t.protein), num(t.sodium), num(N.fnriScore(t, ref))].join("|"));
  });
  out.push("FNRI|" + page.id("fnriScore").textContent);
  out.push("WEAK|" + page.id("fnriWeak").textContent);
  out.push("PACKED|" + shown(page.id("packedNote")));
  out.push("COVER|" + shown(page.id("coverNote")));
  if (page.id("boostPanel").classList.contains("is-hidden")) out.push("BOOST|none");
  else {
    out.push("BOOST|" + page.id("boostTitle").textContent + "|" + page.id("boostSub").textContent);
    page.id("boostList").children.forEach((row) => {
      const btn = row.children && row.children[0];
      if (btn) out.push("B|" + btn.children[0].textContent + "|" + btn.children[2].textContent);
    });
  }
}

function showDay(page, d) { page.id("dayTabs").children[d].fire("click"); }
function findButton(node, pred) { return node.children.find((c) => c.tagName === "button" && pred(c)); }

function run(sc) {
  const page = open(sc);
  const out = [];
  snapshot(page, out);
  (sc.ops || []).forEach(([op, d, s, k]) => {
    if (op === "extra") {
      const box = page.id("extraRice");
      box.checked = true;
      box.fire("change");
      snapshot(page, out);
      return;
    }
    showDay(page, d);
    const meals = page.id("planMeals").children;
    if (op === "breakfast") {
      findButton(meals[0], (c) => c.className === "sheet-btn").fire("click");
      snapshot(page, out);
      return;
    }
    const swapBtn = meals[s] && findButton(meals[s], (c) => c.textContent === "Swap");
    if (!swapBtn) { out.push("NOSWAP"); return; }
    swapBtn.fire("click");
    const cands = page.id("swapList").children;
    if (op === "options") {
      cands.forEach((div) => {
        const who = div.children[0];
        const use = div.children[2];
        out.push(["C", who.children[0].children[0].textContent, div.children[1].children[0].textContent,
          use.getAttribute("aria-disabled") === "true" ? 1 : 0, who.children[1].textContent].join("|"));
      });
      out.push("NOTE|" + page.id("swapNote").textContent);
    } else if (op === "swap") {
      if (cands[k]) cands[k].children[2].fire("click");
      snapshot(page, out);
    }
  });
  return out;
}

/* ---------- scenarios ---------- */
const P = (o) => Object.assign({ activity: "1.375", conditions: ["None"], allergies: ["None"] }, o);
const F21 = { age: 21, sex: "F", weight: 55, height: 164, goal: "hold", targetKg: 55 };
const M21 = { age: 21, sex: "M", weight: 70, height: 178, activity: "1.725", goal: "gain", targetKg: 75 };
const swaps = [["options", 3, 1], ["swap", 3, 1, 0], ["options", 3, 1], ["swap", 0, 2, 2], ["options", 5, 3], ["swap", 5, 3, 1], ["options", 0, 2]];
const scenarios = [
  { name: "NoProfile", profile: null, ops: [["options", 3, 1]] },
  { name: "F21_P75", profile: P(Object.assign({ budget: 75 }, F21)), ops: swaps },
  { name: "F21_P100_Breakfast", profile: P(Object.assign({ budget: 100 }, F21)), ops: [["breakfast", 2], ["breakfast", 4], ["options", 2, 1], ["breakfast", 2]] },
  { name: "M55_Hyper_P120", profile: P({ age: 55, sex: "M", weight: 82, height: 170, activity: "1.55", goal: "lose", targetKg: 70, budget: 120, conditions: ["Hypertension"] }), ops: swaps },
  { name: "TooLow_P50", profile: P(Object.assign({ budget: 50 }, M21)), ops: [["breakfast", 1], ["options", 1, 1]] },
  { name: "Allergies_P100", profile: P(Object.assign({ budget: 100, allergies: ["Shellfish", "Fish", "Egg"] }, F21)), ops: swaps },
  { name: "ExtraRicePref_P150", profile: P(Object.assign({ budget: 150 }, M21)), extraRice: true, ops: [["options", 1, 2], ["swap", 1, 2, 1]] },
  { name: "ToggleExtraRice_P75", profile: P(Object.assign({ budget: 75 }, M21)), ops: [["breakfast", 6], ["extra"], ["options", 0, 1]] },
  { name: "BoardEdits_P100", profile: P(Object.assign({ budget: 100 }, F21)), ops: swaps,
    board: {
      prices: { "Plain rice": 15, "Ginisang monggo": 40, "Pork igado": 30 },
      inactive: ["Turon", "Adobong kangkong", "Champorado"],
      edits: { "Chicken tinola": { name: "Tinolang manok", cat: "ulam", al: ["Fish"], kcal: 260, protein: 21 }, "Puto": { cat: "snack", al: ["Milk"], kcal: 140, protein: 2 } },
      extras: [
        { name: "Tokwa at baboy", price: 25, kcal: 320, protein: 18, cat: "ulam", al: ["Soy"] },
        { name: "Camote cue", price: 10, kcal: 210, protein: 2, cat: "snack", al: [] }
      ]
    } },
  { name: "Obese_Diabetes_P120", profile: P({ age: 35, sex: "F", weight: 98, height: 160, activity: "1.2", goal: "lose", targetKg: 63.4, budget: 120, conditions: ["Diabetes"], allergies: ["Milk", "Wheat", "Soy"] }), ops: swaps }
];

/* ---------- C# ---------- */
const cs = (s) => JSON.stringify(s);
const d = (v) => (String(v).indexOf(".") < 0 ? v + ".0" : String(v));
const arr = (a) => (a.length ? "new[] { " + a.map(cs).join(", ") + " }" : "Array.Empty<string>()");
function input(p) {
  if (!p) return "null";
  const parts = ["Age: " + d(p.age), "Sex: " + cs(p.sex), "Weight: " + d(p.weight), "Height: " + d(p.height), "Activity: " + cs(p.activity),
    "Goal: " + cs(p.goal), "TargetKg: " + d(p.targetKg), "Conditions: " + arr(p.conditions), "Allergies: " + arr(p.allergies)];
  return "new ProfileInput(" + parts.join(", ") + ")";
}
function boardCs(b) {
  const lines = ["new Board()"];
  if (!b) return lines[0];
  const init = [];
  if (b.prices) init.push("Prices = { " + Object.keys(b.prices).map((k) => "[" + cs(k) + "] = " + d(b.prices[k])).join(", ") + " }");
  if (b.inactive) init.push("Inactive = { " + b.inactive.map(cs).join(", ") + " }");
  if (b.edits) init.push("Edits = { " + Object.keys(b.edits).map((k) => {
    const e = b.edits[k];
    return "[" + cs(k) + "] = new Edit(" + (e.name ? cs(e.name) : "null") + ", " + cs(e.cat) + ", " + arr(e.al) + ", " + d(e.kcal) + ", " + d(e.protein) + ")";
  }).join(", ") + " }");
  if (b.extras) init.push("Extras = { " + b.extras.map((x) => "new Extra(" + cs(x.name) + ", " + d(x.price) + ", " + d(x.kcal) + ", " + d(x.protein) + ", " + cs(x.cat) + ", " + arr(x.al) + ")").join(", ") + " }");
  return "new Board { " + init.join(", ") + " }";
}
const opCs = (o) => "new Op(" + cs(o[0]) + ", " + (o[1] || 0) + ", " + (o[2] || 0) + ", " + (o[3] || 0) + ")";

const harness = fs.readFileSync(path.join(__dirname, "planner_harness.cs.txt"), "utf8").replace(/^\uFEFF/, "").replace(/\r\n/g, "\n").trimEnd();
const L = [harness, ""];
scenarios.forEach((sc) => {
  const lines = run(sc);
  L.push("    [Fact]");
  L.push("    public void " + sc.name + "()");
  L.push("    {");
  L.push("        var expected = new[]");
  L.push("        {");
  lines.forEach((l) => L.push("            " + cs(l) + ","));
  L.push("        };");
  L.push("        var actual = Run(" + input(sc.profile) + ", " + (sc.profile ? d(sc.profile.budget) : "null") + ", " + !!sc.extraRice + ", " + boardCs(sc.board) + ",");
  L.push("            new Op[] { " + (sc.ops || []).map(opCs).join(", ") + " });");
  L.push("        Assert.Equal(expected, actual.ToArray());");
  L.push("    }");
  L.push("");
  console.log(sc.name, lines.length, "lines;", lines.filter((l) => /^(COVER|PACKED)\|./.test(l)).length, "messages;", lines.filter((l) => l === "NOSWAP").length, "noswap");
});
L.pop();
L.push("}");
fs.writeFileSync(OUT, "\uFEFF" + L.join("\n").replace(/\n/g, "\r\n") + "\r\n");
console.log("wrote " + OUT);
