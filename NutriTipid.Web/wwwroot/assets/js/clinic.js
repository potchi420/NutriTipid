/* clinic viewer data: the read-only API (/api/clinic/...). Only students who
   switched sharing on are ever sent, and the server writes the access log
   whenever a report is opened */
(function () {
  "use strict";

  var MONTHS = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

  /* resolves to the data, or rejects with the server's message */
  function get(url) {
    return fetch(url, { credentials: "same-origin", headers: { "Accept": "application/json" } }).then(function (res) {
      return res.json().then(function (data) {
        if (!res.ok) throw new Error(data && data.message ? data.message : "Something went wrong. Try again.");
        return data;
      }, function () {
        throw new Error("Something went wrong. Try again.");
      });
    });
  }

  /* "Sep 29, 2:35 PM" in this browser's time */
  function stamp(iso) {
    var d = new Date(iso);
    if (isNaN(d.getTime())) return "";
    var h12 = d.getHours() % 12 || 12;
    return MONTHS[d.getMonth()] + " " + d.getDate() + ", " + h12 + ":" + ("0" + d.getMinutes()).slice(-2) +
      (d.getHours() < 12 ? " AM" : " PM");
  }

  window.NutriTipidClinic = {
    patients: function (q) { return get("/api/clinic/patients" + (q ? "?q=" + encodeURIComponent(q) : "")); },
    report: function (id) { return get("/api/clinic/patients/" + encodeURIComponent(id)); },
    recentLog: function () { return get("/api/clinic/log"); },
    stamp: stamp
  };
})();
