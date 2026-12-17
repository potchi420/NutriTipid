/* the price board, read side. the admin board writes to the database and the
   session bridge (Views/Shared/_SessionBridge.cshtml) mirrors it into the keys
   read here: nutritipid-priceboard, nutritipid-dishes, nutritipid-dishmeta and
   nutritipid-allergens. price overrides, soft deletes, dish detail edits, the
   admin-added dishes and the allergen shortlist */
(function () {
  "use strict";

  function readJson(key, fallback) {
    try {
      var v = JSON.parse(localStorage.getItem(key) || "null");
      if (v && typeof v !== "undefined") return v;
    } catch (e) {}
    return fallback;
  }

  /* the catalogue moved to the solver data, so older records keyed by the
     13 prototype names migrate once on read (v2). foods.js may load after
     this file, so the lookup is lazy and the migration waits for it */
  function catalogue() {
    var F = window.NutriTipidFoods;
    return F && typeof F.canon === "function" ? F : null;
  }
  function canon(name) {
    var F = catalogue();
    return F ? F.canon(name) : name;
  }
  function extraNames() {
    var d = readJson("nutritipid-dishes", null);
    var res = [];
    if (d && Array.isArray(d.extras)) d.extras.forEach(function (x) { if (x && x.name) res.push(x.name); });
    return res;
  }
  function renameKeys(obj, skip) {
    var res = {};
    Object.keys(obj).forEach(function (k) {
      var nk = skip.indexOf(k) >= 0 ? k : canon(k);
      if (nk !== k && Object.prototype.hasOwnProperty.call(obj, nk)) nk = k;
      if (!Object.prototype.hasOwnProperty.call(res, nk)) res[nk] = obj[k];
    });
    return res;
  }

  function board() {
    var b = readJson("nutritipid-priceboard", null);
    if (!b || typeof b !== "object" || !b.prices) b = { prices: {}, inactive: [] };
    if (!Array.isArray(b.inactive)) b.inactive = [];
    if (b.v !== 2 && catalogue()) {
      var skip = extraNames();
      b.prices = renameKeys(b.prices, skip);
      var seen = [];
      b.inactive = b.inactive.map(function (n) { return skip.indexOf(n) >= 0 ? n : canon(n); })
        .filter(function (n) { if (seen.indexOf(n) >= 0) return false; seen.push(n); return true; });
      b.v = 2;
      saveBoard(b);
    }
    return b;
  }
  function saveBoard(b) {
    try { localStorage.setItem("nutritipid-priceboard", JSON.stringify(b)); } catch (e) {}
  }

  /* a key is the catalogue name, an old name or an admin-added name */
  function keyOf(name) {
    return extraNames().indexOf(name) >= 0 ? name : canon(name);
  }
  function priceOf(name, basePrice) {
    var b = board();
    var v = b.prices[keyOf(name)];
    return typeof v === "number" ? v : basePrice;
  }
  function isActive(name) {
    return board().inactive.indexOf(keyOf(name)) < 0;
  }
  /* saved dish allergens migrate on read (Shrimp is now Shellfish) */
  function normAl(list) {
    var N = window.NutriTipid;
    if (N && N.normalizeAllergens) return N.normalizeAllergens(list);
    return Array.isArray(list) ? list.map(function (a) { return a === "Shrimp" ? "Shellfish" : a; }) : [];
  }
  function extraDishes() {
    var d = readJson("nutritipid-dishes", null);
    var list = d && Array.isArray(d.extras) ? d.extras : [];
    list.forEach(function (x) {
      if (!x) return;
      if (Array.isArray(x.al)) x.al = normAl(x.al);
      fillExtra(x);
    });
    return list;
  }
  /* admin-added dishes only know price, kcal and protein, the rest of the
     catalogue fields stay null until someone has values for them */
  function fillExtra(x) {
    ["serving", "carbs", "fat", "sodium", "iron", "vitA", "vitC"].forEach(function (k) {
      if (typeof x[k] === "undefined") x[k] = null;
    });
    if (typeof x.source === "undefined") x.source = null;
    return x;
  }
  /* dish detail edits (name, category, allergens, nutrition), keyed by the
     ORIGINAL dish name so price overrides and activation flags never
     detach. a rename only changes what's displayed, the keys stay put
   */
  function dishMetas() {
    var m = readJson("nutritipid-dishmeta", null);
    var edits = m && typeof m === "object" && m.edits ? m.edits : {};
    if (m && m.edits && m.v !== 2 && catalogue()) {
      edits = renameKeys(edits, extraNames());
      saveMetas(edits);
    }
    return edits;
  }
  function saveMetas(edits) {
    try { localStorage.setItem("nutritipid-dishmeta", JSON.stringify({ v: catalogue() ? 2 : 1, edits: edits })); } catch (e) {}
  }
  function metaOf(name) {
    var e = dishMetas()[keyOf(name)];
    if (!e || typeof e !== "object") return null;
    if (Array.isArray(e.al)) e.al = normAl(e.al);
    return e;
  }
  /* allergen lookup, ships with the seven general groups, admin owns it
     after that. an older saved list is migrated once: Shrimp becomes
     Shellfish, custom entries stay, the base groups are ensured
   */
  var BASE_ALLERGENS = ["Shellfish", "Fish", "Egg", "Milk", "Peanut", "Wheat", "Soy"];
  function allStore() {
    var a = readJson("nutritipid-allergens", null);
    if (!a || !Array.isArray(a.list)) return { v: 2, list: BASE_ALLERGENS.slice() };
    if (a.v !== 2) {
      var list = BASE_ALLERGENS.slice();
      a.list.forEach(function (n) {
        if (typeof n !== "string") return;
        var t = n.trim() === "Shrimp" ? "Shellfish" : n.trim();
        if (t && list.indexOf(t) < 0) list.push(t);
      });
      a = { v: 2, list: list };
      try { localStorage.setItem("nutritipid-allergens", JSON.stringify(a)); } catch (e) {}
    }
    return a;
  }
  function allergens() {
    return allStore().list.slice();
  }
  window.NutriTipidBoard = {
    priceOf: priceOf,
    isActive: isActive,
    extraDishes: extraDishes,
    metaOf: metaOf,
    allergens: allergens
  };
})();
