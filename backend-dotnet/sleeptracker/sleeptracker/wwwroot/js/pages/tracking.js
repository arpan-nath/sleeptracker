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

    // --- Saisie express (« Comme hier ? ») : le brouillon n'est jamais écrasé ---
    // La carte n'apparaît que si le formulaire est encore vierge quand ce script s'exécute, et disparaît dès qu'il est
    // modifié. Une action express en cours (enregistrement ou « Ajuster ») bloque l'autre et verrouille le formulaire
    // (inert) jusqu'à la page suivante ; si elle n'aboutit pas (retour arrière, Échap pour arrêter le chargement),
    // tout redevient utilisable.
    const expressCard = document.querySelector("[data-st-express]");
    if (form && expressCard) {
        const fields = [...form.elements].filter((el) => el.type !== "hidden" && "defaultValue" in el);
        const isDirty = () => fields.some((el) => (el.type === "radio" || el.type === "checkbox")
            ? el.checked !== el.defaultChecked
            : el.value !== el.defaultValue);

        if (!isDirty()) {
            const expressForm = expressCard.querySelector("form[data-st-express-form]");
            const expressButton = expressForm?.querySelector("button");
            let pending = false;

            const hideExpress = () => { if (!pending) expressCard.hidden = true; };
            form.addEventListener("input", hideExpress);
            form.addEventListener("change", hideExpress);

            const start = () => {
                pending = true;
                form.inert = true;
                expressButton?.setAttribute("aria-disabled", "true");
            };
            const reset = () => {
                pending = false;
                form.inert = false;
                expressButton?.removeAttribute("aria-disabled");
            };

            expressForm?.addEventListener("submit", (e) => {
                if (pending) {
                    e.preventDefault();   // double clic, ou « Ajuster » déjà en cours : une seule action
                    return;
                }
                start();
            });
            expressCard.querySelector("[data-st-express-adjust]")?.addEventListener("click", (e) => {
                // Ouverture dans un nouvel onglet : cette page reste utilisable
                if (e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
                if (pending) {
                    e.preventDefault();
                    return;
                }
                start();
            });
            window.addEventListener("pageshow", reset);
            document.addEventListener("keydown", (e) => { if (e.key === "Escape" && pending) reset(); });
            expressCard.hidden = false;
        }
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
