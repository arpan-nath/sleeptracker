// wwwroot/js/pages/auth.js — pages Identity (inscription, connexion).
// Amélioration progressive : sans JavaScript, les formulaires fonctionnent et les boutons œil restent cachés.
(function () {
    "use strict";

    // Afficher / masquer le mot de passe (aria-pressed porte l'état, le nom du bouton reste fixe)
    document.querySelectorAll("[data-st-password]").forEach(function (wrap) {
        var input = wrap.querySelector("input");
        var toggle = wrap.querySelector("[data-st-password-toggle]");
        if (!input || !toggle) return;

        var show = toggle.querySelector('[data-st-icon="show"]');
        var hide = toggle.querySelector('[data-st-icon="hide"]');
        toggle.hidden = false;
        wrap.classList.add("has-toggle");

        toggle.addEventListener("click", function () {
            var visible = input.type === "password";
            input.type = visible ? "text" : "password";
            toggle.setAttribute("aria-pressed", String(visible));
            if (show) show.hidden = visible;
            if (hide) hide.hidden = !visible;
        });
    });

    // Un seul envoi : le bouton est désactivé pendant la requête (évite une double inscription)
    document.querySelectorAll("[data-st-auth-form]").forEach(function (form) {
        form.addEventListener("submit", function () {
            var submit = form.querySelector("[data-st-submit]");
            if (!submit) return;
            // Après le premier rendu de l'événement, pour que la valeur du bouton parte bien avec le formulaire
            window.setTimeout(function () {
                submit.disabled = true;
                submit.setAttribute("aria-busy", "true");
            }, 0);
        });
    });

    // Après un envoi refusé, le focus va au premier champ en erreur
    var invalid = document.querySelector('[data-st-auth-form] [aria-invalid="true"]');
    if (invalid) invalid.focus();
})();
