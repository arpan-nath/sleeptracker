// =========================================================
// SleepTrack – Modification du profil
// JS de la page seulement : thème automatique et affichage du thème.
// =========================================================

// ---------- Thème automatique ----------
// Quand « Thème automatique » est coché, le choix Crépuscule / Nuit est désactivé.
// (Un champ désactivé n'est pas envoyé au serveur : le serveur garde alors le thème précédent.)
const automaticThemeInput = document.getElementById("automaticTheme");
const themeGroup = document.getElementById("theme-group");
const themeRadios = document.querySelectorAll('input[name="theme"]');

function syncThemeChoice() {
  const automatic = automaticThemeInput.checked;
  themeRadios.forEach((radio) => { radio.disabled = automatic; });
  themeGroup.classList.toggle("is-disabled", automatic);
}

automaticThemeInput.addEventListener("change", syncThemeChoice);
syncThemeChoice();

// ---------- Affichage du thème sombre ----------
// Même logique que le script du header : lit le choix enregistré (« st-theme »)
// ou, à défaut, le réglage de l'appareil.
// Peut être retiré si la mise en page commune (header) le fait déjà.
(function () {
  let theme = null;
  try { theme = localStorage.getItem("st-theme"); } catch (e) { /* stockage indisponible */ }
  if (!theme) theme = matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
  document.documentElement.setAttribute("data-bs-theme", theme);
})();