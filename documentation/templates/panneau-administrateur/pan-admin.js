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

// ---------- Thème sombre ----------
// Applique le thème sombre si l'utilisateur l'a choisi ailleurs sur le site
try {
  if (localStorage.getItem("sleeptrack-theme") === "dark") {
    document.documentElement.setAttribute("data-theme", "dark");
  }
} catch (e) { /* stockage indisponible */ }

// ---------- Confirmation avant suppression ----------
// Chaque <form data-confirm="..."> demande une confirmation avant l'envoi au serveur.
document.querySelectorAll("form[data-confirm]").forEach((form) => {
  form.addEventListener("submit", (event) => {
    if (!window.confirm(form.dataset.confirm)) event.preventDefault();
  });
});
