// documentation/templates/habitudes/habitudes.js — interface du suivi des habitudes (ajout, modification, suppression)
// Aucun calcul métier ici : le Score d'habitudes est calculé côté serveur. Le texte saisi est inséré avec textContent.
(function () {
    const form = document.getElementById("st-habit-form");
    const formCard = document.getElementById("st-form-card");
    const formTitle = document.getElementById("st-form-title");
    const submitBtn = form.querySelector("[data-st-submit]");
    const cancelBtn = form.querySelector("[data-st-cancel]");
    const status = formCard.querySelector("[data-st-status]");
    const dateField = form.elements.Date;
    const dateError = document.getElementById("st-date-error");
    const stressError = document.getElementById("st-stress-error");

    const list = document.querySelector("[data-st-list]");
    const count = document.querySelector("[data-st-count]");
    const empty = document.querySelector("[data-st-empty]");
    const historyTitle = document.getElementById("st-history-title");
    const template = document.getElementById("st-entry-template");

    const dialog = document.getElementById("st-delete-dialog");
    const dialogDate = dialog.querySelector("[data-st-delete-date]");

    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

    // Champs de HabitEntry (noms C#). Sur chaque entrée : data-date, data-caffeine-last-time, etc.
    const FIELDS = ["Date", "CaffeineLastTime", "AlcoholDrinks", "ScreenMinutesBeforeBed",
                    "ExerciseMinutes", "StressLevel", "NapMinutes", "Notes"];
    const key = (field) => field[0].toLowerCase() + field.slice(1);

    let editing = null;      // entrée en cours de modification (null = nouvelle entrée)
    let pendingDelete = null;
    let nextId = 100;        // Id fictif pour les entrées ajoutées (dans l'app : Id de la base)

    // --- Formats (français) ---
    const dateFormat = new Intl.DateTimeFormat("fr-CA", { weekday: "long", day: "numeric", month: "long", timeZone: "UTC" });
    const formatDate = (iso) => dateFormat.format(new Date(iso + "T00:00:00Z"));
    const formatTime = (hhmm) => hhmm ? hhmm.replace(":", " h ") : "Aucune";
    const formatMinutes = (n, none) => {
        if (n === 0) return none;
        if (n < 60) return n + " min";
        const m = n % 60;
        return Math.floor(n / 60) + " h" + (m ? " " + String(m).padStart(2, "0") : "");
    };
    const OUT = {
        Date: formatDate,
        CaffeineLastTime: formatTime,
        AlcoholDrinks: (v) => Number(v) === 0 ? "Aucune" : v + (Number(v) > 1 ? " consommations" : " consommation"),
        ScreenMinutesBeforeBed: (v) => formatMinutes(Number(v), "0 min"),
        ExerciseMinutes: (v) => formatMinutes(Number(v), "Aucun"),
        StressLevel: (v) => v + "/10",
        NapMinutes: (v) => formatMinutes(Number(v), "Aucune")
    };

    function today() {
        const d = new Date();
        return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
    }

    // --- Historique ---
    function read(entry) {
        const data = { Id: entry.dataset.id };
        FIELDS.forEach((f) => { data[f] = entry.dataset[key(f)] ?? ""; });
        return data;
    }

    function render(data) {
        const entry = template.content.firstElementChild.cloneNode(true);
        entry.dataset.id = data.Id;
        FIELDS.forEach((f) => { entry.dataset[key(f)] = data[f]; });

        entry.querySelectorAll("[data-st-out]").forEach((el) => {
            const f = el.dataset.stOut;
            if (f === "Notes") {
                el.textContent = data.Notes ? `« ${data.Notes} »` : "";
                el.hidden = !data.Notes;
            } else {
                el.textContent = OUT[f](data[f]);
            }
        });

        const label = formatDate(data.Date);
        entry.querySelector('[data-action="edit"]').setAttribute("aria-label", `Modifier l’entrée du ${label}`);
        entry.querySelector('[data-action="delete"]').setAttribute("aria-label", `Supprimer l’entrée du ${label}`);
        return entry;
    }

    // De la plus récente à la plus ancienne (les dates AAAA-MM-JJ se comparent comme du texte)
    function sortList() {
        [...list.children]
            .sort((a, b) => b.dataset.date.localeCompare(a.dataset.date))
            .forEach((entry) => list.appendChild(entry));
    }

    function updateCount() {
        const n = list.children.length;
        count.textContent = `${n} jour${n > 1 ? "s" : ""}`;
        count.hidden = n === 0;
        list.hidden = n === 0;
        empty.hidden = n > 0;
        document.querySelectorAll("[data-st-has-data]").forEach((el) => { el.hidden = n === 0; });
    }

    // Contrainte unique UserId + Date (on ignore l'entrée en cours de modification)
    const dateTaken = (date) => [...list.children].some((e) => e !== editing && e.dataset.date === date);

    function say(message) {
        status.textContent = "";
        window.setTimeout(() => { status.textContent = message; }, 50);
    }

    // --- Erreurs ---
    function showDateError(show) {
        dateError.hidden = !show;
        if (show) dateField.setAttribute("aria-invalid", "true");
        else dateField.removeAttribute("aria-invalid");
    }
    function clearErrors() {
        showDateError(false);
        stressError.hidden = true;
    }

    // --- Modification ---
    function startEdit(entry) {
        if (editing) editing.classList.remove("is-editing");
        editing = entry;
        entry.classList.add("is-editing");

        const data = read(entry);
        form.elements.Id.value = data.Id;
        FIELDS.forEach((f) => { form.elements[f].value = data[f]; });

        clearErrors();
        status.textContent = "";
        formTitle.textContent = "Modifier l’entrée";
        submitBtn.textContent = "Enregistrer les modifications";
        cancelBtn.hidden = false;
        formCard.classList.add("is-editing");
        formCard.scrollIntoView({ behavior: reduceMotion ? "auto" : "smooth", block: "start" });
        dateField.focus({ preventScroll: true });
    }

    function resetForm() {
        form.reset();
        form.elements.Id.value = "";
        dateField.value = today();
        if (editing) editing.classList.remove("is-editing");
        editing = null;
        clearErrors();
        formTitle.textContent = "Nouvelle entrée";
        submitBtn.textContent = "Enregistrer la journée";
        cancelBtn.hidden = true;
        formCard.classList.remove("is-editing");
    }

    // --- Suppression (avec confirmation) ---
    function askDelete(entry) {
        pendingDelete = entry;
        dialogDate.textContent = formatDate(entry.dataset.date);
        dialog.showModal();
    }

    dialog.querySelector("[data-st-dialog-cancel]").addEventListener("click", () => dialog.close());
    dialog.addEventListener("close", () => { pendingDelete = null; });
    dialog.querySelector("[data-st-dialog-confirm]").addEventListener("click", () => {
        const entry = pendingDelete;
        if (entry === editing) resetForm();
        entry.remove();
        dialog.close();
        updateCount();
        historyTitle.focus();
        say("Entrée supprimée.");
    });

    // --- Événements ---
    list.addEventListener("click", (e) => {
        const btn = e.target.closest("[data-action]");
        if (!btn) return;
        const entry = btn.closest(".st-entry");
        if (btn.dataset.action === "edit") startEdit(entry);
        else askDelete(entry);
    });

    cancelBtn.addEventListener("click", () => {
        const entry = editing;
        resetForm();
        entry?.querySelector('[data-action="edit"]').focus();
    });

    dateField.addEventListener("input", () => showDateError(false));
    form.addEventListener("change", (e) => { if (e.target.name === "StressLevel") stressError.hidden = true; });

    // La validation native (required, min, max, step) s'applique avant cet événement
    form.addEventListener("submit", (e) => {
        e.preventDefault();
        const values = new FormData(form);
        const duplicate = dateTaken(values.get("Date"));
        const noStress = !values.get("StressLevel");

        showDateError(duplicate);
        stressError.hidden = !noStress;
        if (duplicate) { dateField.focus(); return; }
        if (noStress) { form.elements.StressLevel[0].focus(); return; }

        const data = { Id: editing ? editing.dataset.id : String(nextId++) };
        FIELDS.forEach((f) => { data[f] = String(values.get(f) ?? "").trim(); });
        ["AlcoholDrinks", "ScreenMinutesBeforeBed", "ExerciseMinutes", "NapMinutes"].forEach((f) => {
            data[f] = String(Number(data[f]));
        });

        const wasEditing = editing;
        const entry = render(data);
        if (wasEditing) wasEditing.replaceWith(entry);
        else list.appendChild(entry);
        editing = null;

        sortList();
        updateCount();
        resetForm();
        say(wasEditing ? "Entrée modifiée." : "Journée enregistrée.");
    });

    // --- Initialisation ---
    dateField.max = today();
    if (new URLSearchParams(location.search).has("vide")) list.replaceChildren();
    resetForm();
    updateCount();
})();
