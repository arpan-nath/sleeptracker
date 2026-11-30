// wwwroot/js/pages/dashboard.js — tableau de bord : graphiques Chart.js et mise à jour en direct (issue #66).
// Aucun calcul de score ni de moyenne ici : les valeurs viennent du serveur (#st-dash-data, page rendue par Razor).
// Quand un score est recalculé (SignalR, évènement « st:score-updated » de score-live.js), la page est relue pour la
// période affichée et tout le tableau de bord est remplacé : indicateurs, dernier score, graphiques, tableaux de données,
// historique et état vide restent cohérents entre eux, sans rechargement.
// Tout est optionnel : sans Chart.js, les tableaux « Afficher les données » restent ; sans SignalR, la page reste telle quelle.
(function () {
    let dash = document.querySelector("[data-st-dash]");
    if (!dash || !document.getElementById("st-dash-text")) return;
    // Rendu serveur du contenu affiché, relevé avant toute modification (graphiques, animations) : une relecture
    // identique (ex. habitudes notées sans nuit) ne remplace rien et n'annonce rien
    let renderedHtml = dash.innerHTML;

    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const asDate = (iso) => new Date(iso + "T00:00:00");

    function readJson(root, id) {
        const block = root.querySelector("#" + id);
        if (!block) return null;
        try {
            return JSON.parse(block.textContent);
        } catch {
            return null;
        }
    }

    // ---------- Chart.js : chargé par la page s'il y a des nuits, sinon à la première nuit reçue en direct ----------
    let chartLoading = null;
    function ensureChart(src) {
        if (typeof window.Chart !== "undefined") return Promise.resolve(true);
        if (!src) return Promise.resolve(false);
        if (!chartLoading) {
            chartLoading = new Promise((resolve) => {
                const script = document.createElement("script");
                script.src = src;
                script.crossOrigin = "anonymous";
                script.onload = () => resolve(true);
                script.onerror = () => { chartLoading = null; resolve(false); };
                document.head.appendChild(script);
            });
        }
        return chartLoading;
    }

    // ---------- Une instance du tableau de bord (remplacée à chaque mise à jour) ----------
    let charts = [];
    let rebuild = () => {};

    function destroyCharts() {
        charts.forEach((chart) => chart.destroy());
        charts = [];
    }

    function init(root, first) {
        const TEXT = readJson(root, "st-dash-text");
        const DATA = readJson(root, "st-dash-data");
        rebuild = () => {};
        if (!TEXT || !DATA) return;

        const tr = (key, ...args) => TEXT[key].replace(/\{(\d)\}/g, (_, i) => args[Number(i)] ?? "");
        const dayLong = new Intl.DateTimeFormat(TEXT.locale, { weekday: "long", day: "numeric", month: "long" });
        const dayShort = new Intl.DateTimeFormat(TEXT.locale, { weekday: "short", day: "numeric" });
        const dayMonth = new Intl.DateTimeFormat(TEXT.locale, { day: "numeric", month: "short" });

        // Remplissage de l'anneau au premier affichage seulement (anime.js facultatif, jamais avec prefers-reduced-motion)
        const ring = root.querySelector("[data-st-ring]");
        if (first && ring && !reduceMotion && typeof window.anime !== "undefined") {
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
        if (nights.length === 0 || !root.querySelector("canvas")) return;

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
                surface: getComputedStyle(root.querySelector(".st-card")).backgroundColor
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

        // Pas d'animation des graphiques lors d'une mise à jour en direct : seules les valeurs changent
        const animate = first && !reduceMotion;
        function baseOptions(c) {
            return {
                maintainAspectRatio: false,
                animation: animate ? { duration: 400 } : false,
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
        function build() {
            destroyCharts();
            if (typeof window.Chart === "undefined" || !root.isConnected) return;
            const c = palette();
            Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
            Chart.defaults.font.size = 12;

            const duration = root.querySelector("#st-chart-duration");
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

            const score = root.querySelector("#st-chart-score");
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

            const routine = root.querySelector("#st-chart-routine");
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

        rebuild = build;
        if (typeof window.Chart !== "undefined") build();
        else ensureChart(TEXT.chartJs).then((ok) => { if (ok && rebuild === build) build(); });
    }

    // ---------- Mise à jour en direct ----------
    const FOCUSABLE = "a[href], button, summary, input, select, textarea, [tabindex]";

    // Repère l'élément qui a le focus pour le retrouver dans la nouvelle version. Les nuits changent de rang quand une
    // nuit est ajoutée, et plusieurs liens peuvent mener à la même adresse (« Enregistrer une nuit » et « Voir tout
    // l'historique » vers /Tracking) : on cherche donc d'abord dans la même section (carte, ou haut de page hors carte),
    // par identifiant, puis par adresse et rang parmi les liens de même adresse, sinon par rang dans la section.
    // Un élément qui change de section selon l'état (« Enregistrer une nuit » : en-tête avec nuits, état vide sinon)
    // porte un crochet data-st-focus commun, cherché en premier dans toute la page.
    const sectionOf = (el) => el.closest("[aria-labelledby]");

    function inSection(root, key) {
        const all = [...root.querySelectorAll(FOCUSABLE)];
        return key
            ? all.filter((el) => sectionOf(el)?.getAttribute("aria-labelledby") === key)
            : all.filter((el) => !sectionOf(el) || !root.contains(sectionOf(el)));
    }

    function focusMarker(root) {
        const active = document.activeElement;
        if (!active || active === document.body || !root.contains(active)) return null;
        const key = sectionOf(active)?.getAttribute("aria-labelledby") || null;
        const list = inSection(root, key);
        const href = active.getAttribute("href");
        const sameHref = list.filter((el) => el.tagName === active.tagName && el.getAttribute("href") === href);
        return {
            hook: active.dataset.stFocus || null, id: active.id || null, href, tag: active.tagName, key,
            index: list.indexOf(active), hrefRank: sameHref.indexOf(active)
        };
    }

    function findFocusTarget(root, marker) {
        if (marker.hook) {
            const byHook = root.querySelector(`[data-st-focus="${CSS.escape(marker.hook)}"]`);
            if (byHook) return byHook;
        }
        if (marker.id) {
            const byId = root.querySelector("#" + CSS.escape(marker.id));
            if (byId) return byId;
        }
        const list = inSection(root, marker.key);
        if (marker.href !== null) {
            const sameHref = list.filter((el) => el.tagName === marker.tag && el.getAttribute("href") === marker.href);
            if (sameHref.length > 0) return sameHref[Math.min(marker.hrefRank, sameHref.length - 1)];
        } else {
            const candidate = list[marker.index];
            if (candidate && candidate.tagName === marker.tag) return candidate;
        }
        // L'élément a disparu (ex. nuit supprimée dans un autre onglet) : son voisin dans la même section, au même rang
        return list.length > 0 ? list[Math.min(marker.index, list.length - 1)] : null;
    }

    // Le focus restauré doit rester visible : ni hors de l'écran, ni sous le header collant
    function reveal(el) {
        const header = document.querySelector("[data-st-header]");
        const top = header && getComputedStyle(header).position === "sticky" ? header.getBoundingClientRect().bottom : 0;
        const margin = 16;
        const box = el.getBoundingClientRect();
        if (box.top < top + margin) window.scrollBy({ top: box.top - top - margin });
        else if (box.bottom > window.innerHeight - margin) window.scrollBy({ top: box.bottom - window.innerHeight + margin });
    }

    function restoreFocus(root, marker) {
        if (!marker) return;
        const target = findFocusTarget(root, marker);
        if (target) {
            target.focus({ preventScroll: true });
            // Le contenu au-dessus a pu grandir ou rétrécir (graphiques ajoutés, ligne retirée d'un tableau)
            reveal(target);
            return;
        }
        // Section disparue (ex. retour à l'état vide) : le focus revient au titre, rendu visible, plutôt que sur <body>
        const title = root.querySelector("h1");
        if (!title) return;
        title.setAttribute("tabindex", "-1");
        title.focus({ preventScroll: true });
        reveal(title);
    }

    // Les tableaux « Afficher les données » ouverts restent ouverts (repérés par le titre de leur carte)
    function openDetails(root) {
        return [...root.querySelectorAll("details[open]")]
            .map((d) => d.closest("[aria-labelledby]")?.getAttribute("aria-labelledby"))
            .filter(Boolean);
    }

    function reopenDetails(root, keys) {
        keys.forEach((key) => {
            const details = root.querySelector(`[aria-labelledby="${CSS.escape(key)}"] details`);
            if (details) details.open = true;
        });
    }

    // « Score mis à jour à HH:MM », écrit seulement après le remplacement réussi du contenu (score-live.js n'annonce
    // rien quand la page se redessine elle-même) :
    // - texte visible dans la carte du dernier score ([data-st-score-updated], dans le contenu remplacé) ;
    // - annonce dans la région role="status" masquée de _ScoreLive ([data-st-score-live]), placée hors de [data-st-dash] :
    //   elle reste connectée et accessible pendant le remplacement, dans les deux états (avec nuits ou vide).
    // Heure du message : celle du dernier score reçu avant le traitement de la réponse. Une relecture lancée pour un
    // premier événement peut déjà contenir le changement suivant : c'est alors l'heure du suivant qui est affichée.
    function messageFor(root) {
        const text = readJson(root, "st-dash-text");
        if (!text || latestAt === null) return null;
        const time = new Intl.DateTimeFormat(text.locale, { hour: "2-digit", minute: "2-digit" }).format(latestAt);
        return text.updatedAt.replace("{0}", time);
    }

    // Texte visible, écrit avant de restaurer le focus : il ajoute une ligne au-dessus des cartes suivantes
    function showMessage(root, message) {
        root.querySelectorAll("[data-st-score-updated]").forEach((el) => { el.textContent = message; });
    }

    function announceLive(message) {
        const live = document.querySelector("[data-st-score-live]");
        if (!live || dash.contains(live)) return;
        // Vider puis remplir : un même texte répété est annoncé à nouveau
        live.textContent = "";
        window.setTimeout(() => { live.textContent = message; }, 50);
    }

    // Au-delà de ce délai, une relecture bloquée est abandonnée : la mise à jour en attente peut alors passer
    const REFRESH_TIMEOUT_MS = 10000;
    let loading = false;
    let pending = false;
    let timer = 0;
    let latestAt = null;      // heure du dernier score reçu (Date)
    let shownMessage = null;  // dernier message affiché et annoncé depuis le chargement

    async function refresh() {
        if (loading) { pending = true; return; }
        loading = true;
        const controller = new AbortController();
        const timeout = window.setTimeout(() => controller.abort(), REFRESH_TIMEOUT_MS);
        try {
            const url = window.location.href.split("#")[0];
            // Le délai couvre la requête et la lecture du corps (même signal)
            const response = await fetch(url, {
                credentials: "same-origin", cache: "no-store", headers: { Accept: "text/html" }, signal: controller.signal
            });
            // Session expirée ou erreur : rien n'est modifié ni annoncé, les valeurs affichées restent cohérentes entre elles
            if (!response.ok || new URL(response.url).pathname !== window.location.pathname) return;
            const page = new DOMParser().parseFromString(await response.text(), "text/html");
            const next = page.querySelector("[data-st-dash]");
            if (!next || !next.querySelector("#st-dash-text")) return;
            // Autre compte connecté entre-temps dans un autre onglet (même cookie) : ses données ne s'affichent pas sous
            // l'en-tête du compte affiché
            if (next.dataset.stDashUser !== dash.dataset.stDashUser) return;
            // Langue changée dans un autre onglet (cookie de culture) : un remplacement partiel mélangerait deux langues
            // (contenu dans la nouvelle, en-tête, pied de page et html[lang] dans l'ancienne). La page reste telle quelle
            // et sera cohérente au prochain chargement.
            if (page.documentElement.lang !== document.documentElement.lang) return;
            if (next.innerHTML === renderedHtml) {
                // Contenu inchangé. Si une relecture précédente a déjà affiché ce changement avec l'heure d'un événement
                // plus ancien, l'heure est corrigée ; sinon (ex. habitudes notées sans nuit), rien n'est annoncé.
                const corrected = messageFor(dash);
                if (shownMessage !== null && corrected && corrected !== shownMessage) {
                    shownMessage = corrected;
                    showMessage(dash, corrected);
                    announceLive(corrected);
                }
                return;
            }
            renderedHtml = next.innerHTML;

            const marker = focusMarker(dash);
            const opened = openDetails(dash);
            destroyCharts();
            dash.replaceWith(next);
            dash = next;
            reopenDetails(dash, opened);
            init(dash, false);
            const message = messageFor(dash);
            if (message) showMessage(dash, message);
            restoreFocus(dash, marker);
            if (message) {
                shownMessage = message;
                announceLive(message);
            }
        } catch {
            /* réseau indisponible : la page garde les valeurs affichées */
        } finally {
            window.clearTimeout(timeout);
            loading = false;
            if (pending) {
                pending = false;
                refresh();
            }
        }
    }

    document.addEventListener("st:score-updated", (event) => {
        if (!Array.isArray(event.detail) || event.detail.length === 0) return;
        // La page se met à jour elle-même : score-live.js ne modifie alors rien et n'annonce rien
        event.preventDefault();
        const at = new Date(event.detail[event.detail.length - 1].calculatedAt);
        if (!Number.isNaN(at.getTime()) && (latestAt === null || at > latestAt)) latestAt = at;
        // Plusieurs messages rapprochés (ex. modification d'une nuit puis de ses habitudes) : une seule relecture
        window.clearTimeout(timer);
        timer = window.setTimeout(refresh, 150);
    });

    init(dash, true);
    // Changement de thème clair / sombre : couleurs relues dans les tokens
    new MutationObserver(() => rebuild()).observe(document.documentElement, { attributes: true, attributeFilter: ["data-bs-theme"] });
})();
