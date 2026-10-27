// =========================================================
// SleepTrack – Modification du profil
// JS de la page seulement : affichage du thème, aperçu de la photo et afficher / masquer les mots de passe.
// La validation des formulaires est faite par le serveur (vues Razor).
// =========================================================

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

// ---------- Aperçu de la photo de profil ----------
// Affiche l'image choisie dans l'avatar avant l'envoi. Le fichier est envoyé par le formulaire (champ « photo »).
const photoInput = document.getElementById("photo");
const avatarPreview = document.getElementById("avatar-preview");

if (photoInput && avatarPreview) {
  photoInput.addEventListener("change", () => {
    const file = photoInput.files[0];
    if (!file || !file.type.startsWith("image/")) return;

    let img = avatarPreview.querySelector("img");
    if (!img) {
      avatarPreview.textContent = "";
      img = document.createElement("img");
      img.alt = "";
      avatarPreview.appendChild(img);
    }
    if (img.dataset.url) URL.revokeObjectURL(img.dataset.url);
    img.dataset.url = URL.createObjectURL(file);
    img.src = img.dataset.url;
  });
}
