// documentation/templates/reports/reports.js — formulaire « Nouveau rapport », graphique du rapport, animations
// Dépendances : Chart.js 4 (global « Chart ») pour le graphique, anime.js v4 (global « anime », optionnel).
(function () {
    // --- Données d'exemple (fictives) : nuits du rapport affiché ---
    // Dans l'application : ScoresJson du Report.
    const REPORT_NIGHTS = [
        { date: "2026-10-10", score: 88 }, { date: "2026-10-11", score: 82 },
        { date: "2026-10-12", score: 86 }, { date: "2026-10-13", score: 72 },
        { date: "2026-10-14", score: 87 }, { date: "2026-10-15", score: 76 },
        { date: "2026-10-16", score: 82 }
    ];

    const root = document.documentElement;
    const page = document.querySelector(".st-reports");
    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const hasAnime = typeof window.anime !== "undefined" && !reduceMotion;
    const DAY = 24 * 60 * 60 * 1000;
    const parseDate = (s) => new Date(s + "T00:00:00");
    // Date locale au format AAAA-MM-JJ (toISOString passerait en UTC et pourrait changer de jour)
    const isoDate = (d) => [d.getFullYear(), String(d.getMonth() + 1).padStart(2, "0"), String(d.getDate()).padStart(2, "0")].join("-");

    // --- Formulaire : période rapide, validation des dates, blocage si solde < 1 ---
    const form = document.querySelector("[data-st-report-form]");
    if (form) {
        const start = form.querySelector("#st-start");
        const end = form.querySelector("#st-end");
        const msg = form.querySelector("[data-st-range-msg]");
        const submit = form.querySelector("[data-st-report-submit]");
        const blocked = form.querySelector("[data-st-blocked]");
        const balance = Number(form.dataset.stBalance);
        const presets = form.querySelectorAll('input[name="preset"]');

        // Solde insuffisant : le serveur refuse aussi la génération (cahier des charges F)
        if (!(balance >= 1)) {
            submit.disabled = true;
            blocked.hidden = false;
        }

        // Une période rapide remplit les deux dates (fin = dernière nuit enregistrée)
        presets.forEach(radio => radio.addEventListener("change", () => {
            const last = parseDate(end.max);
            end.value = end.max;
            start.value = isoDate(new Date(last.getFullYear(), last.getMonth(), last.getDate() - (Number(radio.value) - 1)));
            check();
        }));

        // Modifier une date à la main désélectionne la période rapide
        [start, end].forEach(input => input.addEventListener("input", () => {
            presets.forEach(r => { r.checked = false; });
            check();
        }));

        function check() {
            start.classList.remove("is-invalid");
            end.classList.remove("is-invalid");
            msg.classList.remove("is-error");
            if (!start.value || !end.value) {
                return fail("Choisissez une date de début et une date de fin.", !start.value ? start : end);
            }
            const nights = Math.round((parseDate(end.value) - parseDate(start.value)) / DAY) + 1;
            if (nights < 1) return fail("La date de début doit précéder la date de fin.", start);
            if (end.value > end.max) return fail("La date de fin ne peut pas être dans le futur.", end);
            msg.textContent = nights === 1 ? "1 nuit sera analysée." : `${nights} nuits seront analysées.`;
            return true;
        }
        function fail(text, input) {
            msg.textContent = text;
            msg.classList.add("is-error");
            input.classList.add("is-invalid");
            input.setAttribute("aria-invalid", "true");
            return false;
        }
        [start, end].forEach(input => input.addEventListener("input", () => input.removeAttribute("aria-invalid")));

        form.addEventListener("submit", e => {
            if (submit.disabled || !check()) e.preventDefault();
        });
    }

    // --- Graphique : score par nuit ---
    const canvas = document.getElementById("st-chart-report");
    let chart;
    function buildChart() {
        if (!canvas || typeof window.Chart === "undefined") return;
        chart?.destroy();
        const css = getComputedStyle(page);
        const v = (name) => css.getPropertyValue(name).trim();
        const data = v("--st-data"), grid = v("--st-chart-grid"), text = v("--st-muted");
        const surface = getComputedStyle(page.querySelector(".st-card")).backgroundColor;
        const ink = getComputedStyle(document.body).color;
        const dayShort = new Intl.DateTimeFormat("fr-CA", { weekday: "short", day: "numeric" });
        const dayLong = new Intl.DateTimeFormat("fr-CA", { weekday: "long", day: "numeric", month: "long" });

        chart = new Chart(canvas, {
            type: "line",
            data: {
                labels: REPORT_NIGHTS.map(n => dayShort.format(parseDate(n.date))),
                datasets: [{
                    data: REPORT_NIGHTS.map(n => n.score),
                    borderColor: data, borderWidth: 2, tension: .3,
                    pointRadius: 4, pointHoverRadius: 6,
                    pointBackgroundColor: data, pointBorderColor: surface, pointBorderWidth: 2
                }]
            },
            options: {
                maintainAspectRatio: false,
                animation: reduceMotion ? false : undefined,
                interaction: { mode: "index", intersect: false },
                plugins: {
                    legend: { display: false },
                    tooltip: {
                        backgroundColor: surface, titleColor: ink, bodyColor: ink,
                        borderColor: grid, borderWidth: 1, padding: 10, cornerRadius: 8, displayColors: false,
                        callbacks: {
                            title: (items) => {
                                const s = dayLong.format(parseDate(REPORT_NIGHTS[items[0].dataIndex].date));
                                return s.charAt(0).toUpperCase() + s.slice(1);
                            },
                            label: (i) => `Score : ${i.raw}/100`
                        }
                    }
                },
                scales: {
                    x: { grid: { display: false }, border: { display: false }, ticks: { color: text, maxRotation: 0 } },
                    y: { min: 50, max: 100, grid: { color: grid }, border: { display: false },
                         ticks: { color: text, stepSize: 10 } }
                }
            }
        });
    }
    if (typeof window.Chart !== "undefined") Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
    buildChart();

    // Le thème change les couleurs : on redessine quand data-bs-theme change
    new MutationObserver(buildChart).observe(root, { attributes: true, attributeFilter: ["data-bs-theme"] });

    // --- Animations anime.js (au chargement seulement) ---
    if (!hasAnime) return;
    const { animate, stagger } = window.anime;

    animate(page.querySelectorAll(".st-card"), {
        opacity: { from: 0, to: 1 },
        translateY: { from: 14, to: 0 },
        duration: 550, delay: stagger(70), ease: "outQuad"
    });
    page.querySelectorAll("[data-st-count]").forEach(el => {
        const end = Number(el.textContent);
        const state = { v: 0 };
        animate(state, {
            v: end, duration: 1100, delay: 200, ease: "outExpo",
            onUpdate: () => { el.textContent = Math.round(state.v); }
        });
    });
    animate(page.querySelectorAll(".st-meter > span"), {
        scaleX: { from: 0, to: 1 },
        duration: 900, delay: stagger(90, { start: 300 }), ease: "outCubic"
    });
})();
