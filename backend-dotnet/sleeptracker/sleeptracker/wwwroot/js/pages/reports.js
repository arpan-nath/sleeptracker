// wwwroot/js/pages/reports.js — « Mes rapports » : période rapide et contrôle des dates, envoi unique, graphique du
// rapport (Chart.js) et arrivée du rapport en temps réel (SignalR, message « ReportUpdated »).
// Tout est optionnel : sans JavaScript, le formulaire est validé par le serveur et la page affiche l'état au chargement.
(function () {
    const page = document.querySelector(".st-reports");
    const textBlock = document.getElementById("st-reports-text");
    if (!page || !textBlock) return;
    let text;
    try { text = JSON.parse(textBlock.textContent); } catch { return; }

    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const DAY = 24 * 60 * 60 * 1000;
    const parseDate = (s) => new Date(s + "T00:00:00");
    const isoDate = (d) => [d.getFullYear(), String(d.getMonth() + 1).padStart(2, "0"), String(d.getDate()).padStart(2, "0")].join("-");
    const format = (template, ...values) => values.reduce((s, v, i) => s.replace(`{${i}}`, v), template);

    const preview = page.querySelector("[data-st-report-preview]");
    const previewStatus = preview.querySelector("[data-st-preview-status]");
    const previewFrame = preview.querySelector("[data-st-preview-frame]");
    const previewActions = preview.querySelector("[data-st-preview-actions]");
    const previewRefresh = preview.querySelector("[data-st-preview-refresh]");
    let previewTrigger = null;
    let showingRequestedReport = false;

    function openPreview(trigger, requested) {
        if (typeof preview.showModal !== "function") return;
        previewTrigger = trigger;
        showingRequestedReport = requested;
        if (!preview.open) preview.showModal();
    }

    preview.addEventListener("close", () => {
        showingRequestedReport = false;
        previewTrigger?.focus();
    });

    page.querySelectorAll("[data-st-open-report-preview]").forEach(link => {
        link.addEventListener("click", event => {
            if (typeof preview.showModal !== "function" || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            event.preventDefault();
            previewFrame.src = link.href;
            preview.querySelector("[data-st-preview-pdf]").href = link.href;
            preview.querySelector("[data-st-preview-download]").href = link.dataset.stDownloadUrl;
            previewFrame.hidden = previewActions.hidden = false;
            previewStatus.hidden = true;
            if (previewRefresh) previewRefresh.hidden = true;
            openPreview(link, false);
        });
    });

    if (text.previewId !== null) {
        openPreview(page.querySelector("[data-st-report-submit]:not([disabled]), [data-st-open-report-preview], h1"), true);
    }

    // --- Formulaire : période rapide, contrôle des dates (le serveur valide aussi), un seul envoi ---
    const form = document.querySelector("[data-st-report-form]");
    if (form) {
        const start = form.querySelector('input[name="Form.DateRangeStart"]');
        const end = form.querySelector('input[name="Form.DateRangeEnd"]');
        const msg = form.querySelector("[data-st-range-msg]");
        const submit = form.querySelector("[data-st-report-submit]");
        const presets = form.querySelectorAll("[data-st-preset]");

        const press = (button) => presets.forEach(b => b.setAttribute("aria-pressed", String(b === button)));

        presets.forEach(button => button.addEventListener("click", () => {
            const last = parseDate(end.value && end.value <= end.max ? end.value : end.max);
            end.value = isoDate(last);
            start.value = isoDate(new Date(last.getFullYear(), last.getMonth(), last.getDate() - (Number(button.dataset.stPreset) - 1)));
            press(button);
            check();
        }));

        [start, end].forEach(input => input.addEventListener("input", () => { press(null); check(); }));

        function check() {
            [start, end].forEach(i => { i.classList.remove("is-invalid"); });
            msg.classList.remove("is-error");
            if (!start.value || !end.value) return fail(text.required, !start.value ? start : end);
            const days = Math.round((parseDate(end.value) - parseDate(start.value)) / DAY) + 1;
            if (end.value > end.max) return fail(text.future, end);
            if (days < 1) return fail(text.order, start);
            if (days > text.maxDays) return fail(text.tooLong, start);
            [start, end].forEach(i => i.removeAttribute("aria-invalid"));
            msg.textContent = days === 1 ? text.oneNight : format(text.nights, days);
            return true;
        }
        function fail(message, input) {
            msg.textContent = message;
            msg.classList.add("is-error");
            input.classList.add("is-invalid");
            input.setAttribute("aria-invalid", "true");
            return false;
        }

        // Valeurs déjà présentes (plage proposée ou renvoyée par le serveur) : message sans marquer d'erreur
        if (start.value && end.value) check();

        form.addEventListener("submit", e => {
            if (submit.disabled || !check()) { e.preventDefault(); return; }
            // Double clic : un seul envoi (le serveur refuse aussi une seconde demande sur la même plage)
            submit.disabled = true;
            submit.setAttribute("aria-busy", "true");
            msg.textContent = text.submitting;
            previewFrame.hidden = previewActions.hidden = true;
            if (previewRefresh) previewRefresh.hidden = true;
            previewStatus.textContent = text.submitting;
            previewStatus.hidden = false;
            openPreview(submit, false);
        });
    }

    // --- Envoi par courriel : un seul envoi par clic ---
    document.querySelectorAll("[data-st-email-form]").forEach(emailForm => emailForm.addEventListener("submit", () => {
        const button = emailForm.querySelector("button");
        if (button) { button.disabled = true; button.setAttribute("aria-busy", "true"); }
    }));

    // --- Graphique : score par nuit du rapport affiché ---
    const canvas = document.getElementById("st-chart-report");
    const dataBlock = document.getElementById("st-report-data");
    let chart;
    function buildChart() {
        if (!canvas || !dataBlock || typeof window.Chart === "undefined") return;
        let data;
        try { data = JSON.parse(dataBlock.textContent); } catch { return; }
        chart?.destroy();
        const css = getComputedStyle(page);
        const v = (name) => css.getPropertyValue(name).trim();
        const color = v("--st-data"), grid = v("--st-chart-grid"), muted = v("--st-muted");
        const surface = getComputedStyle(page.querySelector(".st-card")).backgroundColor;
        const ink = getComputedStyle(document.body).color;
        const dayShort = new Intl.DateTimeFormat(text.locale, { weekday: "short", day: "numeric" });
        const dayLong = new Intl.DateTimeFormat(text.locale, { weekday: "long", day: "numeric", month: "long" });

        window.Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
        chart = new window.Chart(canvas, {
            type: "line",
            data: {
                labels: data.nights.map(n => dayShort.format(parseDate(n.date))),
                datasets: [{
                    data: data.nights.map(n => n.score),
                    spanGaps: true,
                    borderColor: color, borderWidth: 2, tension: .3,
                    pointRadius: 4, pointHoverRadius: 6,
                    pointBackgroundColor: color, pointBorderColor: surface, pointBorderWidth: 2
                }]
            },
            options: {
                maintainAspectRatio: false,
                animation: reduceMotion ? false : { duration: 400 },
                interaction: { mode: "index", intersect: false },
                plugins: {
                    legend: { display: false },
                    tooltip: {
                        backgroundColor: surface, titleColor: ink, bodyColor: ink,
                        borderColor: grid, borderWidth: 1, padding: 10, cornerRadius: 8, displayColors: false,
                        callbacks: {
                            title: (items) => {
                                const s = dayLong.format(parseDate(data.nights[items[0].dataIndex].date));
                                return s.charAt(0).toUpperCase() + s.slice(1);
                            },
                            label: (i) => format(text.tipScore, i.raw)
                        }
                    }
                },
                scales: {
                    x: { grid: { display: false }, border: { display: false }, ticks: { color: muted, maxRotation: 0, autoSkip: true } },
                    y: { min: 0, max: 100, grid: { color: grid }, border: { display: false }, ticks: { color: muted, stepSize: 20 } }
                }
            }
        });
    }
    buildChart();
    // Le thème change les couleurs : on redessine quand data-bs-theme change
    new MutationObserver(buildChart).observe(document.documentElement, { attributes: true, attributeFilter: ["data-bs-theme"] });

    // --- Rapport en cours : rechargement quand il est prêt (ou message s'il a échoué) ---
    const live = document.querySelector("[data-st-report-live]");
    const RETRY_KEY = "st-report-retries";
    let checkingPreview = false;
    let previewFinished = false;

    async function checkPreview() {
        if (checkingPreview || previewFinished) return;
        checkingPreview = true;
        try {
            const response = await fetch(text.previewStatusUrl, { headers: { Accept: "application/json" }, cache: "no-store" });
            if (response.status === 404) {
                previewFinished = true;
                if (showingRequestedReport) {
                    previewStatus.textContent = text.failed;
                    previewRefresh.hidden = true;
                }
                live.textContent = text.failed;
                live.classList.add("st-status--error");
                live.hidden = false;
                // Le rechargement rend la réservation de crédit et l'historique de nouveau disponibles.
                if (showingRequestedReport) preview.addEventListener("close", () => window.location.replace(window.location.pathname), { once: true });
                else window.setTimeout(() => window.location.replace(window.location.pathname), 2500);
            } else if (response.ok && (await response.json()).ready) {
                previewFinished = true;
                window.location.replace(showingRequestedReport ? text.previewReadyUrl : text.reportReadyUrl);
            }
        } catch { /* La prochaine vérification et le lien Actualiser restent disponibles. */ }
        finally { checkingPreview = false; }
    }

    if (text.previewStatusUrl) {
        const poll = window.setInterval(() => {
            if (previewFinished) { window.clearInterval(poll); return; }
            checkPreview();
        }, 2500);
        checkPreview();
    }
    if (!text.pending) {
        try { window.sessionStorage.removeItem(RETRY_KEY); } catch { /* stockage indisponible */ }
        return;
    }
    if (typeof window.signalR === "undefined") return;
    const connection = new window.signalR.HubConnectionBuilder()
        .withUrl(text.hubUrl)
        .withAutomaticReconnect()
        .configureLogging(window.signalR.LogLevel.Warning)
        .build();
    connection.on("ReportUpdated", (update) => {
        if (text.previewStatusUrl) {
            if (update?.reportId === text.previewId) checkPreview();
            return;
        }
        if (preview.open) return;
        if (live) {
            live.classList.toggle("st-status--error", update?.status !== "ready");
            live.hidden = false;
            live.textContent = update?.status === "ready" ? text.ready : text.failed;
        }
        // Prêt ou en échec : la liste et le solde ont changé
        window.setTimeout(() => window.location.assign(window.location.pathname), update?.status === "ready" ? 600 : 2500);
    });
    // Le rapport a pu se terminer avant la connexion (message manqué) : sans nouvelle après quelques secondes, on
    // recharge, au plus quelques fois (un rapport interrompu est retiré au prochain démarrage de l'app).
    const retries =() => { try { return Number(window.sessionStorage.getItem(RETRY_KEY)) || 0; } catch { return 99; } };
    connection.start().then(() => {
        if (text.previewStatusUrl) return;
        window.setTimeout(() => {
            if (preview.open || retries() >= 6) return;
            try { window.sessionStorage.setItem(RETRY_KEY, String(retries() + 1)); } catch { return; }
            window.location.assign(window.location.pathname);
        }, 5000);
    }).catch(() => { /* hub injoignable : le lien « Actualiser » reste disponible */ });
})();
