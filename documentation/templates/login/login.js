const passwordInput = document.getElementById("password");
const toggleBtn = document.getElementById("toggle-password");
const icon = toggleBtn.querySelector(".material-icons");

toggleBtn.addEventListener("click", () => {
    const show = passwordInput.type === "password";

    passwordInput.type = show ? "text" : "password";
    icon.textContent = show ? "visibility_off" : "visibility";
    toggleBtn.setAttribute("aria-pressed", String(show));
    toggleBtn.setAttribute("aria-label", show ? "Masquer le mot de passe" : "Afficher le mot de passe");
});