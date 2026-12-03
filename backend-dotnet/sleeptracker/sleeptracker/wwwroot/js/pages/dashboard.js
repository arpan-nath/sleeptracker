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
    window.stTablePagination?.init(dash);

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
    let showHabitScore = true;

    function destroyCharts() {
        charts.forEach((chart) => chart.destroy());
        charts = [];
    }

    // Les détails restent utilisables avec leur résumé natif sans JavaScript.
    function initChartTables(root) {
        for (const pair of root.querySelectorAll("[data-st-chart-pair]")) {
            for (const toggle of pair.querySelectorAll("[data-st-chart-table-toggle]")) {
                const table = pair.querySelector("#" + CSS.escape(toggle.getAttribute("aria-controls")));
                const sync = () => toggle.setAttribute("aria-expanded", String(table.open));
                sync();
                toggle.addEventListener("click", () => {
                    table.open = !table.open;
                    sync();
                });
            }
            pair.classList.add("st-chart-pair--enhanced");
        }
    }

    function init(root, first) {
        initChartTables(root);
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
                habits: v("--bs-link-color"),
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
        const habitToggle = root.querySelector("[data-st-habit-toggle]");
        const score = root.querySelector("#st-chart-score");
        habitToggle?.addEventListener("change", () => {
            showHabitScore = habitToggle.checked;
            const chart = Chart.getChart(score);
            chart.setDatasetVisibility(1, showHabitScore);
            chart.update("none");
        });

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

            if (score) {
                const points = DATA.scoreTrend;
                const o = baseOptions(c);
                o.scales.y.min = 0; o.scales.y.max = 100; o.scales.y.ticks.stepSize = 25;
                o.plugins.tooltip.callbacks.title = (items) => tr("tipWakeDate", dayLong.format(asDate(points[items[0].dataIndex].date)));
                o.plugins.tooltip.callbacks.label = (i) => i.datasetIndex === 0
                    ? tr("tipSleepScore", i.raw)
                    : tr("tipHabitScore", dayLong.format(asDate(points[i.dataIndex].habitDate)), i.raw);
                const line = {
                    spanGaps: false, borderWidth: 2, tension: 0.25,
                    pointRadius: points.length > 30 ? 2 : 4, pointHoverRadius: 6,
                    pointBorderColor: c.surface, pointBorderWidth: 1
                };
                const datasets = [{
                    ...line, data: points.map((n) => n.score),
                    borderColor: c.data, pointBackgroundColor: c.data
                }];
                if (habitToggle) {
                    datasets.push({
                        ...line, data: points.map((n) => n.habitScore), hidden: !showHabitScore,
                        borderColor: c.habits, pointBackgroundColor: c.habits, borderDash: [5, 4],
                        pointStyle: "rectRot"
                    });
                    habitToggle.checked = showHabitScore;
                    habitToggle.closest("[data-st-habit-series]").hidden = false;
                }
                charts.push(new Chart(score, {
                    type: "line",
                    data: { labels: points.map((n) => (points.length <= 7 ? dayShort : dayMonth).format(asDate(n.date))), datasets },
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
    // [data-st-scroll] : conteneurs défilants des tableaux de données, que certains navigateurs rendent focalisables
    const FOCUSABLE = "a[href], button, summary, input, select, textarea, [tabindex], [data-st-scroll]";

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
            index: list.indexOf(active), hrefRank: sameHref.indexOf(active), visible: isVisible(active),
            top: active.getBoundingClientRect().top
        };
    }

    // Renvoie { el, exact } : exact quand c'est le même contrôle (même crochet dans la même section, même identifiant,
    // même adresse au même rang, même rang dans la section) ; sinon un contrôle de remplacement.
    function findFocusTarget(root, marker) {
        const keyOf = (el) => sectionOf(el)?.getAttribute("aria-labelledby") || null;
        if (marker.hook) {
            const byHook = root.querySelector(`[data-st-focus="${CSS.escape(marker.hook)}"]`);
            if (byHook) return { el: byHook, exact: keyOf(byHook) === marker.key };
        }
        if (marker.id) {
            const byId = root.querySelector("#" + CSS.escape(marker.id));
            if (byId) return { el: byId, exact: true };
        }
        const list = inSection(root, marker.key);
        if (marker.href !== null) {
            const sameHref = list.filter((el) => el.tagName === marker.tag && el.getAttribute("href") === marker.href);
            if (sameHref.length > marker.hrefRank) return { el: sameHref[marker.hrefRank], exact: true };
            if (sameHref.length > 0) return { el: sameHref[sameHref.length - 1], exact: false };
        } else {
            const candidate = list[marker.index];
            if (candidate && candidate.tagName === marker.tag) return { el: candidate, exact: true };
        }
        // L'élément a disparu (ex. nuit supprimée dans un autre onglet) : son voisin dans la même section, au même rang.
        // Un élément focalisé non repéré (rang inconnu) se rabat sur le titre.
        if (marker.index < 0 || list.length === 0) return null;
        return { el: list[Math.min(marker.index, list.length - 1)], exact: false };
    }

    // Zone réellement visible : sous le header collant, au-dessus du bas de la fenêtre
    function visibleTop() {
        const header = document.querySelector("[data-st-header]");
        return header && getComputedStyle(header).position === "sticky" ? header.getBoundingClientRect().bottom : 0;
    }

    function isVisible(el) {
        const box = el.getBoundingClientRect();
        return box.bottom > visibleTop() && box.top < window.innerHeight;
    }

    // Tous les défilements de ce fichier sont instantanés : avec scroll-behavior: smooth (Bootstrap), des défilements
    // successifs se chevaucheraient et la seconde mesure serait faite avant la fin du premier.
    // Le focus restauré doit rester visible : ni hors de l'écran, ni sous le header collant
    function reveal(el) {
        const top = visibleTop();
        const margin = 16;
        const box = el.getBoundingClientRect();
        // Élément plus haut que la zone visible (ex. tableau de 90 jours focalisé) : tant qu'une partie reste à l'écran,
        // la position de lecture est gardée ; sinon son haut est ramené sous le header
        if (box.height > window.innerHeight - top - 2 * margin) {
            if (box.bottom > top && box.top < window.innerHeight) return;
            window.scrollBy({ top: box.top - top - margin, behavior: "instant" });
            return;
        }
        if (box.top < top + margin) window.scrollBy({ top: box.top - top - margin, behavior: "instant" });
        else if (box.bottom > window.innerHeight - margin) window.scrollBy({ top: box.bottom - window.innerHeight + margin, behavior: "instant" });
    }

    // keepPosition : la position de lecture a déjà été rétablie sur une ligne de tableau (conteneur focalisé) ; le
    // focus est alors seulement remis, sans recaler la page sur le haut du conteneur.
    function restoreFocus(root, marker, keepPosition) {
        if (!marker) return;
        const found = findFocusTarget(root, marker);
        if (found) {
            found.el.focus({ preventScroll: true });
            // Conteneur défilant que ce navigateur ne rend pas focalisable : il le devient pour garder le focus
            if (document.activeElement !== found.el) {
                found.el.setAttribute("tabindex", "-1");
                found.el.focus({ preventScroll: true });
            }
            // Le contenu au-dessus a pu grandir ou rétrécir (graphiques ajoutés, ligne retirée d'un tableau) : le même
            // contrôle, s'il était à l'écran, reprend sa place à l'écran (position de lecture), puis reste dégagé du
            // header ; un contrôle de remplacement est toujours montré. Un contrôle que la personne avait laissé hors
            // de l'écran (ex. lecture plus bas) ne fait pas défiler la page.
            if (keepPosition && found.exact) return;
            if (found.exact && marker.visible) {
                const delta = found.el.getBoundingClientRect().top - marker.top;
                if (Math.abs(delta) >= 1) window.scrollBy({ top: delta, behavior: "instant" });
            }
            if (marker.visible || !found.exact) reveal(found.el);
            return;
        }
        // Section disparue (ex. retour à l'état vide) : le focus revient au titre, rendu visible, plutôt que sur <body>
        const title = root.querySelector("h1");
        if (!title) return;
        title.setAttribute("tabindex", "-1");
        title.focus({ preventScroll: true });
        reveal(title);
    }

    // Restaurer la page et l’état des tableaux après une mise à jour. Si le contenu est identique,
    // le nœud lui-même est conservé (position de lecture, sélection).
    // Renvoie une fonction à appeler une fois le nouveau contenu dans la page : elle rétablit le défilement horizontal
    // des tableaux remplacés (lecture d'une colonne éloignée sur un écran étroit ou zoomé).
    function keepOpenTables(oldRoot, newRoot) {
        const scrolls = [];
        oldRoot.querySelectorAll("details[id]:is([open], [data-st-table-page])").forEach((old) => {
            const fresh = newRoot.querySelector("#" + CSS.escape(old.id));
            if (!fresh) return;
            window.stTablePagination?.show(fresh, Number(old.dataset.stTablePage ?? 1));
            if (fresh.innerHTML === old.innerHTML) {
                fresh.replaceWith(old);
                return;
            }
            fresh.open = old.open;
            const before = old.querySelector("[data-st-scroll]");
            const after = fresh.querySelector("[data-st-scroll]");
            if (before && after && before.scrollLeft > 0) scrolls.push([after, before.scrollLeft]);
        });
        return () => scrolls.forEach(([el, left]) => { el.scrollLeft = left; });
    }

    // Position de lecture : la carte en haut de la zone visible garde sa place à l'écran après le remplacement, même si
    // du contenu au-dessus change de hauteur (message « Score mis à jour », graphiques ajoutés). Le navigateur ne peut
    // pas le faire seul : le nœud qui lui servait de repère est remplacé.
    // Cartes repères : sections titrées (aria-labelledby) et cartes d'indicateurs (data-st-anchor), la plus proche gagne
    const ANCHOR = "[data-st-anchor], [aria-labelledby]";
    const anchorKey = (card) => card.dataset.stAnchor
        ? `[data-st-anchor="${CSS.escape(card.dataset.stAnchor)}"]`
        : `[aria-labelledby="${CSS.escape(card.getAttribute("aria-labelledby"))}"]`;

    // Ligne de tableau de données (data-st-row = date ISO de la nuit) : repère plus précis que sa carte quand une nuit
    // plus ancienne est ajoutée ou supprimée au-dessus de la ligne lue
    function readingAnchor(root) {
        const top = visibleTop();
        const bottom = window.innerHeight;

        function firstVisibleRow(scope) {
            let first = null;
            let firstTop = bottom;
            for (const row of scope.querySelectorAll("details[open] tr[data-st-row]")) {
                const rect = row.getBoundingClientRect();
                const box = row.closest("[data-st-scroll]")?.getBoundingClientRect();
                const rowTop = Math.max(rect.top, top, box?.top ?? top);
                const rowBottom = Math.min(rect.bottom, bottom, box?.bottom ?? bottom);
                if (rowTop < rowBottom && rowTop < firstTop) {
                    first = row;
                    firstTop = rowTop;
                }
            }
            return first;
        }

        const anchorOf = (card, row = null) => ({
            key: anchorKey(card),
            top: card.getBoundingClientRect().top,
            row: row?.dataset.stRow ?? null,
            rowTop: row?.getBoundingClientRect().top ?? null,
            boxTop: row?.closest("[data-st-scroll]")?.getBoundingClientRect().top ?? null
        });

        // Un contrôle visible garde la priorité. Si c'est le conteneur d'un tableau, sa ligne visible sert de repère.
        const active = document.activeElement;
        if (active && root.contains(active) && isVisible(active)) {
            const card = active.matches("[data-st-scroll]") ? active.closest(ANCHOR) : null;
            const row = card ? firstVisibleRow(active) : null;
            return row ? anchorOf(card, row) : null;
        }

        // Chercher une ligne dans toutes les cartes avant de choisir une carte : deux tableaux peuvent être côte à côte.
        const row = firstVisibleRow(root);
        const card = row?.closest(ANCHOR);
        if (card) return anchorOf(card, row);

        for (let y = Math.ceil(top) + 1; y < bottom; y += 16) {
            for (const fraction of [0.5, 0.25, 0.75]) {
                const hit = document.elementFromPoint(Math.round(window.innerWidth * fraction), y);
                const hitCard = hit && root.contains(hit) ? hit.closest(ANCHOR) : null;
                if (hitCard) return anchorOf(hitCard);
            }
        }
        return null;
    }

    // Même date, sinon la date restante la plus proche dans le même tableau (ligne supprimée)
    function matchingRow(card, date) {
        const rows = [...card.querySelectorAll("tr[data-st-row]")];
        const exact = rows.find((r) => r.dataset.stRow === date);
        if (exact || rows.length === 0) return exact || null;
        const target = Date.parse(date);
        return rows.reduce((best, r) =>
            Math.abs(Date.parse(r.dataset.stRow) - target) < Math.abs(Date.parse(best.dataset.stRow) - target) ? r : best);
    }

    function keepAnchor(root, anchor) {
        if (!anchor) return;
        const card = root.querySelector(anchor.key);
        if (!card) return;
        const row = anchor.row ? matchingRow(card, anchor.row) : null;
        if (row) {
            const delta = row.getBoundingClientRect().top - anchor.rowTop;
            if (Math.abs(delta) < 1) return;
            // 1. Le conteneur du tableau a pu bouger avec la page (contenu au-dessus de la carte) : la page compense.
            const box = row.closest("[data-st-scroll]");
            if (box && anchor.boxTop !== null) {
                const boxDelta = box.getBoundingClientRect().top - anchor.boxTop;
                if (Math.abs(boxDelta) >= 1) window.scrollBy({ top: boxDelta, behavior: "instant" });
            }
            // 2. La ligne a pu bouger dans le tableau (nuits ajoutées ou supprimées au-dessus) : le conteneur défile s'il
            //    déborde en hauteur, la page prend le reste (conteneur qui ne défile pas verticalement, ou en butée).
            let rest = row.getBoundingClientRect().top - anchor.rowTop;
            if (Math.abs(rest) < 1) return;
            if (box && box.scrollHeight > box.clientHeight + 1) {
                const before = box.scrollTop;
                box.scrollTop += rest;
                rest -= box.scrollTop - before;
            }
            if (Math.abs(rest) >= 1) window.scrollBy({ top: rest, behavior: "instant" });
            return;
        }
        // Pas de ligne repère (ou tableau vide) : la carte garde sa place
        const delta = card.getBoundingClientRect().top - anchor.top;
        if (Math.abs(delta) >= 1) window.scrollBy({ top: delta, behavior: "instant" });
    }

    // Sélection de texte (ex. cellules à copier) : un tableau gardé est déplacé d'un conteneur à l'autre, ce qui fait
    // perdre la sélection au navigateur. Ses bornes sont relevées avant et rétablies après, si leurs nœuds sont restés.
    function saveSelection() {
        const sel = window.getSelection();
        if (!sel || sel.rangeCount === 0 || sel.isCollapsed) return null;
        return { anchorNode: sel.anchorNode, anchorOffset: sel.anchorOffset, focusNode: sel.focusNode, focusOffset: sel.focusOffset };
    }

    function restoreSelection(saved) {
        if (!saved || !document.contains(saved.anchorNode) || !document.contains(saved.focusNode)) return;
        try {
            window.getSelection().setBaseAndExtent(saved.anchorNode, saved.anchorOffset, saved.focusNode, saved.focusOffset);
        } catch {
            /* bornes devenues invalides : la sélection n'est pas rétablie */
        }
    }

    // Heure du message : celle du dernier score reçu au départ de la requête. Une réponse dépassée par une notification
    // plus récente n'est jamais affichée (voir refresh), l'heure correspond donc aux données montrées.
    function messageFor(root, at) {
        const text = readJson(root, "st-dash-text");
        if (!text || at === null) return null;
        const time = new Intl.DateTimeFormat(text.locale, { hour: "2-digit", minute: "2-digit" }).format(at);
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

    // Geste en cours (bouton, doigt ou touche d'activation appuyés) : le remplacement attend sa fin, sinon le clic serait
    // perdu (l'élément où il a commencé n'existerait plus au relâchement)
    // L'attente est bornée : un relâchement jamais reçu (fenêtre quittée pendant l'appui) ne bloque pas les mises à jour.
    const GESTURE_WAIT_MS = 5000;
    // Chaque geste est suivi séparément (plusieurs doigts, souris et touche ensemble) : la mise à jour attend le dernier
    const activePointers = new Set();
    const activeKeys = new Set();
    const ACTIVATION_KEYS = ["Space", "Enter", "NumpadEnter"];
    const gestureActive = () => activePointers.size > 0 || activeKeys.size > 0;
    let waiters = [];

    function settle() {
        if (gestureActive()) return;
        const done = waiters;
        waiters = [];
        // Après le dernier relâchement, le clic est encore à distribuer : on le laisse passer avant de remplacer le DOM
        done.forEach((w) => { window.clearTimeout(w.timer); window.setTimeout(w.resolve, 0); });
    }

    function clearGestures() {
        activePointers.clear();
        activeKeys.clear();
        settle();
    }

    document.addEventListener("pointerdown", (e) => activePointers.add(e.pointerId), true);
    ["pointerup", "pointercancel"].forEach((type) => document.addEventListener(type, (e) => {
        activePointers.delete(e.pointerId);
        settle();
    }, true));
    // Activation au clavier (Espace, Entrée, Entrée du pavé numérique) : même attente jusqu'au relâchement de la touche
    document.addEventListener("keydown", (e) => { if (ACTIVATION_KEYS.includes(e.code)) activeKeys.add(e.code); }, true);
    document.addEventListener("keyup", (e) => {
        if (!ACTIVATION_KEYS.includes(e.code)) return;
        activeKeys.delete(e.code);
        settle();
    }, true);
    // Fenêtre ou onglet quitté pendant l'appui : les relâchements ne seront peut-être jamais reçus
    window.addEventListener("blur", clearGestures);
    document.addEventListener("visibilitychange", () => { if (document.hidden) clearGestures(); });

    function pointerIdle(limit = GESTURE_WAIT_MS) {
        if (!gestureActive()) return Promise.resolve();
        return new Promise((resolve) => {
            const waiter = { resolve };
            // Délai dépassé : l'attente est retirée de la liste et la mise à jour passe
            waiter.timer = window.setTimeout(() => {
                waiters = waiters.filter((w) => w !== waiter);
                resolve();
            }, Math.max(0, limit));
            waiters.push(waiter);
        });
    }

    // Au-delà de ce délai, une relecture bloquée est abandonnée : la mise à jour en attente peut alors passer
    const REFRESH_TIMEOUT_MS = 10000;
    // Erreur passagère (réseau, délai dépassé, 408, 429, 5xx) : nouvelles tentatives espacées, en nombre limité
    const RETRY_DELAYS_MS = [2000, 5000, 15000];
    let attempts = 0;
    let retryTimer = 0;
    let loading = false;
    let pending = false;
    let timer = 0;
    let latestAt = null;      // heure du dernier score reçu (Date)

    async function refresh() {
        if (loading) { pending = true; return; }
        loading = true;
        window.clearTimeout(retryTimer);
        let transient = false;
        const requestAt = latestAt;
        const controller = new AbortController();
        const timeout = window.setTimeout(() => controller.abort(), REFRESH_TIMEOUT_MS);
        try {
            const url = window.location.href.split("#")[0];
            // Le délai couvre la requête et la lecture du corps (même signal)
            const response = await fetch(url, {
                credentials: "same-origin", cache: "no-store", headers: { Accept: "text/html" }, signal: controller.signal
            });
            // Erreur ou session expirée : rien n'est modifié ni annoncé, les valeurs affichées restent cohérentes entre elles.
            // Seules les erreurs passagères sont retentées.
            if (!response.ok) {
                transient = response.status >= 500 || response.status === 408 || response.status === 429;
                return;
            }
            if (new URL(response.url).pathname !== window.location.pathname) return;
            const html = await response.text();
            // Notification plus récente arrivée pendant la requête : cette réponse est peut-être déjà dépassée. Elle est
            // écartée et la relecture en attente (finally) affichera l'état le plus récent avec la bonne heure.
            if (pending) return;
            const page = new DOMParser().parseFromString(html, "text/html");
            const next = page.querySelector("[data-st-dash]");
            if (!next || !next.querySelector("#st-dash-text")) return;
            // Autre compte connecté entre-temps dans un autre onglet (même cookie) : ses données ne s'affichent pas sous
            // l'en-tête du compte affiché
            if (next.dataset.stDashUser !== dash.dataset.stDashUser) return;
            // Langue changée dans un autre onglet (cookie de culture) : un remplacement partiel mélangerait deux langues
            // (contenu dans la nouvelle, en-tête, pied de page et html[lang] dans l'ancienne). La page reste telle quelle
            // et sera cohérente au prochain chargement.
            if (page.documentElement.lang !== document.documentElement.lang) return;
            // Contenu inchangé (ex. habitudes notées un jour sans nuit) : rien n'est remplacé, ni l'heure ni l'annonce
            if (next.innerHTML === renderedHtml) return;
            // Un nouveau geste peut commencer entre le dernier relâchement et la reprise : on revérifie, dans la limite
            // du même délai global
            const gestureDeadline = Date.now() + GESTURE_WAIT_MS;
            while (gestureActive() && Date.now() < gestureDeadline) await pointerIdle(gestureDeadline - Date.now());
            // Pendant l'attente, une notification plus récente a pu arriver : la relecture suivante prend le relais
            if (pending) return;
            renderedHtml = next.innerHTML;

            const marker = focusMarker(dash);
            const anchor = readingAnchor(dash);
            const selection = saveSelection();
            const restoreScroll = keepOpenTables(dash, next);
            destroyCharts();
            dash.replaceWith(next);
            dash = next;
            window.stTablePagination?.init(dash);
            restoreScroll();
            init(dash, false);
            const message = messageFor(dash, requestAt);
            if (message) showMessage(dash, message);
            keepAnchor(dash, anchor);
            restoreFocus(dash, marker, Boolean(anchor && anchor.row));
            restoreSelection(selection);
            if (message) announceLive(message);
        } catch {
            // Réseau indisponible ou délai dépassé : la page garde les valeurs affichées et retente plus tard
            transient = true;
        } finally {
            window.clearTimeout(timeout);
            loading = false;
            if (pending) {
                pending = false;
                attempts = 0;
                // La relecture en attente part maintenant : le délai de regroupement encore armé n'a plus d'objet
                window.clearTimeout(timer);
                refresh();
            } else if (transient && attempts < RETRY_DELAYS_MS.length) {
                retryTimer = window.setTimeout(refresh, RETRY_DELAYS_MS[attempts++]);
            } else {
                attempts = 0;
            }
        }
    }

    document.addEventListener("st:score-updated", (event) => {
        if (!Array.isArray(event.detail) || event.detail.length === 0) return;
        // La page se met à jour elle-même : score-live.js ne modifie alors rien et n'annonce rien
        event.preventDefault();
        const at = new Date(event.detail[event.detail.length - 1].calculatedAt);
        if (!Number.isNaN(at.getTime()) && (latestAt === null || at > latestAt)) latestAt = at;
        // Requête déjà en cours : sa réponse est marquée dépassée dès maintenant, sans attendre le délai ci-dessous
        if (loading) pending = true;
        // Le nouveau score déclenche sa propre relecture : une relance déjà planifiée ne doit pas la devancer.
        window.clearTimeout(retryTimer);
        // Plusieurs messages rapprochés (ex. modification d'une nuit puis de ses habitudes) : une seule relecture
        window.clearTimeout(timer);
        attempts = 0;
        timer = window.setTimeout(refresh, 150);
    });

    init(dash, true);
    // Changement de thème clair / sombre : couleurs relues dans les tokens
    new MutationObserver(() => rebuild()).observe(document.documentElement, { attributes: true, attributeFilter: ["data-bs-theme"] });
})();
