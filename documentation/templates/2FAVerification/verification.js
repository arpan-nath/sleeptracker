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

// ---------- Renvoyer un code ----------
const RESEND_DELAY_SECONDS = 30;
const RESEND_KEY = "st-resend-until";

const resendForm = document.getElementById("resend-form");
const resendBtn = document.getElementById("resend-btn");

function secondsLeft() {
    let until = 0;
    try { until = Number(sessionStorage.getItem(RESEND_KEY)) || 0; } catch (e) {}
    return Math.max(0, Math.ceil((until - Date.now()) / 1000));
}

function updateResendButton() {
    const left = secondsLeft();
    if (left > 0) {
        resendBtn.disabled = true;
        resendBtn.textContent = "Renvoyer un code (" + left + " s)";
        setTimeout(updateResendButton, 1000);
    } else {
        resendBtn.disabled = false;
        resendBtn.textContent = "Renvoyer un code";
    }
}

if (resendForm && resendBtn) {
    resendForm.addEventListener("submit", (event) => {
        if (secondsLeft() > 0) { event.preventDefault(); return; }
        try { sessionStorage.setItem(RESEND_KEY, String(Date.now() + RESEND_DELAY_SECONDS * 1000)); } catch (e) {}
        updateResendButton();
    });
    updateResendButton();
}   
