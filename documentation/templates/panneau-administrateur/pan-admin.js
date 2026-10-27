// =========================================================
// SleepTrack – Panneau d'administration
// Interface seulement, il n'y a aucune logique ou action possibles avec les données côté serveur.
// =========================================================

// ---------- Onglets ----------
const tabs = document.querySelectorAll(".tab");
const panels = document.querySelectorAll(".tab-panel");

function showTab(name) {
  tabs.forEach((tab) => {
    const active = tab.dataset.tab === name;
    tab.classList.toggle("active", active);
    tab.setAttribute("aria-selected", String(active));
  });
  panels.forEach((panel) => {
    panel.hidden = panel.id !== "panel-" + name;
  });
}

tabs.forEach((tab) => {
  tab.addEventListener("click", () => {
    showTab(tab.dataset.tab);
    // Garde l'onglet actif si la page est rechargée (#users, #products, ...)
    history.replaceState(null, "", "#" + tab.dataset.tab);
  });
});

const hashTab = location.hash.slice(1);
const knownTab = Array.from(tabs).some((tab) => tab.dataset.tab === hashTab);
showTab(knownTab ? hashTab : "overview");

// ---------- Affichage du thème (clair / sombre) ----------
// Même logique que le script du header : lit le choix enregistré (« st-theme »)
// ou, à défaut, le réglage de l'appareil.
// Peut être retiré si la mise en page commune (header) le fait déjà.
(function () {
  let theme = null;
  try { theme = localStorage.getItem("st-theme"); } catch (e) { /* stockage indisponible */ }
  if (!theme) theme = matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
  document.documentElement.setAttribute("data-bs-theme", theme);
})();

// ---------- Confirmation avant suppression ----------
// Chaque <form data-confirm="..."> demande une confirmation avant l'envoi au serveur.
document.querySelectorAll("form[data-confirm]").forEach((form) => {
  form.addEventListener("submit", (event) => {
    if (!window.confirm(form.dataset.confirm)) event.preventDefault();
  });
});