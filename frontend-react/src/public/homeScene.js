// Animation visuelle portée de wwwroot/js/pages/home.js, avec nettoyage pour la navigation React.
export function startHomeScene(root, text, animation) {
    const cleanups=[];
    const cleanup=()=>{ cleanups.reverse().forEach(fn=>fn()); root.querySelectorAll('[data-st-chap]').forEach(el=>{el.style.opacity='';el.style.transform='';}); };
    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const A = !reduceMotion ? animation : null;
    const EASE = "out(4)";
    const clamp01 = v => Math.max(0, Math.min(1, v));
    const home = root.querySelector(".st-home");
    const skyImages = home?.querySelectorAll("[data-st-sky]") ?? [];

    // Même format que la vue : « 22 h 40 » en français, format court de la langue sinon
    const timeFormat = text.lang === "fr" ? null
        : new Intl.DateTimeFormat(text.lang, { hour: "numeric", minute: "2-digit" });
    function clockText(h, m) {
        if (!timeFormat) return m === 0 ? h + " h" : h + " h " + String(m).padStart(2, "0");
        return timeFormat.format(new Date(2000, 0, 1, h, m));
    }

    // La scène se colle sous le header collant : sa hauteur réelle (menu ouvert, zoom, mobile) remplace la valeur par défaut
    const header = document.querySelector(".st-header");
    function measureHeader() {
        if (home && header) home.style.setProperty("--st-header-h", header.offsetHeight + "px");
    }
    if (header && "ResizeObserver" in window) {
        const headerObserver = new ResizeObserver(measureHeader);
        headerObserver.observe(header);
        cleanups.push(() => headerObserver.disconnect());
    }

    /* ---------- 1. La nuit ---------- */
    const night = root.querySelector("[data-st-night]");
    if (night) {
        const skyNight = skyImages[1];
        const skyDawn = skyImages[2];
        const clock = night.querySelector("[data-st-clock]");
        const clockLabel = night.querySelector("[data-st-clock-text]");
        const chapters = [...night.querySelectorAll("[data-st-chap]")];
        // Minutes écoulées depuis 22 h pour chaque chapitre (22:00, 22:40, 23:10, 3:12, 6:55, 7:00)
        const times = [0, 40, 70, 312, 535, 540];
        let anchors = [];

        function measure() {
            measureHeader();
            const top = window.scrollY;
            anchors = chapters.map((ch, i) => {
                if (i === 0) return night.getBoundingClientRect().top + top;
                const r = ch.getBoundingClientRect();
                return r.top + top + r.height / 2 - window.innerHeight / 2;
            });
        }

        function minutesAt(y) {
            if (y <= anchors[0]) return times[0];
            for (let i = 1; i < anchors.length; i++) {
                if (y <= anchors[i]) {
                    const k = (y - anchors[i - 1]) / Math.max(1, anchors[i] - anchors[i - 1]);
                    return times[i - 1] + k * (times[i] - times[i - 1]);
                }
            }
            return times[times.length - 1];
        }

        function format(min) {
            const total = Math.round((22 * 60 + min) / 5) * 5;
            return clockText(Math.floor(total / 60) % 24, total % 60);
        }

        let frame = 0;
        let ticking = false;
        let lastLabel = "";
        function update() {
            ticking = false;
            const t = minutesAt(window.scrollY);
            const pageRange = Math.max(1, document.documentElement.scrollHeight - window.innerHeight);
            const pageProgress = clamp01(window.scrollY / pageRange);
            if (skyNight) skyNight.style.opacity = clamp01((pageProgress - .28) / .28);
            if (skyDawn) skyDawn.style.opacity = clamp01((pageProgress - .68) / .27);
            if (clock) clock.style.setProperty("--p", (t / 540).toFixed(4));
            const label = format(t);
            if (clockLabel && label !== lastLabel) { clockLabel.textContent = label; lastLabel = label; }

            // Le chapitre proche du centre est net, les autres s'estompent
            const mid = window.innerHeight / 2;
            chapters.forEach((ch, i) => {
                const r = ch.getBoundingClientRect();
                if (i === 0) {
                    ch.style.opacity = clamp01(1 + r.top / (window.innerHeight * .7)).toFixed(3);
                    return;
                }
                const d = Math.abs(r.top + r.height / 2 - mid) / window.innerHeight;
                const op = Math.max(.15, 1 - Math.max(0, d - .18) * 2.2);
                ch.style.opacity = op.toFixed(3);
                if (!reduceMotion) ch.style.transform = "translateY(" + ((1 - op) * 18).toFixed(1) + "px)";
            });
        }
        function onScroll() { if (!ticking) { ticking = true; frame = requestAnimationFrame(update); } }

        // Un chapitre qui reçoit le focus clavier (lien, Tab) redevient entièrement visible
        const onFocus = e => {
            const ch = e.target.closest("[data-st-chap]");
            if (ch) { ch.style.opacity = "1"; ch.style.transform = ""; }
        };
        night.addEventListener("focusin", onFocus);

        measure();
        update();
        window.addEventListener("scroll", onScroll, { passive: true });
        const onResize = () => { measure(); update(); };
        window.addEventListener("resize", onResize);
        window.addEventListener("load", onResize);
        cleanups.push(() => { window.removeEventListener("scroll", onScroll); window.removeEventListener("resize", onResize); window.removeEventListener("load", onResize); night.removeEventListener("focusin", onFocus); cancelAnimationFrame(frame); });
    } else {
        measureHeader();
    }

    /* ---------- 2. Journal des 14 nuits ---------- */
    const diary = root.querySelector("[data-st-diary]");
    if (diary) {
        const NS = "http://www.w3.org/2000/svg";
        const grid = diary.querySelector("[data-st-diary-grid]");
        const rows = diary.querySelector("[data-st-diary-rows]");
        grid.replaceChildren(); rows.replaceChildren();
        const L = 52, R = 632, T = 34, ROW = 18;           // zone de tracé
        const start = 21 * 60, span = 12 * 60;               // 21 h -> 9 h
        const x = hhmm => {
            const [h, m] = hhmm.split(":").map(Number);
            let v = h * 60 + m;
            if (v < start) v += 24 * 60;
            return L + (v - start) / span * (R - L);
        };
        const el = (name, attrs) => {
            const n = document.createElementNS(NS, name);
            for (const k in attrs) n.setAttribute(k, attrs[k]);
            return n;
        };

        text.axis.forEach((label, i) => {
            const gx = L + i * (R - L) / (text.axis.length - 1);
            grid.appendChild(el("line", { x1: gx, x2: gx, y1: T - 8, y2: T + text.nights.length * ROW }));
            const t = el("text", { x: gx, y: T - 16, "text-anchor": "middle" });
            t.textContent = label;
            grid.appendChild(t);
        });
        text.nights.forEach(([bed, wake], i) => {
            const y = T + i * ROW + 3;
            const label = el("text", { x: L - 10, y: y + 9, "text-anchor": "end" });
            label.textContent = text.nightLabel.replace("{0}", text.nights.length - i);
            rows.appendChild(label);
            const x1 = x(bed), x2 = x(wake);
            rows.appendChild(el("rect", { x: x1, y, width: x2 - x1, height: 11, rx: 5.5, opacity: i === text.nights.length - 1 ? 1 : .55 }));
        });
        diary.setAttribute("viewBox", "0 0 640 " + (T + text.nights.length * ROW + 6));
    }

    if (!A) return cleanup;
    const { stagger, utils } = A;
    const animate = (...args) => { const item=A.animate(...args); cleanups.push(()=>item.revert()); return item; };
    const createTimeline = (...args) => { const item=A.createTimeline(...args); cleanups.push(()=>item.revert()); return item; };

    /* ---------- 3. Entrées ---------- */
    const intro = root.querySelector(".st-chap--intro");
    if (intro) {
        const lines = intro.querySelectorAll(".st-mask > span");
        const fades = intro.querySelectorAll("[data-st-intro]");
        const sky = root.querySelector('[data-st-sky="dusk"]');
        utils.set(lines, { translateY: "105%" });
        utils.set(fades, { opacity: 0, translateY: 10 });
        if (sky) utils.set(sky, { scale: 1.05 });
        const tl = createTimeline({ defaults: { ease: EASE } });
        if (sky) tl.add(sky, { scale: 1, duration: 400 });
        tl.add(lines, { translateY: "0%", duration: 380, delay: stagger(120) }, sky ? "-=300" : 0)
          .add(fades, { opacity: 1, translateY: 0, duration: 320, delay: stagger(90) }, "-=200");
    }

    function onceVisible(target, fn, threshold = .4) {
        if (!target || !("IntersectionObserver" in window)) { fn(); return; }
        let fired = false;
        const trigger = () => { if (fired) return; fired = true; io.disconnect(); window.removeEventListener("scroll", check); fn(); };
        const check = () => {
            const rect = target.getBoundingClientRect();
            if (rect.top < window.innerHeight * .95 && rect.bottom > 0) trigger();
        };
        const io = new IntersectionObserver(es => {
            if (es.some(e => e.isIntersecting)) trigger();
        }, { threshold });
        io.observe(target);
        window.addEventListener("scroll", check, { passive: true });
        cleanups.push(() => { io.disconnect(); window.removeEventListener("scroll", check); });
        check();
    }

    const score = root.querySelector(".st-chap--score [data-st-count]");
    if (score && "IntersectionObserver" in window) {
        const target = Number(score.dataset.stCount);
        score.textContent = "0";
        onceVisible(score, () => {
            const o = { v: 0 };
            animate(o, { v: target, duration: 400, ease: EASE, onUpdate: () => { score.textContent = Math.round(o.v); } });
            animate(".st-score__parts > div", {
                opacity: { from: 0 }, translateY: { from: 8, to: 0 }, duration: 300, delay: stagger(80, { start: 150 }), ease: EASE
            });
        });
    }

    if (diary && diary.getBoundingClientRect().top > window.innerHeight * .95) {
        const bars = diary.querySelectorAll("[data-st-diary-rows] rect");
        utils.set(bars, { scaleX: 0, transformOrigin: "0% 50%", transformBox: "fill-box" });
        onceVisible(diary, () => animate(bars, { scaleX: 1, duration: 360, delay: stagger(28), ease: EASE }), .05);
    }

 return cleanup;
}
