// wwwroot/js/pages/habits.js — habitudes de vie : confirmation de suppression, focus, annonce du message
// Tout est optionnel : sans JavaScript, le formulaire, la modification et la suppression fonctionnent quand même.
(function () {
    // --- Suppression : confirmation avant d'envoyer le formulaire de l'entrée ---
    const dialog = document.getElementById("st-delete-dialog");
    const textBlock = document.getElementById("st-habits-text");
    if (dialog && typeof dialog.showModal === "function" && textBlock) {
        const text = JSON.parse(textBlock.textContent);
        const message = dialog.querySelector("[data-st-delete-text]");
        let pending = null;

        document.querySelectorAll("form[data-st-delete]").forEach((deleteForm) =>
            deleteForm.addEventListener("submit", (e) => {
                if (deleteForm === pending) return;      // déjà confirmé
                e.preventDefault();
                pending = deleteForm;
                message.textContent = text.deleteText.replace("{0}", deleteForm.dataset.stDay);
                dialog.showModal();
            }));

        dialog.querySelector("[data-st-dialog-cancel]").addEventListener("click", () => dialog.close());
        dialog.querySelector("[data-st-dialog-confirm]").addEventListener("click", () => {
            const confirmed = pending;
            confirmed?.submit();
        });
        // Fermeture (Annuler, Échap) : le focus revient au bouton « Supprimer » de l'entrée
        dialog.addEventListener("close", () => {
            pending?.querySelector("button")?.focus();
            pending = null;
        });
    }

    // --- Après un enregistrement refusé : focus sur le premier champ en erreur ---
    const invalid = document.querySelector("[data-st-habit-form] [aria-invalid='true']");
    if (invalid) {
        (invalid.matches("[role='radiogroup']") ? invalid.querySelector("input") : invalid)?.focus();
    }

    // --- Liens habitudes → score (#55) : formulation par l'IA demandée après l'affichage ---
    // Le texte sans IA reste en place si la requête échoue, si elle est lente ou sans JavaScript.
    const links = document.querySelector("[data-st-links][data-st-links-url]");
    if (links && textBlock && typeof fetch === "function") {
        const text = JSON.parse(textBlock.textContent);
        fetch(links.dataset.stLinksUrl, { headers: { Accept: "application/json" }, credentials: "same-origin" })
            .then((response) => (response.ok && response.status !== 204 ? response.json() : null))
            .then((narrative) => {
                if (!narrative || typeof narrative.text !== "string" || narrative.source === "fallback") return;
                links.querySelector("[data-st-links-text]").textContent = narrative.text;
                const source = links.querySelector("[data-st-links-source]");
                source.textContent = narrative.source === "ai" ? text.linksAi : text.linksDemo;
                source.hidden = false;
            })
            .catch(() => { /* texte sans IA gardé */ });
    }

    // --- Message de confirmation : réinséré pour être annoncé par les lecteurs d'écran ---
    const status = document.querySelector("[data-st-announce]");
    if (status) {
        const message = status.textContent;
        status.textContent = "";
        setTimeout(() => { status.textContent = message; }, 100);
    }
})();
