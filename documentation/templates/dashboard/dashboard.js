// documentation/templates/dashboard/dashboard.js — graphiques et animations du tableau de bord
// Dépendances : Chart.js 4 (global « Chart ») pour les graphiques, anime.js v4 (global « anime », optionnel)
// pour l'anneau du score, les compteurs et l'apparition des cartes.
(function () {
    // --- Données d'exemple (fictives) : 90 nuits ---
    // [date, coucher, lever, qualité /10, score durée /40, score qualité /30, score régularité /30]
    // Dans l'application : SleepEntry + SleepScore de l'utilisateur, envoyés par le contrôleur ou l'API.
    const NIGHTS = [
        ["2026-07-19","23:00","05:45",7,23,21,30], ["2026-07-20","23:00","05:15",4,17,12,28], ["2026-07-21","22:45","05:15",6,20,18,26], ["2026-07-22","23:00","05:15",8,17,24,27],
        ["2026-07-23","22:00","04:15",4,17,12,21], ["2026-07-24","23:15","07:00",4,37,12,18], ["2026-07-25","22:45","05:15",8,20,24,19], ["2026-07-26","23:15","05:30",8,17,24,19],
        ["2026-07-27","22:00","05:00",8,27,24,19], ["2026-07-28","21:45","06:00",8,37,24,18], ["2026-07-29","22:30","04:45",5,17,15,18], ["2026-07-30","21:45","05:45",5,40,15,18],
        ["2026-07-31","23:00","06:45",5,37,15,17], ["2026-08-01","23:30","06:00",8,20,24,17], ["2026-08-02","23:00","07:00",5,40,15,16], ["2026-08-03","22:00","06:15",8,37,24,16],
        ["2026-08-04","23:00","06:00",6,27,18,16], ["2026-08-05","21:45","05:45",4,40,12,16], ["2026-08-06","22:45","05:00",8,17,24,17], ["2026-08-07","22:45","06:45",8,40,24,18],
        ["2026-08-08","23:15","06:45",7,33,21,17], ["2026-08-09","23:30","07:30",6,40,18,16], ["2026-08-10","22:15","05:15",5,27,15,16], ["2026-08-11","23:15","06:15",4,27,12,17],
        ["2026-08-12","23:00","06:15",8,30,24,18], ["2026-08-13","22:45","06:15",7,33,21,19], ["2026-08-14","23:00","07:15",4,37,12,18], ["2026-08-15","22:30","06:30",7,40,21,18],
        ["2026-08-16","22:45","06:15",5,33,15,19], ["2026-08-17","22:45","06:30",4,37,12,19], ["2026-08-18","23:00","05:30",8,20,24,19], ["2026-08-19","23:00","06:30",6,33,18,20],
        ["2026-08-20","23:15","06:45",8,33,24,21], ["2026-08-21","23:30","07:45",7,37,21,20], ["2026-08-22","22:30","05:00",6,20,18,19], ["2026-08-23","23:15","05:45",4,20,12,20],
        ["2026-08-24","23:15","06:30",8,30,24,21], ["2026-08-25","23:00","07:00",6,40,18,20], ["2026-08-26","23:15","07:00",6,37,18,20], ["2026-08-27","21:45","05:45",6,40,18,19],
        ["2026-08-28","22:45","07:00",4,37,12,19], ["2026-08-29","23:30","05:45",5,17,15,18], ["2026-08-30","00:00","07:15",5,30,15,17], ["2026-08-31","23:15","06:15",7,27,21,17],
        ["2026-09-01","22:30","07:00",6,33,18,18], ["2026-09-02","22:15","06:45",9,33,27,17], ["2026-09-03","22:30","06:30",7,40,21,17], ["2026-09-04","23:30","07:45",8,37,24,17],
        ["2026-09-05","23:30","07:45",8,37,24,18], ["2026-09-06","23:30","07:45",7,37,21,18], ["2026-09-07","22:15","05:30",7,30,21,17], ["2026-09-08","22:15","06:00",7,37,21,16],
        ["2026-09-09","22:00","06:30",7,33,21,16], ["2026-09-10","22:15","06:15",6,40,18,17], ["2026-09-11","22:45","07:00",8,37,24,17], ["2026-09-12","23:15","07:15",7,40,21,17],
        ["2026-09-13","23:30","06:30",9,27,27,18], ["2026-09-14","23:00","07:15",9,37,27,18], ["2026-09-15","22:30","06:45",6,37,18,18], ["2026-09-16","22:30","06:45",6,37,18,18],
        ["2026-09-17","22:15","05:30",7,30,21,17], ["2026-09-18","23:15","06:45",6,33,18,18], ["2026-09-19","23:00","06:00",6,27,18,19], ["2026-09-20","22:45","06:15",6,33,18,20],
        ["2026-09-21","23:00","07:00",6,40,18,21], ["2026-09-22","22:00","05:45",9,37,27,20], ["2026-09-23","22:15","06:15",8,40,24,20], ["2026-09-24","22:45","06:45",9,40,27,21],
        ["2026-09-25","22:45","06:00",9,30,27,21], ["2026-09-26","23:15","07:45",9,33,27,20], ["2026-09-27","23:00","06:15",7,30,21,20], ["2026-09-28","22:00","06:00",8,40,24,20],
        ["2026-09-29","22:30","06:00",6,33,18,20], ["2026-09-30","22:15","06:15",7,40,21,20], ["2026-10-01","22:45","05:45",8,27,24,21], ["2026-10-02","23:15","06:30",8,30,24,21],
        ["2026-10-03","23:15","07:15",7,40,21,20], ["2026-10-04","23:00","06:45",8,37,24,20], ["2026-10-05","22:45","06:30",7,37,21,20], ["2026-10-06","22:45","06:30",9,37,27,21],
        ["2026-10-07","22:45","06:30",7,37,21,21], ["2026-10-08","22:30","07:00",8,33,24,21], ["2026-10-09","23:30","06:30",6,27,18,21], ["2026-10-10","23:30","07:30",9,40,27,21],
        ["2026-10-11","23:00","06:45",8,37,24,21], ["2026-10-12","22:30","06:30",8,40,24,22], ["2026-10-13","00:00","07:30",6,33,18,21], ["2026-10-14","22:00","06:00",9,40,27,20],
        ["2026-10-15","23:15","07:00",6,37,18,21], ["2026-10-16","22:45","06:30",8,37,24,21]
    ].map(([date, bed, wake, quality, dScore, qScore, rScore]) => ({
        date: new Date(date + "T00:00:00"),
        bed: toNightMinutes(bed),
        wake: toNightMinutes(wake),
        quality,
        score: dScore + qScore + rScore
    }));

    const GOAL_HOURS = 8;
    const GOAL_BED = toNightMinutes("22:30");
    const GOAL_WAKE = toNightMinutes("06:30");

    const root = document.documentElement;
    const dash = document.querySelector(".st-dash");
    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const hasAnime = typeof window.anime !== "undefined" && !reduceMotion;

    // --- Outils de format (français) ---
    // Les heures sont comptées en minutes depuis 18:00, pour qu'une nuit 23:00 → 07:00 soit continue.
    function toNightMinutes(hhmm) {
        const [h, m] = hhmm.split(":").map(Number);
        const total = h * 60 + m;
        return h >= 12 ? total - 18 * 60 : total + 6 * 60;
    }
    const clock = (min) => {
        const t = ((Math.round(min) + 18 * 60) % (24 * 60) + 24 * 60) % (24 * 60);
        return String(Math.floor(t / 60)).padStart(2, "0") + ":" + String(t % 60).padStart(2, "0");
    };
    const hoursText = (hours) => {
        const total = Math.round(hours * 60);
        const h = Math.floor(total / 60), m = total % 60;
        return m ? `${h} h ${String(m).padStart(2, "0")}` : `${h} h`;
    };
    const decimal = new Intl.NumberFormat("fr-CA", { maximumFractionDigits: 1, minimumFractionDigits: 1 });
    const dayShort = new Intl.DateTimeFormat("fr-CA", { weekday: "short", day: "numeric" });
    const dayMonth = new Intl.DateTimeFormat("fr-CA", { day: "numeric", month: "short" });
    const dayLong = new Intl.DateTimeFormat("fr-CA", { weekday: "long", day: "numeric", month: "long" });
    const mean = (xs) => xs.reduce((a, b) => a + b, 0) / xs.length;
    const stdDev = (xs) => { const m = mean(xs); return Math.sqrt(mean(xs.map(x => (x - m) ** 2))); };
    const duration = (n) => (n.wake - n.bed) / 60;

    // --- Indicateurs qui dépendent de la période ---
    function setText(key, text) {
        document.querySelectorAll(`[data-st-kpi="${key}"]`).forEach(el => { el.textContent = text; });
    }
    function updateKpis(nights) {
        setText("duration", hoursText(mean(nights.map(duration))));
        setText("quality", decimal.format(mean(nights.map(n => n.quality))));
        setText("nights", `Sur ${nights.length} nuits`);
        setText("score-avg", Math.round(mean(nights.map(n => n.score))));
        setText("bed-sd", Math.round(stdDev(nights.map(n => n.bed))));
        setText("wake-sd", Math.round(stdDev(nights.map(n => n.wake))));
    }

    if (typeof window.Chart === "undefined") {
        animateOnce();
        return;
    }

    // --- Couleurs : lues dans les variables CSS, relues quand le thème change ---
    function palette() {
        const css = getComputedStyle(dash);
        const v = (name) => css.getPropertyValue(name).trim();
        return {
            bar: v("--st-chart-bar"),
            grid: v("--st-chart-grid"),
            band: v("--st-chart-band"),
            text: v("--st-muted") || "#4a5568",
            ink: getComputedStyle(document.body).color,
            surface: getComputedStyle(dash.querySelector(".st-card")).backgroundColor
        };
    }

    Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
    Chart.defaults.font.size = 12;
    Chart.defaults.maintainAspectRatio = false;
    if (reduceMotion) Chart.defaults.animation = false;

    // Ligne d'objectif (pointillés) + zone des heures visées, dessinées sous les barres
    const goalLines = {
        id: "stGoals",
        beforeDatasetsDraw(chart, _args, opts) {
            const { ctx, chartArea: area, scales: { y } } = chart;
            ctx.save();
            if (opts.band) {
                const top = y.getPixelForValue(opts.band[0]);
                const bottom = y.getPixelForValue(opts.band[1]);
                ctx.fillStyle = opts.color;
                ctx.fillRect(area.left, Math.min(top, bottom), area.width, Math.abs(bottom - top));
            }
            if (opts.line !== undefined) {
                const py = Math.round(y.getPixelForValue(opts.line)) + .5;
                ctx.strokeStyle = opts.color;
                ctx.lineWidth = 1.5;
                ctx.setLineDash([5, 4]);
                ctx.beginPath(); ctx.moveTo(area.left, py); ctx.lineTo(area.right, py); ctx.stroke();
            }
            ctx.restore();
        }
    };

    function baseOptions(c) {
        return {
            interaction: { mode: "index", intersect: false },
            plugins: {
                legend: { display: false },     // une seule série par graphique : le titre la nomme
                tooltip: {
                    backgroundColor: c.surface, titleColor: c.ink, bodyColor: c.ink,
                    borderColor: c.grid, borderWidth: 1, padding: 10, cornerRadius: 8,
                    displayColors: false, titleFont: { weight: "700" }
                }
            },
            scales: {
                x: { grid: { display: false }, border: { display: false },
                     ticks: { color: c.text, maxRotation: 0, autoSkip: true, maxTicksLimit: 8 } },
                y: { grid: { color: c.grid }, border: { display: false }, ticks: { color: c.text } }
            }
        };
    }

    function labels(nights) {
        const fmt = nights.length <= 7 ? dayShort : dayMonth;
        return nights.map(n => fmt.format(n.date));
    }
    const titleFor = (nights) => (items) => {
        const s = dayLong.format(nights[items[0].dataIndex].date);
        return s.charAt(0).toUpperCase() + s.slice(1);
    };

    let charts = {};
    function build(nights) {
        Object.values(charts).forEach(ch => ch.destroy());
        const c = palette();
        const thin = nights.length > 30;

        // 1. Durée : barres + objectif 8 h
        const o1 = baseOptions(c);
        o1.scales.y.min = 0; o1.scales.y.suggestedMax = 10;
        o1.scales.y.ticks.stepSize = 2;
        o1.scales.y.ticks.callback = (v) => v + " h";
        o1.plugins.stGoals = { line: GOAL_HOURS, color: c.text };
        o1.plugins.tooltip.callbacks = { title: titleFor(nights), label: (i) => hoursText(i.raw) + " de sommeil" };
        charts.duration = new Chart(document.getElementById("st-chart-duration"), {
            type: "bar",
            data: { labels: labels(nights), datasets: [{
                data: nights.map(duration),
                backgroundColor: c.bar, hoverBackgroundColor: c.bar,
                borderRadius: { topLeft: 4, topRight: 4 }, borderSkipped: "start",
                maxBarThickness: 36, barPercentage: thin ? .9 : .7, categoryPercentage: thin ? .95 : .8
            }] },
            options: o1, plugins: [goalLines]
        });

        // 2. Score : ligne
        const o2 = baseOptions(c);
        o2.scales.y.min = 0; o2.scales.y.max = 100; o2.scales.y.ticks.stepSize = 25;
        o2.plugins.tooltip.callbacks = { title: titleFor(nights), label: (i) => `Score : ${i.raw}/100` };
        charts.score = new Chart(document.getElementById("st-chart-score"), {
            type: "line",
            data: { labels: labels(nights), datasets: [{
                data: nights.map(n => n.score),
                borderColor: c.bar, borderWidth: 2, tension: .3,
                pointRadius: thin ? 0 : 4, pointHoverRadius: 6,
                pointBackgroundColor: c.bar, pointBorderColor: c.surface, pointBorderWidth: 2,
                fill: false
            }] },
            options: o2
        });

        // 3. Régularité : barres flottantes coucher → lever (la nuit se lit de haut en bas)
        const lo = Math.floor((Math.min(GOAL_BED, ...nights.map(n => n.bed)) - 30) / 120) * 120;
        const hi = Math.ceil((Math.max(GOAL_WAKE, ...nights.map(n => n.wake)) + 30) / 120) * 120;
        const o3 = baseOptions(c);
        Object.assign(o3.scales.y, { reverse: true, min: lo, max: hi });
        o3.scales.y.ticks.stepSize = 120;
        o3.scales.y.ticks.callback = (v) => clock(v);
        o3.plugins.stGoals = { band: [GOAL_BED, GOAL_WAKE], color: c.band };
        o3.plugins.tooltip.callbacks = {
            title: titleFor(nights),
            label: (i) => `Coucher ${clock(i.raw[0])} → lever ${clock(i.raw[1])}`
        };
        charts.routine = new Chart(document.getElementById("st-chart-routine"), {
            type: "bar",
            data: { labels: labels(nights), datasets: [{
                data: nights.map(n => [n.bed, n.wake]),
                backgroundColor: c.bar, hoverBackgroundColor: c.bar,
                borderRadius: 4, borderSkipped: false,
                maxBarThickness: 22, barPercentage: thin ? .9 : .5, categoryPercentage: thin ? .95 : .8
            }] },
            options: o3, plugins: [goalLines]
        });

        writeTables(nights);
    }

    // Tableau caché pour les lecteurs d'écran (les graphiques sont des images)
    function writeTables(nights) {
        const rows = nights.map(n =>
            `<tr><th scope="row">${dayLong.format(n.date)}</th><td>${clock(n.bed)}</td><td>${clock(n.wake)}</td>` +
            `<td>${hoursText(duration(n))}</td><td>${n.quality}/10</td><td>${n.score}/100</td></tr>`).join("");
        // Le <table> est dans une <div> : .visually-hidden ne suffit pas à réduire un tableau
        let box = document.getElementById("st-chart-data");
        if (!box) {
            box = document.createElement("div");
            box.id = "st-chart-data";
            box.className = "visually-hidden";
            dash.appendChild(box);
        }
        box.innerHTML = `<table><caption>Données des graphiques, ${nights.length} dernières nuits</caption>` +
            "<thead><tr><th scope=\"col\">Nuit</th><th scope=\"col\">Coucher</th><th scope=\"col\">Lever</th>" +
            "<th scope=\"col\">Durée</th><th scope=\"col\">Qualité</th><th scope=\"col\">Score</th></tr></thead>" +
            `<tbody>${rows}</tbody></table>`;
    }

    // --- Période ---
    let period = 7;
    const nightsFor = (days) => NIGHTS.slice(-days);
    function render() {
        const nights = nightsFor(period);
        updateKpis(nights);
        build(nights);
    }
    document.querySelectorAll('input[name="st-period"]').forEach(radio =>
        radio.addEventListener("change", () => { period = Number(radio.value); render(); }));

    // Le thème change les couleurs : on redessine (sans animation) quand data-bs-theme change
    new MutationObserver(() => {
        const anim = Chart.defaults.animation;
        Chart.defaults.animation = false;
        build(nightsFor(period));
        Chart.defaults.animation = anim;
    }).observe(root, { attributes: true, attributeFilter: ["data-bs-theme"] });

    render();
    animateOnce();

    // --- Animations anime.js (au chargement seulement) ---
    function animateOnce() {
        if (!hasAnime) return;
        const { animate, stagger } = window.anime;

        animate(dash.querySelectorAll(".st-card"), {
            opacity: { from: 0, to: 1 },
            translateY: { from: 14, to: 0 },
            duration: 550,
            delay: stagger(50),
            ease: "outQuad"
        });

        // Anneau du score : se remplit jusqu'à la valeur
        const ring = dash.querySelector("[data-st-ring]");
        if (ring) {
            const target = Number(ring.dataset.stRing);
            const state = { v: 0 };
            ring.style.strokeDasharray = "0 100";
            animate(state, {
                v: target, duration: 1200, delay: 200, ease: "outCubic",
                onUpdate: () => { ring.style.strokeDasharray = `${state.v} 100`; }
            });
        }

        // Compteurs (score, habitudes, crédits)
        dash.querySelectorAll("[data-st-count]").forEach(el => {
            const end = Number(el.textContent);
            const state = { v: 0 };
            animate(state, {
                v: end, duration: 1100, delay: 200, ease: "outExpo",
                onUpdate: () => { el.textContent = Math.round(state.v); }
            });
        });

        // Jauges des composantes
        animate(dash.querySelectorAll(".st-meter > span"), {
            scaleX: { from: 0, to: 1 },
            duration: 900, delay: stagger(90, { start: 300 }), ease: "outCubic"
        });
    }
})();
