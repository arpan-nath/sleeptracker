// =========================================================
// SleepTrack – Modification du profil
// Ce fichier gère l'interface : validation avec messages d'erreur,
// mise en forme de la carte, thème, menus.
// L'enregistrement des données est fait par le serveur (envoi POST du formulaire).
// =========================================================

// Identifiants des champs du formulaire.
// Si les id changent un jour dans le HTML, il suffit de les modifier ici.
const IDS = {
  form: "profile-form",
  firstname: "firstname",
  lastname: "lastname",
  email: "email",
  cardName: "cardName",
  cardNumber: "cardNumber",
  cardExpiry: "cardExpiry"
};

const form = document.getElementById(IDS.form);
const firstnameInput = document.getElementById(IDS.firstname);
const lastnameInput = document.getElementById(IDS.lastname);
const emailInput = document.getElementById(IDS.email);
const cardNameInput = document.getElementById(IDS.cardName);
const cardNumberInput = document.getElementById(IDS.cardNumber);
const cardExpiryInput = document.getElementById(IDS.cardExpiry);

const inputs = [
  firstnameInput, lastnameInput, emailInput,
  cardNameInput, cardExpiryInput, cardNumberInput
];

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

// ---------- Mise en forme de la carte ----------
// Numéro : 1234 5678 9012 3456
cardNumberInput.addEventListener("input", () => {
  const digits = cardNumberInput.value.replace(/\D/g, "").slice(0, 16);
  cardNumberInput.value = digits.replace(/(.{4})/g, "$1 ").trim();
});

// Expiration : MM / AA
cardExpiryInput.addEventListener("input", () => {
  const digits = cardExpiryInput.value.replace(/\D/g, "").slice(0, 4);
  cardExpiryInput.value = digits.length > 2 ? digits.slice(0, 2) + " / " + digits.slice(2) : digits;
});

// ---------- Validation ----------
function isExpiryValid(value) {
  const match = /^(\d{2}) \/ (\d{2})$/.exec(value);
  if (!match) return false;

  const month = Number(match[1]);
  const year = 2000 + Number(match[2]);
  if (month < 1 || month > 12) return false;

  const now = new Date();
  const currentYear = now.getFullYear();
  const currentMonth = now.getMonth() + 1;
  return year > currentYear || (year === currentYear && month >= currentMonth);
}

function validate() {
  let valid = true;

  // --- Coordonnées ---
  if (!firstnameInput.value.trim()) {
    setFieldError(firstnameInput, "Veuillez entrer votre prénom.");
    valid = false;
  } else {
    setFieldError(firstnameInput, "");
  }

  if (!lastnameInput.value.trim()) {
    setFieldError(lastnameInput, "Veuillez entrer votre nom.");
    valid = false;
  } else {
    setFieldError(lastnameInput, "");
  }

  const email = emailInput.value.trim();
  if (!email) {
    setFieldError(emailInput, "Veuillez entrer votre adresse courriel.");
    valid = false;
  } else if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
    setFieldError(emailInput, "Cette adresse courriel n’est pas valide.");
    valid = false;
  } else {
    setFieldError(emailInput, "");
  }

  // --- Carte bancaire ---
  // Numéro vide = on conserve la carte actuelle (rien à vérifier).
  // La carte n'est vérifiée que si un nouveau numéro ou une expiration est saisi.
  const cardNumber = cardNumberInput.value.replace(/\s/g, "");
  const cardExpiry = cardExpiryInput.value.trim();
  const cardChanged = Boolean(cardNumber || cardExpiry);

  if (cardChanged) {
    if (cardNameInput.value.trim().length < 2) {
      setFieldError(cardNameInput, "Veuillez entrer le nom inscrit sur la carte.");
      valid = false;
    } else {
      setFieldError(cardNameInput, "");
    }

    if (!cardNumber) {
      setFieldError(cardNumberInput, "Entrez le nouveau numéro de carte pour modifier la carte.");
      valid = false;
    } else if (cardNumber.length !== 16) {
      setFieldError(cardNumberInput, "Le numéro de carte doit contenir 16 chiffres.");
      valid = false;
    } else {
      setFieldError(cardNumberInput, "");
    }

    if (!cardExpiry) {
      setFieldError(cardExpiryInput, "Veuillez entrer la date d’expiration.");
      valid = false;
    } else if (!isExpiryValid(cardExpiry)) {
      setFieldError(cardExpiryInput, "Date invalide ou carte expirée (format MM / AA).");
      valid = false;
    } else {
      setFieldError(cardExpiryInput, "");
    }
  } else {
    [cardNameInput, cardNumberInput, cardExpiryInput].forEach((input) => setFieldError(input, ""));
  }

  return valid;
}

// ---------- Envoi ----------
// Si tout est valide, on laisse le navigateur envoyer le formulaire (POST) au serveur.
// Sinon, on bloque l'envoi et on place le curseur sur le premier champ en erreur.
form.addEventListener("submit", (event) => {
  if (!validate()) {
    event.preventDefault();
    form.querySelector(".invalid").focus();
  }
});

// ---------- Thème clair / sombre ----------
// L'icône montre le thème actuel : ☼ en clair, ☾ en sombre.
const root = document.documentElement;
const themeBtn = document.getElementById("theme-toggle");
const themeIcon = document.getElementById("theme-icon");

function applyTheme(theme) {
  if (theme === "dark") {
    root.setAttribute("data-theme", "dark");
  } else {
    root.removeAttribute("data-theme");
  }
  themeIcon.textContent = theme === "dark" ? "☾" : "☼";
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
