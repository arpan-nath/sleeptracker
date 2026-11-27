// documentation/templates/home-variantes/a-veille/a-veille.js — variante A « Veille »
// 1. Graphique de tendances (fonctionne sans anime.js).
// 2. Mise en route des instruments du hero + remplissage des barres au défilement (anime.js v4, optionnel).
// Avec « réduire les animations » ou sans anime.js, tout reste affiché dans son état final.
(function () {
    "use strict";

    const text = JSON.parse(document.getElementById("st-veille-text").textContent);

    /* ---------- 1. Tendances : données d'exemple déterministes ---------- */
    const scores = (function () {
        const out = [];
        for (let i = 0; i < 90; i++) {
            // pseudo-aléatoire stable (pas de Math.random : mêmes données à chaque chargement)
            const r = Math.sin((i + 1) * 12.9898) * 43758.5453;
            const noise = (r - Math.floor(r)) - .5;
            const trend = 60 + i * .16;            // lente progression : ~60 -> ~74
            out.push(Math.round(Math.max(40, Math.min(95, trend + noise * 16))));
        }
        return out;
    })();

    const chart = document.querySelector("[data-st-chart]");
    const linePath = document.querySelector("[data-st-line-path]");
    const areaPath = document.querySelector("[data-st-area]");
    const status = document.querySelector("[data-st-trend-status]");
    const tableBox = document.querySelector("[data-st-table]");

    function pathFor(values) {
        const w = 600, top = 40, bottom = 200; // 100 -> y 40, 0 -> y 200 (lignes de la grille)
        const step = w / (values.length - 1);
        const pts = values.map((v, i) => [i * step, bottom - (v / 100) * (bottom - top)]);
        const line = pts.map((p, i) => (i ? "L" : "M") + p[0].toFixed(1) + " " + p[1].toFixed(1)).join(" ");
        return { line, area: line + " L600 " + bottom + " L0 " + bottom + " Z" };
    }

    function render(period) {
        const values = scores.slice(-period);
        const p = pathFor(values);
        linePath.setAttribute("d", p.line);
        areaPath.setAttribute("d", p.area);
        const avg = Math.round(values.reduce((a, b) => a + b, 0) / values.length);
        status.innerHTML = text.statusTemplate.replace("{n}", period).replace("{avg}", avg);

        // Tableau accessible (dans <details>)
        const rows = values.map((v, i) => "<tr><td>" + text.dayLabel.replace("{n}", values.length - i) + "</td><td>" + v + "</td></tr>").join("");
        tableBox.innerHTML = '<table class="table table-sm"><thead><tr><th scope="col">' + text.tableDay +
            '</th><th scope="col">' + text.tableScore + "</th></tr></thead><tbody>" + rows + "</tbody></table>";
        return linePath;
    }

    if (chart) {
        render(30);
        document.querySelectorAll('[data-st-period] input').forEach(input => {
            input.addEventListener("change", () => {
                const path = render(Number(input.value));
                if (canAnimate) drawLine(path);
            });
        });
    }

    /* ---------- 2. Animations ---------- */
    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const canAnimate = typeof window.anime !== "undefined" && !reduceMotion;
    if (!canAnimate) return;

    const { animate, createTimeline, stagger, utils } = window.anime;
    const EASE = "out(4)";

    function drawLine(path) {
        const len = path.getTotalLength();
        utils.set(path, { strokeDasharray: len, strokeDashoffset: len });
        animate(path, { strokeDashoffset: 0, duration: 400, ease: EASE });
    }

    function countUp(el, to) {
        const counter = { v: 0 };
        animate(counter, {
            v: to, duration: 400, ease: EASE,
            onUpdate: () => { el.textContent = Math.round(counter.v); }
        });
    }

    function barTargets(scope, selector) {
        return [...scope.querySelectorAll(selector)].map(el => ({
            el, v: parseFloat(getComputedStyle(el).getPropertyValue("--v")) || 0
        }));
    }

    /* Hero : l'image s'éclaire, le titre se dévoile, puis chaque instrument se met en route */
    const hero = document.querySelector(".st-vhero");
    if (hero) {
        const img = hero.querySelector("[data-st-hero-img]");
        const lines = hero.querySelectorAll("[data-st-line] > span");
        const panels = hero.querySelectorAll("[data-st-panel]");
        const fades = hero.querySelectorAll("[data-st-fade]");
        const bars = barTargets(hero, ".st-meter__bar");
        const dots = hero.querySelectorAll("[data-st-dots] circle");

        utils.set(img, { opacity: 0, filter: "blur(14px)", scale: 1.04 });
        utils.set(lines, { translateY: "105%" });
        utils.set(panels, { clipPath: "inset(0 0 100% 0 round 14px)", opacity: 0 });
        utils.set(fades, { opacity: 0, translateY: 8 });
        bars.forEach(b => utils.set(b.el, { scaleX: 0 }));
        utils.set(dots, { scale: 0 });

        const tl = createTimeline({ defaults: { ease: EASE, duration: 380 } });
        tl.add(img, { opacity: 1, filter: "blur(0px)", scale: 1, duration: 400 })
          .add(lines, { translateY: "0%", delay: stagger(110) }, "-=250")
          .add(panels, { clipPath: "inset(0 0 0% 0 round 14px)", opacity: 1, delay: stagger(130) }, "-=200")
          .add(fades, { opacity: 1, translateY: 0, delay: stagger(80) }, "-=300")
          .call(() => {
              bars.forEach((b, i) => animate(b.el, { scaleX: b.v, duration: 400, delay: i * 70, ease: EASE }));
              hero.querySelectorAll("[data-st-count]").forEach(el => countUp(el, Number(el.dataset.stCount)));
          }, "-=500")
          .add(dots, { scale: 1, duration: 260, delay: stagger(22) }, "-=420");
    }

    /* Le calcul : les entrées s'allument, puis les barres se remplissent et le total se compte */
    function onceVisible(el, fn, threshold) {
        if (!el || !("IntersectionObserver" in window)) return;
        const io = new IntersectionObserver(entries => {
            if (entries.some(e => e.isIntersecting)) { io.disconnect(); fn(); }
        }, { threshold: threshold || .35 });
        io.observe(el);
    }

    const calc = document.querySelector("[data-st-calc]");
    if (calc && calc.getBoundingClientRect().top > window.innerHeight) {
        const rows = calc.querySelectorAll(".st-readout > div");
        const bars = barTargets(calc, ".st-rule__bar");
        utils.set(rows, { opacity: .35 });
        bars.forEach(b => utils.set(b.el, { scaleX: 0 }));
        onceVisible(calc, () => {
            animate(rows, { opacity: 1, duration: 240, delay: stagger(70), ease: EASE });
            bars.forEach((b, i) => animate(b.el, { scaleX: b.v, duration: 400, delay: 420 + i * 120, ease: EASE }));
            setTimeout(() => calc.querySelectorAll("[data-st-count]").forEach(el => countUp(el, Number(el.dataset.stCount))), 720);
        });
    }

    /* Habitudes : la liste apparaît comme une liste (décalage court) */
    const habits = document.querySelector("[data-st-habits]");
    if (habits && habits.getBoundingClientRect().top > window.innerHeight) {
        const items = habits.children;
        utils.set(items, { opacity: 0, translateY: 10 });
        onceVisible(habits, () => animate(items, { opacity: 1, translateY: 0, duration: 320, delay: stagger(50), ease: EASE }), .3);
    }

    /* Tendances : la courbe se trace à l'arrivée */
    if (linePath && chart.getBoundingClientRect().top > window.innerHeight) {
        utils.set(linePath, { opacity: 0 });
        onceVisible(chart, () => { utils.set(linePath, { opacity: 1 }); drawLine(linePath); }, .4);
    }
})();
