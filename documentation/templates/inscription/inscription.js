// Identifiants des éléments du formulaire.
// Si les id changent un jour dans le HTML, il suffit de les modifier ici.
const IDS = {
  form: "signup-form",
  name: "name",
  email: "email",
  password: "password",
  confirm: "confirm"
};

const form = document.getElementById(IDS.form);
const nameInput = document.getElementById(IDS.name);
const emailInput = document.getElementById(IDS.email);
const passwordInput = document.getElementById(IDS.password);
const confirmInput = document.getElementById(IDS.confirm);

const inputs = [nameInput, emailInput, passwordInput, confirmInput];

// ---------- Messages d'erreur ----------
// Le message s'affiche dans le <p class="error"> du même bloc .field
function setFieldError(input, message) {
  const errorEl = input.closest(".field").querySelector(".error");
  errorEl.textContent = message;
  input.classList.toggle("invalid", Boolean(message));
}

// L'erreur disparaît dès que la personne modifie le champ
inputs.forEach((input) => {
  input.addEventListener("input", () => setFieldError(input, ""));
});

// ---------- Validation ----------
function validate() {
  let valid = true;

  const name = nameInput.value.trim();
  const email = emailInput.value.trim();
  const password = passwordInput.value;
  const confirm = confirmInput.value;

  if (name.length < 2) {
    setFieldError(nameInput, "Veuillez entrer votre prénom et votre nom.");
    valid = false;
  } else {
    setFieldError(nameInput, "");
  }

  if (!email) {
    setFieldError(emailInput, "Veuillez entrer votre adresse courriel.");
    valid = false;
  } else if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
    setFieldError(emailInput, "Cette adresse courriel n’est pas valide.");
    valid = false;
  } else {
    setFieldError(emailInput, "");
  }

  if (password.length < 6) {
    setFieldError(passwordInput, "Le mot de passe doit contenir au moins 6 caractères.");
    valid = false;
  } else {
    setFieldError(passwordInput, "");
  }

  if (!confirm) {
    setFieldError(confirmInput, "Veuillez confirmer votre mot de passe.");
    valid = false;
  } else if (confirm !== password) {
    setFieldError(confirmInput, "Les mots de passe ne correspondent pas.");
    valid = false;
  } else {
    setFieldError(confirmInput, "");
  }

  return valid;
}



// ---------- Afficher / masquer les mots de passe ----------
document.querySelectorAll(".toggle").forEach((btn) => {
  const input = document.getElementById(btn.dataset.target);
  const icon = btn.querySelector(".material-icons");

  btn.addEventListener("click", () => {
    const show = input.type === "password";
    input.type = show ? "text" : "password";
    icon.textContent = show ? "visibility_off" : "visibility";
    btn.setAttribute("aria-pressed", String(show));
    btn.setAttribute("aria-label", show ? "Masquer le mot de passe" : "Afficher le mot de passe");
  });
});