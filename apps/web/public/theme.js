// Before the first paint, so a dark page never flashes white. A file and not
// an inline script because the CSP only allows files.
(() => {
  const saved = localStorage.getItem("lintumi.theme");
  const dark =
    saved === "dark" ||
    (saved !== "light" && matchMedia("(prefers-color-scheme: dark)").matches);
  document.documentElement.dataset.theme = dark ? "dark" : "light";
})();
