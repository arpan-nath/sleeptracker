// wwwroot/js/pages/tracking.js — suivi du sommeil : aperçu de la durée, confirmation de suppression, focus
// Tout est optionnel : sans JavaScript, le formulaire, la modification et la suppression fonctionnent quand même.
(function () {
    // --- Aperçu « Durée réelle » : recalculé par le serveur (ISleepTrackingService) pendant la saisie ---
    const form = document.querySelector("[data-st-sleep-form]");
    const preview = document.querySelector("[data-st-duration]");
    if (form && preview && form.dataset.stDurationUrl) {
        let timer;
        let request;
        const value = (name) => form.elements[`Form.${name}`]?.value ?? "";

        async function refresh() {
            request?.abort();
            request = new AbortController();
            const query = new URLSearchParams({
                bedtime: value("Bedtime"),
                wakeTime: value("WakeTime"),
                sleepOnsetMinutes: value("SleepOnsetMinutes"),
                awakenings: value("Awakenings")
            });
            preview.classList.add("is-loading");
            try {
                const response = await fetch(`${form.dataset.stDurationUrl}?${query}`, {
                    signal: request.signal,
                    headers: { "X-Requested-With": "XMLHttpRequest" }
                });
                if (response.ok) preview.innerHTML = await response.text();
            } catch {
                /* hors ligne ou requête remplacée : on garde le dernier aperçu, le serveur recalcule à l'enregistrement */
            } finally {
                preview.classList.remove("is-loading");
            }
        }

        form.querySelectorAll("[data-st-duration-input]").forEach((input) =>
            input.addEventListener("input", () => {
                clearTimeout(timer);
                timer = setTimeout(refresh, 300);
            }));
    }

    // --- Suppression : confirmation avant d'envoyer le formulaire de l'entrée ---
    const dialog = document.getElementById("st-delete-dialog");
    const textBlock = document.getElementById("st-tracking-text");
    if (dialog && typeof dialog.showModal === "function" && textBlock) {
        const text = JSON.parse(textBlock.textContent);
        const message = dialog.querySelector("[data-st-delete-text]");
        let pending = null;

        document.querySelectorAll("form[data-st-delete]").forEach((deleteForm) =>
            deleteForm.addEventListener("submit", (e) => {
                if (deleteForm === pending) return;      // déjà confirmé
                e.preventDefault();
                pending = deleteForm;
                message.textContent = text.deleteText.replace("{0}", deleteForm.dataset.stNight);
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

    // --- Saisie en langage naturel (#58) : la phrase préremplit le formulaire, rien n'est enregistré ---
    const naturalForm = document.querySelector("[data-st-natural-form]");
    if (naturalForm) {
        const sentence = naturalForm.querySelector("[data-st-natural-sentence]");
        const submitButton = naturalForm.querySelector("[data-st-natural-submit]");
        const label = naturalForm.querySelector("[data-st-natural-label]");
        const idleLabel = label?.textContent;
        let sent = false;

        naturalForm.addEventListener("submit", (e) => {
            // Un seul envoi à la fois (l'analyse peut prendre quelques secondes)
            if (sent) { e.preventDefault(); return; }
            sent = true;
            // Les notes déjà écrites sont gardées : elles ne sont pas envoyées à l'analyse
            const notes = form?.elements["Form.Notes"];
            const hidden = naturalForm.querySelector("[data-st-natural-notes]");
            if (notes && hidden) hidden.value = notes.value;
            submitButton?.setAttribute("aria-disabled", "true");
            if (label && textBlock) label.textContent = JSON.parse(textBlock.textContent).analyzing;
        });
        // Retour de la page précédente (cache du navigateur) : le bouton redevient utilisable
        window.addEventListener("pageshow", () => {
            sent = false;
            submitButton?.removeAttribute("aria-disabled");
            if (label && idleLabel !== undefined) label.textContent = idleLabel;
        });
        // Entrée envoie la phrase ; Maj+Entrée garde un retour à la ligne
        sentence?.addEventListener("keydown", (e) => {
            if (e.key === "Enter" && !e.shiftKey && !e.isComposing) {
                e.preventDefault();
                naturalForm.requestSubmit();
            }
        });

        // Après l'analyse : focus sur le rappel « proposition à vérifier », ou sur la phrase en erreur
        const notice = document.querySelector("[data-st-natural-notice]");
        if (notice) notice.focus();
        else if (naturalForm.querySelector("[data-st-natural-error]")) sentence?.focus();
    }

    // --- Après un enregistrement refusé : focus sur le premier champ en erreur ---
    const invalid = document.querySelector("[data-st-sleep-form] [aria-invalid='true']");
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
