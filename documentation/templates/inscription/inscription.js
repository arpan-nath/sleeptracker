// =========================================================
// SleepTrack – Inscription
// JS de la page seulement : thème et afficher / masquer les mots de passe.
// La validation du formulaire est faite par le serveur (vues Razor).
// =========================================================

// ---------- Affichage du thème (clair / sombre) ----------
// Lit le choix enregistré (« st-theme », comme le header) ou, à défaut, le réglage de l'appareil.
// Peut être retiré si la mise en page commune (header) le fait déjà.
(function () {
  let theme = null;
  try { theme = localStorage.getItem("st-theme"); } catch (e) { /* stockage indisponible */ }
  if (!theme) theme = matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
  document.documentElement.setAttribute("data-bs-theme", theme);
})();

// ---------- Afficher / masquer les mots de passe ----------
// Chaque bouton agit sur le champ situé dans le même bloc .password-wrap.
document.querySelectorAll(".toggle").forEach((btn) => {
  const input = btn.closest(".password-wrap").querySelector("input");
  const icon = btn.querySelector(".material-icons");

  btn.addEventListener("click", () => {
    const show = input.type === "password";
    input.type = show ? "text" : "password";
    icon.textContent = show ? "visibility_off" : "visibility";
    btn.setAttribute("aria-pressed", String(show));
    btn.setAttribute("aria-label", show ? "Masquer le mot de passe" : "Afficher le mot de passe");
  });
});
