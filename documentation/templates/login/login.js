// =========================================================
// SleepTrack – Connexion
// JS commun aux pages de connexion : thème et afficher / masquer le mot de passe.
// La validation du formulaire et le « Se souvenir de moi » sont gérés par le serveur (Razor).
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

// ---------- Afficher / masquer le mot de passe ----------
// (absent des pages sans champ mot de passe : mot de passe oublié, vérification en deux étapes)
const passwordInput = document.getElementById("password");
const toggleBtn = document.getElementById("toggle-password");

if (passwordInput && toggleBtn) {
    const icon = toggleBtn.querySelector(".material-icons");

    toggleBtn.addEventListener("click", () => {
        const show = passwordInput.type === "password";

        passwordInput.type = show ? "text" : "password";
        icon.textContent = show ? "visibility_off" : "visibility";
        toggleBtn.setAttribute("aria-pressed", String(show));
        toggleBtn.setAttribute("aria-label", show ? "Masquer le mot de passe" : "Afficher le mot de passe");
    });
}
