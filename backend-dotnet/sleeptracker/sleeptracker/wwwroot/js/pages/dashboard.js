// wwwroot/js/pages/dashboard.js — tableau de bord : graphiques Chart.js et mise à jour en direct du dernier score.
// Aucun calcul de score ni de moyenne ici : les valeurs viennent du serveur (#st-dash-data, messages SignalR).
// Tout est optionnel : sans Chart.js, les tableaux « Afficher les données » restent ; sans SignalR, la page reste telle quelle.
(function () {
    const dash = document.querySelector(".st-dash");
    const textBlock = document.getElementById("st-dash-text");
    const dataBlock = document.getElementById("st-dash-data");
    if (!dash || !textBlock || !dataBlock) return;

    let TEXT, DATA;
    try {
        TEXT = JSON.parse(textBlock.textContent);
        DATA = JSON.parse(dataBlock.textContent);
    } catch {
        return;
    }

    const tr = (key, ...args) => TEXT[key].replace(/\{(\d)\}/g, (_, i) => args[Number(i)] ?? "");
    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const asDate = (iso) => new Date(iso + "T00:00:00");
    const dayLong = new Intl.DateTimeFormat(TEXT.locale, { weekday: "long", day: "numeric", month: "long" });
    const dayShort = new Intl.DateTimeFormat(TEXT.locale, { weekday: "short", day: "numeric" });
    const dayMonth = new Intl.DateTimeFormat(TEXT.locale, { day: "numeric", month: "short" });

    // ---------- Dernier score : anneau, décomposition, mise à jour en direct ----------
    const card = dash.querySelector("[data-st-latest]");
    const ring = dash.querySelector("[data-st-ring]");

    function setLatest(score) {
        if (ring) ring.style.strokeDasharray = `${score.totalScore} 100`;
        const parts = { total: score.totalScore, duration: score.durationScore, quality: score.qualityScore, routine: score.routineScore };
        Object.entries(parts).forEach(([part, value]) => {
            dash.querySelectorAll(`[data-st-part="${part}"]`).forEach((el) => { el.textContent = String(value); });
            const meter = dash.querySelector(`[data-st-meter="${part}"]`);
            if (meter) meter.style.setProperty("--st-meter", `${(value / Number(meter.dataset.stMax)) * 100}%`);
        });
    }

    function clearLatest() {
        ring.style.strokeDasharray = "0 100";
        ["total", "duration", "quality", "routine"].forEach((part) => {
            dash.querySelectorAll(`[data-st-part="${part}"]`).forEach((el) => { el.textContent = "—"; });
            const meter = dash.querySelector(`[data-st-meter="${part}"]`);
            if (meter) meter.style.setProperty("--st-meter", "0%");
        });
        dash.querySelectorAll("[data-st-quality-detail]").forEach((el) => { el.hidden = true; });
    }

    document.addEventListener("st:score-updated", (event) => {
        if (!card || !ring || !Array.isArray(event.detail)) return;
        const shown = card.dataset.stDate || "";
        const newest = event.detail
            .filter((s) => s.totalScore !== null && s.totalScore !== undefined)
            .sort((a, b) => (a.date < b.date ? 1 : -1))[0];
        const shownRemoved = event.detail.some((s) => s.date === shown && (s.totalScore === null || s.totalScore === undefined));
        if (shownRemoved && (!newest || newest.date < shown)) {
            // La nuit affichée n'a plus de score (supprimée) : la carte ne garde pas un score qui n'existe plus.
            // La nuit précédente n'est pas connue ici : elle s'affichera au prochain chargement.
            clearLatest();
            return;
        }
        if (!newest || newest.date < shown) return;

        if (newest.date !== shown) {
            // Nouvelle nuit plus récente : le dernier score change de nuit
            card.dataset.stDate = newest.date;
            dash.querySelectorAll(`[data-st-score="total"][data-st-date="${CSS.escape(shown)}"]:not([data-st-score-format])`)
                .forEach((el) => {
                    el.dataset.stDate = newest.date;
                    const max = document.createElement("small");
                    max.textContent = "/100";
                    el.replaceChildren(document.createTextNode(String(newest.totalScore)), max);
                });
            const label = dayLong.format(asDate(newest.date));
            dash.querySelectorAll("[data-st-latest-label]").forEach((el) => { el.textContent = tr("nightOf", label); });
            event.preventDefault();
        }
        // Le message ne porte pas le détail de la qualité (ressentie, efficacité, repos) : il est masqué
        // plutôt qu'affiché périmé, et revient au prochain chargement.
        dash.querySelectorAll("[data-st-quality-detail]").forEach((el) => { el.hidden = true; });
        setLatest(newest);
    });

    // Remplissage de l'anneau à l'arrivée (anime.js facultatif, jamais avec prefers-reduced-motion)
    if (ring && !reduceMotion && typeof window.anime !== "undefined") {
        const target = parseFloat(ring.style.strokeDasharray) || 0;
        const state = { v: 0 };
        ring.style.strokeDasharray = "0 100";
        window.anime.animate(state, {
            v: target, duration: 400, ease: "outCubic",
            onUpdate: () => { ring.style.strokeDasharray = `${state.v} 100`; }
        });
    }

    // ---------- Graphiques ----------
    const nights = Array.isArray(DATA.nights) ? DATA.nights : [];
    if (typeof window.Chart === "undefined" || nights.length === 0) return;

    const minutesPerDay = 24 * 60;
    const clock = (minutes) => {
        const t = ((Math.round(minutes) + DATA.dayStartHour * 60) % minutesPerDay + minutesPerDay) % minutesPerDay;
        return String(Math.floor(t / 60)).padStart(2, "0") + ":" + String(t % 60).padStart(2, "0");
    };
    const hoursText = (minutes) => {
        const total = Math.round(minutes);
        const h = Math.floor(total / 60), m = total % 60;
        return m ? tr("hoursMinutes", h, String(m).padStart(2, "0")) : tr("hours", h);
    };
    const labels = nights.map((n) => (nights.length <= 7 ? dayShort : dayMonth).format(asDate(n.date)));
    const titleFor = (items) => {
        const s = dayLong.format(asDate(nights[items[0].dataIndex].date));
        return s.charAt(0).toUpperCase() + s.slice(1);
    };

    function palette() {
        const css = getComputedStyle(document.documentElement);
        const v = (name) => css.getPropertyValue(name).trim();
        return {
            data: v("--st-data"),
            grid: v("--st-chart-grid"),
            text: v("--st-muted"),
            ink: getComputedStyle(document.body).color,
            surface: getComputedStyle(dash.querySelector(".st-card")).backgroundColor
        };
    }

    // Objectif (ligne pointillée) et zones moyenne ± écart-type, dessinés sous les barres
    const guides = {
        id: "stGuides",
        beforeDatasetsDraw(chart, _args, opts) {
            const { ctx, chartArea: area, scales: { y } } = chart;
            ctx.save();
            (opts.bands || []).forEach(([from, to]) => {
                const top = y.getPixelForValue(from);
                const bottom = y.getPixelForValue(to);
                ctx.globalAlpha = 0.18;
                ctx.fillStyle = opts.color;
                ctx.fillRect(area.left, Math.min(top, bottom), area.width, Math.abs(bottom - top));
            });
            if (opts.line !== undefined) {
                const py = Math.round(y.getPixelForValue(opts.line)) + 0.5;
                ctx.globalAlpha = 1;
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
            maintainAspectRatio: false,
            animation: reduceMotion ? false : { duration: 400 },
            interaction: { mode: "index", intersect: false },
            plugins: {
                legend: { display: false },
                tooltip: {
                    backgroundColor: c.surface, titleColor: c.ink, bodyColor: c.ink,
                    borderColor: c.grid, borderWidth: 1, padding: 10, cornerRadius: 8,
                    displayColors: false, titleFont: { weight: "700" },
                    callbacks: { title: titleFor }
                }
            },
            scales: {
                x: { grid: { display: false }, border: { display: false },
                     ticks: { color: c.text, maxRotation: 0, autoSkip: true, maxTicksLimit: 8 } },
                y: { grid: { color: c.grid }, border: { display: false }, ticks: { color: c.text } }
            }
        };
    }

    const thin = nights.length > 30;
    let charts = [];
    function build() {
        charts.forEach((chart) => chart.destroy());
        charts = [];
        const c = palette();
        Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
        Chart.defaults.font.size = 12;

        const duration = document.getElementById("st-chart-duration");
        if (duration) {
            const o = baseOptions(c);
            o.scales.y.min = 0;
            o.scales.y.suggestedMax = Math.max(600, DATA.target + 60);
            o.scales.y.ticks.stepSize = 120;
            o.scales.y.ticks.callback = (v) => tr("hours", v / 60);
            o.plugins.stGuides = { line: DATA.target, color: c.text };
            o.plugins.tooltip.callbacks.label = (i) => tr("tipDuration", hoursText(i.raw));
            charts.push(new Chart(duration, {
                type: "bar",
                data: { labels, datasets: [{
                    data: nights.map((n) => Math.max(0, n.sleep)),
                    backgroundColor: c.data, hoverBackgroundColor: c.data,
                    borderRadius: { topLeft: 4, topRight: 4 }, borderSkipped: "start",
                    maxBarThickness: 36, barPercentage: thin ? 0.9 : 0.7, categoryPercentage: thin ? 0.95 : 0.8
                }] },
                options: o, plugins: [guides]
            }));
        }

        const score = document.getElementById("st-chart-score");
        if (score) {
            const o = baseOptions(c);
            o.scales.y.min = 0; o.scales.y.max = 100; o.scales.y.ticks.stepSize = 25;
            o.plugins.tooltip.callbacks.label = (i) => tr("tipScore", i.raw);
            charts.push(new Chart(score, {
                type: "line",
                data: { labels, datasets: [{
                    data: nights.map((n) => n.score),
                    spanGaps: true,
                    borderColor: c.data, borderWidth: 2, tension: 0.3,
                    pointRadius: thin ? 0 : 4, pointHoverRadius: 6,
                    pointBackgroundColor: c.data, pointBorderColor: c.surface, pointBorderWidth: 2
                }] },
                options: o
            }));
        }

        const routine = document.getElementById("st-chart-routine");
        if (routine) {
            const beds = nights.map((n) => n.bed), wakes = nights.map((n) => n.wake);
            const bands = [[DATA.bedMean - DATA.bedSd, DATA.bedMean + DATA.bedSd], [DATA.wakeMean - DATA.wakeSd, DATA.wakeMean + DATA.wakeSd]];
            // Bornes sur toutes les heures et les deux zones : un coucher avant 18 h ou un lever après 18 h reste visible
            const all = [...beds, ...wakes, ...bands.flat()];
            const lo = Math.floor((Math.min(...all) - 30) / 120) * 120;
            const hi = Math.ceil((Math.max(...all) + 30) / 120) * 120;
            const o = baseOptions(c);
            Object.assign(o.scales.y, { reverse: true, min: lo, max: hi });
            o.scales.y.ticks.stepSize = 120;
            o.scales.y.ticks.callback = (v) => clock(v);
            o.plugins.stGuides = { bands, color: c.data };
            o.plugins.tooltip.callbacks.label = (i) => tr("tipRoutine", clock(i.raw[0]), clock(i.raw[1]));
            charts.push(new Chart(routine, {
                type: "bar",
                data: { labels, datasets: [{
                    data: nights.map((n) => [n.bed, n.wake]),
                    backgroundColor: c.data, hoverBackgroundColor: c.data,
                    borderRadius: 4, borderSkipped: false,
                    maxBarThickness: 22, barPercentage: thin ? 0.9 : 0.5, categoryPercentage: thin ? 0.95 : 0.8
                }] },
                options: o, plugins: [guides]
            }));
        }
    }

    build();
    // Changement de thème clair / sombre : couleurs relues dans les tokens
    new MutationObserver(build).observe(document.documentElement, { attributes: true, attributeFilter: ["data-bs-theme"] });
})();
