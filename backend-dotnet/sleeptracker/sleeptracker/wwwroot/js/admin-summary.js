// Le rapport demeure dans la colonne admin ; les filtres invalident son contenu, jamais ses droits.
(() => {
    const resource = document.getElementById('st-admin-ai-text');
    const panel = document.querySelector('[data-st-ai-summary]');
    if (!resource || !panel) return;
    const text = JSON.parse(resource.textContent);
    const form = panel.querySelector('[data-st-ai-form]');
    const button = panel.querySelector('[data-st-ai-button]');
    const status = panel.querySelector('[data-st-ai-status]');
    const result = panel.querySelector('[data-st-ai-result]');
    const expand = panel.querySelector('[data-st-ai-expand]');
    const pdfButton = panel.querySelector('[data-st-ai-pdf]');
    const toggle = panel.querySelector('[data-st-ai-toggle]');
    // Rapport replié : mémorisé pour l'onglet (même clé que le client React), rouvert par une nouvelle génération.
    // result.hidden reste réservé à « aucun rapport affiché » ; le repli passe par la classe d-none.
    const hiddenKey = 'st-admin-report-hidden';
    let collapsed = false;
    try { collapsed = sessionStorage.getItem(hiddenKey) === '1'; } catch { /* stockage indisponible */ }
    function applyCollapsed() {
        result.classList.toggle('d-none', collapsed);
        toggle.setAttribute('aria-expanded', String(!collapsed));
        toggle.textContent = collapsed ? toggle.dataset.showLabel : toggle.dataset.hideLabel;
    }
    function setCollapsed(value) {
        collapsed = value;
        try { if (value) sessionStorage.setItem(hiddenKey, '1'); else sessionStorage.removeItem(hiddenKey); } catch { /* choix limité à la page */ }
        applyCollapsed();
    }
    toggle.addEventListener('click', () => setCollapsed(!collapsed));
    let generatedAt, pdfRequest, pdfObjectUrl, opener;
    const reader = document.querySelector('[data-st-ai-modal]');
    const readerBody = reader.querySelector('[data-st-ai-modal-body]');
    // Sortir du conteneur latéral sticky pour éviter son découpage et son contexte d’empilement.
    document.body.append(reader);
    const modal = window.bootstrap?.Modal ? new bootstrap.Modal(reader) : null;
    expand.addEventListener('click', () => {
        if (!modal || result.hidden) return;
        const dates = document.createElement('p'); dates.className = 'st-admin__count';
        dates.textContent = panel.querySelector('[data-st-ai-dates]').textContent;
        const copy = result.cloneNode(true);
        copy.classList.remove('st-admin-report__body');
        copy.removeAttribute('tabindex');
        const content = document.createElement('div');
        content.append(dates, copy);
        readerBody.replaceChildren(content);
        opener = expand; modal.show(expand);
    });
    function clearPdf() {
        pdfRequest?.abort(); pdfRequest = null;
        if (pdfObjectUrl) URL.revokeObjectURL(pdfObjectUrl);
        pdfObjectUrl = null;
    }
    pdfButton.addEventListener('click', async () => {
        if (!modal || result.hidden) return;
        clearPdf(); const request = new AbortController(); pdfRequest = request;
        const notice = document.createElement('p'); notice.setAttribute('role','status'); notice.textContent = text.pdfLoading;
        readerBody.replaceChildren(notice); opener = pdfButton; modal.show(pdfButton);
        try {
            const url = new URL(pdfButton.dataset.pdfUrl, location.origin); url.searchParams.set('generatedAt', generatedAt);
            const response = await fetch(url, {credentials:'same-origin',cache:'no-store',signal:request.signal});
            if (pdfRequest !== request) return;
            if (!response.ok || response.redirected) {
                notice.textContent = response.status === 410 ? text.pdfExpired
                    : response.status === 403 || response.redirected ? text.forbidden : text.unavailable;
                return;
            }
            if (!response.headers.get('Content-Type')?.includes('application/pdf')) throw new Error('PDF invalide');
            const blob = await response.blob();
            if (pdfRequest !== request) return;
            pdfObjectUrl = URL.createObjectURL(blob);
            const frame = document.createElement('iframe'); frame.className = 'st-admin-report-modal__pdf';
            frame.title = text.pdfPreview; frame.src = pdfObjectUrl;
            const actions = document.createElement('p'); actions.className = 'd-flex flex-wrap gap-3 align-items-center';
            const download = document.createElement('a'); download.className = 'btn btn-st';
            const downloadUrl = new URL(url); downloadUrl.searchParams.set('download', 'true');
            download.textContent = text.pdfDownload; download.href = downloadUrl.href;
            download.download = `sleeptrack-admin-${form.elements.namedItem('from').value}-${form.elements.namedItem('to').value}.pdf`;
            const open = document.createElement('a'); open.textContent = text.pdfOpen; open.href = pdfObjectUrl; open.target = '_blank'; open.rel = 'noopener';
            actions.append(download,open); readerBody.replaceChildren(actions,frame);
        } catch (error) {
            if (error.name !== 'AbortError' && pdfRequest === request) notice.textContent = text.unavailable;
        }
    });
    reader.addEventListener('hidden.bs.modal', () => {
        readerBody.replaceChildren();
        clearPdf();
        if (opener && !opener.hidden) opener.focus();
    });
    function hideReport() {
        modal?.hide(); readerBody.replaceChildren();
        clearPdf(); result.hidden = true; expand.hidden = true; pdfButton.hidden = true; toggle.hidden = true;
    }
    let pending;
    button.hidden = false;
    function synchronize() {
        const selection = document.querySelector('[data-st-ai-selection]');
        if (!selection) return;
        for (const key of ['from', 'to', 'period', 'comparisonMode', 'referenceFrom', 'referenceTo']) form.elements.namedItem(key).value = selection.dataset[key] || '';
        panel.querySelector('[data-st-ai-dates]').textContent = `${selection.dataset.from} — ${selection.dataset.to} (UTC)`;
    }
    function render(data) {
        const report = data.report;
        if (!report || typeof report.overview !== 'string' || !Array.isArray(report.sections)
            || typeof report.limitations !== 'string') throw new Error('Rapport invalide');
        const fragment = document.createDocumentFragment();
        for (const section of report.sections) {
            if (!Object.hasOwn(text.sections, section.key) || typeof section.assessment !== 'string'
                || typeof section.attention !== 'string') throw new Error('Section invalide');
            const title = document.createElement('h3'); title.className = 'st-admin__h2'; title.textContent = text.sections[section.key];
            const assessment = document.createElement('p'); assessment.textContent = section.assessment;
            const attention = document.createElement('p');
            const label = document.createElement('strong'); label.textContent = text.attention + ' : ';
            attention.append(label, document.createTextNode(section.attention));
            const facts = document.createElement('ul'); facts.className = 'st-admin__count';
            const links = document.createElement('ul');
            for (const fact of data.data?.sections?.find(item => item.key === section.key)?.currentState || []) {
                if (!Object.hasOwn(text.facts, fact.label) || typeof fact.value !== 'number') continue;
                const item = document.createElement('li');
                item.textContent = `${text.facts[fact.label]} : ${fact.value.toLocaleString(document.documentElement.lang)}`;
                facts.append(item);
                // Les destinations sont définies par Razor, jamais par le modèle.
                if (fact.value > 0 && Object.hasOwn(text.reviewLinks, fact.label)) {
                    const target = text.reviewLinks[fact.label];
                    const link = document.createElement('a'); link.href = target.url; link.textContent = target.label;
                    const entry = document.createElement('li'); entry.append(link); links.append(entry);
                }
            }
            fragment.append(title, facts, assessment, attention);
            if (links.childElementCount) fragment.append(links);
        }
        const today = data.data?.today;
        const todayPanel = panel.querySelector('[data-st-ai-today]');
        todayPanel.hidden = !today;
        if (today) {
            panel.querySelector('[data-st-ai-today-date]').textContent = `${today.date} (UTC)`;
            const items = document.createDocumentFragment();
            for (const task of today.items || []) {
                if (!Object.hasOwn(text.todayLinks, task.key) || !(task.count > 0)) continue;
                const target = text.todayLinks[task.key];
                const item = document.createElement('li');
                const link = document.createElement('a');
                const url = new URL(target.url, location.origin);
                if (['deletion','sensitive'].includes(task.key)) {
                    url.searchParams.set('from', today.date); url.searchParams.set('to', today.date);
                }
                link.href = url.href;
                link.textContent = `${target.label} : ${task.count.toLocaleString(document.documentElement.lang)}`;
                item.append(link);
                if (task.oldestPendingDays != null || task.key === 'articles') {
                    const note = document.createElement('p'); note.className = 'st-admin__count';
                    note.textContent = task.oldestPendingDays != null
                        ? text.todayOldest.replace('{0}', task.oldestPendingDays.toLocaleString(document.documentElement.lang)) : text.todayAgeUnknown;
                    item.append(note);
                }
                items.append(item);
            }
            panel.querySelector('[data-st-ai-today-items]').replaceChildren(items);
            panel.querySelector('[data-st-ai-today-summary]').textContent = report.todaySummary || (!today.items?.length ? text.todayEmpty : '');
        }
        panel.querySelector('[data-st-ai-reference]').textContent = data.data.comparisonMode === 0
            ? text.noComparison : `${text.referenceLabel} : ${data.data.previousFrom} — ${data.data.previousTo} (UTC)`;
        panel.querySelector('[data-st-ai-overview]').textContent = report.overview;
        panel.querySelector('[data-st-ai-sections]').replaceChildren(fragment);
        panel.querySelector('[data-st-ai-limitations]').textContent = report.limitations;
        panel.querySelector('[data-st-ai-partial]').hidden = !(data.data?.metrics || []).some(metric => !metric.currentComplete || (data.data.comparisonMode !== 0 && !metric.previousComplete));
        const generated = new Date(data.generatedAt);
        panel.querySelector('[data-st-ai-generated]').textContent = text.generated + ' ' + generated.toLocaleString(document.documentElement.lang, { timeZone: 'UTC' }) + ' (UTC)';
        panel.querySelector('[data-st-ai-dates]').textContent = `${data.data.from} — ${data.data.to} (UTC)`;
        form.elements.namedItem('from').value = data.data.from;
        form.elements.namedItem('to').value = data.data.to;
        form.elements.namedItem('period').value = data.period;
        form.elements.namedItem('comparisonMode').value = data.data.comparisonMode;
        form.elements.namedItem('referenceFrom').value = data.data.previousFrom;
        form.elements.namedItem('referenceTo').value = data.data.previousTo;
        generatedAt = data.generatedAt; pdfButton.hidden = !modal;
        result.hidden = false; expand.hidden = !modal; button.textContent = text.refresh;
        toggle.hidden = false; applyCollapsed();
    }
    async function restore() {
        pending?.abort(); const request = new AbortController(); pending = request;
        button.disabled = true; hideReport();
        const url = new URL(panel.dataset.latestUrl, location.origin);
        const selection = document.querySelector('[data-st-ai-selection]');
        if (selection) for (const key of ['from','to','period','comparisonMode','referenceFrom','referenceTo']) url.searchParams.set(key, selection.dataset[key] || '');
        try {
            const response = await fetch(url, { credentials: 'same-origin', cache: 'no-store', signal: request.signal });
            if (pending !== request) return;
            if (response.status === 204) { status.textContent = ''; return; }
            if (!response.ok || response.redirected) {
                status.textContent = response.status === 403 || response.redirected ? text.forbidden : text.unavailable;
                return;
            }
            const data = await response.json();
            if (pending !== request) return;
            render(data); status.textContent = text.saved;
        } catch (error) {
            if (error.name !== 'AbortError' && pending === request) status.textContent = text.unavailable;
        } finally {
            if (pending === request) button.disabled = false;
        }
    }
    synchronize();
    restore();
    window.addEventListener('pageshow', event => { if (event.persisted) restore(); });
    document.addEventListener('st:results-updated', () => {
        pending?.abort(); pending = null;
        button.disabled = false; panel.removeAttribute('aria-busy'); hideReport();
        synchronize(); status.textContent = text.changed;
    });
    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (button.disabled) return;
        pending?.abort(); const request = new AbortController(); pending = request;
        button.disabled = true; panel.setAttribute('aria-busy', 'true'); hideReport();
        status.textContent = text.loading;
        try {
            const response = await fetch(form.action, { method: 'POST', body: new FormData(form),
                credentials: 'same-origin', signal: request.signal, headers: { Accept: 'application/json' } });
            if (pending !== request) return;
            if (!response.ok || response.redirected) {
                status.textContent = response.redirected || response.status === 403 ? text.forbidden
                    : response.status === 429 ? text.limited : response.status === 422 ? text.invalid
                    : response.status === 504 ? text.timeout : text.unavailable;
                return;
            }
            const data = await response.json();
            if (pending !== request) return;
            setCollapsed(false); render(data); status.textContent = text.done;
        } catch (error) {
            if (error.name !== 'AbortError' && pending === request) status.textContent = text.unavailable;
        } finally {
            if (pending === request) {
                button.disabled = false; button.textContent = result.hidden ? text.retry : text.refresh; panel.removeAttribute('aria-busy');
            }
        }
    });
})();
