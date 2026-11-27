// documentation/templates/home-variantes/b-lucide/b-lucide.js — variante B « Lucide »
// 1. « Une nuit en quatre temps » : onglets accessibles (fonctionnent sans anime.js).
// 2. Titre qui s'écrit, tuiles qui se dévoilent, résumé IA mot à mot (anime.js v4, optionnel).
// Avec « réduire les animations » : pas de défilement automatique ni d'animation, tout reste lisible.
(function () {
    "use strict";

    const text = JSON.parse(document.getElementById("st-lucide-text").textContent);
    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const A = (typeof window.anime !== "undefined" && !reduceMotion) ? window.anime : null;
    const EASE = "out(4)";

    /* ---------- 1. Onglets « Une nuit en quatre temps » ---------- */
    const steps = document.querySelector("[data-st-steps]");
    if (steps) {
        const panels = [...steps.querySelectorAll("[data-st-step]")];
        const track = steps.querySelector("[data-st-track]");
        const ring = steps.querySelector("[data-st-ring]");
        const fill = steps.querySelector("[data-st-fill]");
        const arrows = steps.querySelector("[data-st-arrows]");
        let current = 0;
        let timer = null;
        let userTookOver = false;

        track.setAttribute("role", "tablist");
        track.setAttribute("aria-label", text.tablistLabel);
        const tabs = panels.map((panel, i) => {
            const name = panel.querySelector(".st-step__title").textContent.trim();
            const btn = document.createElement("button");
            btn.type = "button";
            btn.className = "st-steps__tab";
            btn.id = "st-tab-" + (i + 1);
            btn.setAttribute("role", "tab");
            btn.setAttribute("aria-controls", panel.id);
            btn.innerHTML = '<span class="st-steps__dot" aria-hidden="true"></span><span>' + name + "</span>";
            track.appendChild(btn);
            panel.setAttribute("role", "tabpanel");
            panel.setAttribute("aria-labelledby", btn.id);
            panel.tabIndex = 0;
            return btn;
        });

        function placeRing() {
            const tab = tabs[current];
            const dot = tab.querySelector(".st-steps__dot");
            const x = tab.offsetLeft + dot.offsetLeft;
            ring.style.transform = "translateX(" + x + "px)";
            fill.style.transform = "scaleX(" + (current / (tabs.length - 1)) + ")";
        }

        function show(i, focus) {
            const prev = current;
            current = (i + tabs.length) % tabs.length;
            tabs.forEach((t, k) => {
                const on = k === current;
                t.setAttribute("aria-selected", on ? "true" : "false");
                t.tabIndex = on ? 0 : -1;
                panels[k].hidden = !on;
            });
            if (focus) tabs[current].focus();
            placeRing();
            if (A && prev !== current) {
                A.animate(panels[current].children, {
                    opacity: { from: 0 }, filter: { from: "blur(6px)", to: "blur(0px)" }, translateY: { from: 8, to: 0 },
                    duration: 320, delay: A.stagger(50), ease: EASE
                });
            }
        }

        function takeOver() { userTookOver = true; stop(); }
        tabs.forEach((t, i) => {
            t.addEventListener("click", () => { takeOver(); show(i); });
            t.addEventListener("keydown", e => {
                const map = { ArrowRight: current + 1, ArrowLeft: current - 1, Home: 0, End: tabs.length - 1 };
                if (e.key in map) { e.preventDefault(); takeOver(); show(map[e.key], true); }
            });
        });
        steps.querySelector("[data-st-prev]").addEventListener("click", () => { takeOver(); show(current - 1); });
        steps.querySelector("[data-st-next]").addEventListener("click", () => { takeOver(); show(current + 1); });

        // Défilement automatique : seulement si la section est visible, jamais avec « réduire les animations »
        function start() { if (!reduceMotion && !userTookOver && !timer) timer = setInterval(() => show(current + 1), 5000); }
        function stop() { clearInterval(timer); timer = null; }
        steps.addEventListener("mouseenter", stop);
        steps.addEventListener("mouseleave", start);
        steps.addEventListener("focusin", stop);
        if ("IntersectionObserver" in window) {
            new IntersectionObserver(entries => entries.forEach(e => (e.isIntersecting ? start() : stop())), { threshold: .5 }).observe(steps);
        }

        steps.classList.add("is-tabs");
        track.hidden = false;
        arrows.hidden = false;
        show(0);
        window.addEventListener("resize", placeRing);
    }

    if (!A) return;
    const { animate, createTimeline, stagger, utils } = A;

    /* ---------- 2a. Titre qui s'écrit ---------- */
    const title = document.querySelector("[data-st-type]");
    const heroImg = document.querySelector("[data-st-hero-img]");
    const heroFades = document.querySelectorAll(".st-lhero [data-st-fade]");
    if (title) {
        title.setAttribute("aria-label", title.textContent.replace(/\s+/g, " ").trim());
        const walker = document.createTreeWalker(title, NodeFilter.SHOW_TEXT);
        const nodes = [];
        while (walker.nextNode()) nodes.push(walker.currentNode);
        nodes.forEach(node => {
            const frag = document.createDocumentFragment();
            node.textContent.split(/(\s+)/).forEach(part => {
                if (!part) return;
                if (/^\s+$/.test(part)) { frag.appendChild(document.createTextNode(" ")); return; }
                const word = document.createElement("span");
                word.className = "st-type-word";
                word.setAttribute("aria-hidden", "true");
                word.style.display = "inline-block";
                word.style.whiteSpace = "nowrap";
                [...part].forEach(ch => {
                    const c = document.createElement("span");
                    c.className = "st-type-char";
                    c.style.display = "inline-block";
                    c.textContent = ch;
                    word.appendChild(c);
                });
                frag.appendChild(word);
            });
            node.replaceWith(frag);
        });

        const chars = title.querySelectorAll(".st-type-char");
        utils.set(chars, { opacity: 0, filter: "blur(8px)", translateY: "0.25em" });
        utils.set(heroFades, { opacity: 0, translateY: 10 });
        utils.set(heroImg, { scale: 1.06 });

        createTimeline({ defaults: { ease: EASE } })
            .add(heroImg, { scale: 1, duration: 400 })
            .add(chars, { opacity: 1, filter: "blur(0px)", translateY: "0em", duration: 300, delay: stagger(16) }, "-=300")
            .add(heroFades, { opacity: 1, translateY: 0, duration: 320, delay: stagger(90) }, "-=350");
    }

    /* ---------- 2b. Tuiles qui se dévoilent ---------- */
    const tiles = [...document.querySelectorAll("[data-st-tile]")].filter(t => t.getBoundingClientRect().top > window.innerHeight);
    if (tiles.length && "IntersectionObserver" in window) {
        utils.set(tiles, { clipPath: "inset(14% 0% 0% 0% round 22px)", opacity: 0 });
        const io = new IntersectionObserver(entries => {
            const batch = entries.filter(e => e.isIntersecting).map(e => e.target);
            if (!batch.length) return;
            batch.forEach(t => io.unobserve(t));
            animate(batch, {
                clipPath: "inset(0% 0% 0% 0% round 22px)", opacity: 1,
                duration: 400, delay: stagger(70), ease: EASE,
                onComplete: () => batch.forEach(t => { t.style.clipPath = ""; })
            });
            batch.forEach(tileDetails);
        }, { rootMargin: "0px 0px -10% 0px" });
        tiles.forEach(t => io.observe(t));
    }

    function tileDetails(tile) {
        const bars = tile.querySelectorAll("[data-st-bars] span");
        if (bars.length) animate(bars, { scaleY: { from: 0, to: 1 }, duration: 360, delay: stagger(25, { start: 150 }), ease: EASE });

        tile.querySelectorAll("[data-st-count]").forEach(el => {
            const o = { v: 0 }, to = Number(el.dataset.stCount);
            animate(o, { v: to, duration: 400, delay: 150, ease: EASE, onUpdate: () => { el.textContent = Math.round(o.v); } });
        });

        const ai = tile.querySelector("[data-st-ai]");
        if (ai) {
            const words = ai.textContent.trim().split(/[ \t\n]+/);
            ai.setAttribute("aria-label", ai.textContent.replace(/\s+/g, " ").trim());
            ai.innerHTML = words.map(w => '<span aria-hidden="true" style="display:inline-block">' + w + "</span>").join(" ");
            animate(ai.children, { opacity: { from: 0 }, filter: { from: "blur(4px)", to: "blur(0px)" }, duration: 260, delay: stagger(28, { start: 250 }), ease: EASE });
        }

        const dot = tile.querySelector(".st-live__dot");
        if (dot) animate(dot, { scale: [1, 1.8, 1], duration: 400, delay: 300, ease: "inOut(2)" });
    }
})();
