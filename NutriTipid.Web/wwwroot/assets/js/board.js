/* the price board, admin is the only writer and everyone else reads it.
   price overrides, soft deletes, price history, deactivated accounts,
   dish detail edits and the allergen shortlist */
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

  function stampTime() {
    var d = new Date();
    var M = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
    var h12 = d.getHours() % 12 || 12;
    return M[d.getMonth()] + " " + d.getDate() + ", " + h12 + ":" + ("0" + d.getMinutes()).slice(-2) + (d.getHours() < 12 ? " AM" : " PM");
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
  /* price history entries carry dish names too, same one-time migration */
  function histStore() {
    var h = readJson("nutritipid-pricehistory", null);
    if (!h || !Array.isArray(h.entries)) return null;
    if (h.v !== 2 && catalogue()) {
      var skip = extraNames();
      h.entries.forEach(function (e) {
        if (e && typeof e.food === "string" && skip.indexOf(e.food) < 0) e.food = canon(e.food);
      });
      h.v = 2;
      try { localStorage.setItem("nutritipid-pricehistory", JSON.stringify(h)); } catch (e) {}
    }
    return h;
  }
  function setPrice(name, newPrice, by, base) {
    name = keyOf(name);
    if (!(newPrice >= 0)) return false;
    if (Math.round(newPrice) !== newPrice || newPrice % 5 !== 0) return false;
    var b = board();
    var old = typeof b.prices[name] === "number" ? b.prices[name] : (typeof base === "number" ? base : null);
    if (newPrice === old) return false;
    b.prices[name] = newPrice;
    saveBoard(b);
    var h = histStore();
    if (!h) {
      h = { v: 2, entries: [
        { food: "Beef kaldereta", old: 50, new: 55, by: "admin@example.com", at: "Sep 22, 10:05 AM" },
        { food: "Chicken tinola", old: 40, new: 45, by: "admin@example.com", at: "Sep 8, 3:40 PM" }
      ] };
    }
    h.entries.push({ food: name, old: typeof old === "number" ? old : null, new: newPrice, by: by, at: stampTime() });
    try { localStorage.setItem("nutritipid-pricehistory", JSON.stringify(h)); } catch (e) {}
    return true;
  }
  function toggleActive(name) {
    name = keyOf(name);
    var b = board();
    var i = b.inactive.indexOf(name);
    if (i >= 0) b.inactive.splice(i, 1); else b.inactive.push(name);
    saveBoard(b);
    return b.inactive.indexOf(name) < 0;
  }
  function history() {
    var h = histStore();
    return h ? h.entries.slice().reverse() : [];
  }
  function deactivated() {
    var d = readJson("nutritipid-deactivated", null);
    return Array.isArray(d) ? d : [];
  }
  function toggleDeactivated(email) {
    var d = deactivated();
    var i = d.indexOf(email);
    if (i >= 0) d.splice(i, 1); else d.push(email);
    try { localStorage.setItem("nutritipid-deactivated", JSON.stringify(d)); } catch (e) {}
    return d.indexOf(email) < 0;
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
  function addExtra(dish) {
    var d = readJson("nutritipid-dishes", null);
    if (!d || typeof d !== "object") d = { extras: [] };
    if (!Array.isArray(d.extras)) d.extras = [];
    d.extras.push(fillExtra(dish));
    try { localStorage.setItem("nutritipid-dishes", JSON.stringify(d)); } catch (e) {}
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
  function setDishMeta(name, patch) {
    name = keyOf(name);
    var edits = dishMetas();
    var cur = edits[name] || {};
    Object.keys(patch).forEach(function (k) {
      if (typeof patch[k] !== "undefined") cur[k] = patch[k];
    });
    edits[name] = cur;
    saveMetas(edits);
    return cur;
  }

/* admin-added dishes own their whole record, so an edit rewrites it and a
     rename carries every name-keyed record along with it
   */
  function updateExtra(name, patch) {
    var d = readJson("nutritipid-dishes", null);
    if (!d || !Array.isArray(d.extras)) return false;
    var hit = null;
    d.extras.forEach(function (x) { if (x.name === name) hit = x; });
    if (!hit) return false;
    var newName = typeof patch.name === "string" && patch.name && patch.name !== name ? patch.name : null;
    if (newName) {
      var b = board();
      if (Object.prototype.hasOwnProperty.call(b.prices, name)) {
        b.prices[newName] = b.prices[name];
        delete b.prices[name];
        saveBoard(b);
      }
      var i = b.inactive.indexOf(name);
      if (i >= 0) {
        b.inactive.splice(i, 1);
        b.inactive.push(newName);
        saveBoard(b);
      }
      var edits = dishMetas();
      if (edits[name]) {
        edits[newName] = edits[name];
        delete edits[name];
        saveMetas(edits);
      }
      hit.name = newName;
    }
    ["cat", "al", "kcal", "protein", "source"].forEach(function (k) {
      if (typeof patch[k] !== "undefined") hit[k] = patch[k];
    });
    try { localStorage.setItem("nutritipid-dishes", JSON.stringify(d)); } catch (e) {}
    return true;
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
  function addAllergen(name) {
    var n = String(name || "").trim();
    if (!n) return false;
    var a = allStore();
    if (a.list.indexOf(n) >= 0) return false;
    a.list.push(n);
    try { localStorage.setItem("nutritipid-allergens", JSON.stringify(a)); } catch (e) {}
    return true;
  }
  function removeAllergen(name) {
    var a = allStore();
    var i = a.list.indexOf(name);
    if (i < 0) return false;
    a.list.splice(i, 1);
    try { localStorage.setItem("nutritipid-allergens", JSON.stringify(a)); } catch (e) {}
    return true;
  }

  window.NutriTipidBoard = {
    priceOf: priceOf,
    isActive: isActive,
    setPrice: setPrice,
    toggleActive: toggleActive,
    history: history,
    deactivated: deactivated,
    toggleDeactivated: toggleDeactivated,
    extraDishes: extraDishes,
    addExtra: addExtra,
    metaOf: metaOf,
    setDishMeta: setDishMeta,
    updateExtra: updateExtra,
    allergens: allergens,
    addAllergen: addAllergen,
    removeAllergen: removeAllergen
  };
})();
