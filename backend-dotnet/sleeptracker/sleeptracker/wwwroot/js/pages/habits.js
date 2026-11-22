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

    // --- Message de confirmation : réinséré pour être annoncé par les lecteurs d'écran ---
    const status = document.querySelector("[data-st-announce]");
    if (status) {
        const message = status.textContent;
        status.textContent = "";
        setTimeout(() => { status.textContent = message; }, 100);
    }
})();
