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

// ---------- Thème clair / sombre ----------
const root = document.documentElement;
const themeBtn = document.getElementById("theme-toggle");
const themeIcon = document.getElementById("theme-icon");

function applyTheme(theme) {
  if (theme === "dark") {
    root.setAttribute("data-theme", "dark");
  } else {
    root.removeAttribute("data-theme");
  }
  themeIcon.textContent = theme === "dark" ? "☀" : "☾";
  themeBtn.setAttribute(
    "aria-label",
    theme === "dark" ? "Activer le thème clair" : "Activer le thème sombre"
  );
}

let savedTheme = null;
try { savedTheme = localStorage.getItem("sleeptrack-theme"); } catch (e) { /* stockage indisponible */ }
applyTheme(savedTheme === "dark" ? "dark" : "light");

themeBtn.addEventListener("click", () => {
  const next = root.getAttribute("data-theme") === "dark" ? "light" : "dark";
  applyTheme(next);
  try { localStorage.setItem("sleeptrack-theme", next); } catch (e) { /* ignoré */ }
});

// ---------- Menu mobile ----------
const menuBtn = document.getElementById("menu-btn");
const mainNav = document.getElementById("main-nav");

menuBtn.addEventListener("click", () => {
  const open = mainNav.classList.toggle("open");
  menuBtn.setAttribute("aria-expanded", String(open));
  menuBtn.setAttribute("aria-label", open ? "Fermer le menu" : "Ouvrir le menu");
});

// ---------- Menu utilisateur ----------
const userBtn = document.getElementById("user-btn");
const userDropdown = document.getElementById("user-dropdown");

function setUserMenu(open) {
  userDropdown.hidden = !open;
  userBtn.setAttribute("aria-expanded", String(open));
}

userBtn.addEventListener("click", (event) => {
  event.stopPropagation();
  setUserMenu(userDropdown.hidden);
});

// Ferme le menu en cliquant ailleurs ou avec la touche Échap
document.addEventListener("click", (event) => {
  if (!userDropdown.hidden && !userDropdown.contains(event.target)) setUserMenu(false);
});
document.addEventListener("keydown", (event) => {
  if (event.key === "Escape") setUserMenu(false);
});

// ---------- Confirmation avant suppression ----------
// Chaque <form data-confirm="..."> demande une confirmation avant l'envoi au serveur.
document.querySelectorAll("form[data-confirm]").forEach((form) => {
  form.addEventListener("submit", (event) => {
    if (!window.confirm(form.dataset.confirm)) event.preventDefault();
  });
});
