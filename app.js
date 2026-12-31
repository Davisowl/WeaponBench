
(function () {
  "use strict";
  var filter = document.getElementById("source-filter");
  if (filter) {
    filter.addEventListener("input", function () {
      var q = filter.value.trim().toLowerCase();
      document.querySelectorAll(".file-card[data-name]").forEach(function (card) {
        var hit = !q || card.getAttribute("data-name").indexOf(q) !== -1;
        card.style.display = hit ? "" : "none";
      });
      document.querySelectorAll(".sidebar-file[data-name]").forEach(function (link) {
        var hit = !q || link.getAttribute("data-name").indexOf(q) !== -1;
        link.style.display = hit ? "" : "none";
      });
    });
  }
  document.querySelectorAll(".copy-btn").forEach(function (btn) {
    btn.addEventListener("click", function () {
      var url = btn.getAttribute("data-copy-url");
      if (!url) return;
      fetch(url).then(function (r) {
        if (!r.ok) throw new Error("HTTP " + r.status);
        return r.text();
      }).then(function (text) {
        if (navigator.clipboard && navigator.clipboard.writeText) {
          return navigator.clipboard.writeText(text);
        }
        throw new Error("clipboard unavailable");
      }).then(function () {
        var old = btn.textContent;
        btn.textContent = "已复制";
        setTimeout(function () { btn.textContent = old; }, 1600);
      }).catch(function () {
        btn.textContent = "请用下载原件";
        setTimeout(function () { btn.textContent = "复制源码"; }, 2200);
      });
    });
  });
})();
