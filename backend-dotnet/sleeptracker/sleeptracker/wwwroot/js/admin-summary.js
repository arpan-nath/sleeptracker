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
    let pending;
    button.hidden = false;
    function synchronize() {
        const selection = document.querySelector('[data-st-ai-selection]');
        if (!selection) return;
        for (const key of ['from', 'to', 'period']) form.elements.namedItem(key).value = selection.dataset[key];
        panel.querySelector('[data-st-ai-dates]').textContent = `${selection.dataset.from} — ${selection.dataset.to} (UTC)`;
    }
    synchronize();
    document.addEventListener('st:results-updated', () => {
        pending?.abort(); pending = null;
        button.disabled = false; panel.removeAttribute('aria-busy'); result.hidden = true;
        synchronize(); status.textContent = text.changed;
    });
    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (button.disabled) return;
        pending?.abort(); const request = new AbortController(); pending = request;
        button.disabled = true; panel.setAttribute('aria-busy', 'true'); result.hidden = true;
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
                for (const fact of data.data?.sections?.find(item => item.key === section.key)?.currentState || []) {
                    if (!Object.hasOwn(text.facts, fact.label) || typeof fact.value !== 'number') continue;
                    const item = document.createElement('li');
                    item.textContent = `${text.facts[fact.label]} : ${fact.value.toLocaleString(document.documentElement.lang)}`;
                    facts.append(item);
                }
                fragment.append(title, facts, assessment, attention);
            }
            panel.querySelector('[data-st-ai-overview]').textContent = report.overview;
            panel.querySelector('[data-st-ai-sections]').replaceChildren(fragment);
            panel.querySelector('[data-st-ai-limitations]').textContent = report.limitations;
            panel.querySelector('[data-st-ai-partial]').hidden = !(data.data?.metrics || []).some(metric => !metric.currentComplete || !metric.previousComplete);
            result.hidden = false; status.textContent = text.done;
        } catch (error) {
            if (error.name !== 'AbortError' && pending === request) status.textContent = text.unavailable;
        } finally {
            if (pending === request) {
                button.disabled = false; button.textContent = text.retry; panel.removeAttribute('aria-busy');
            }
        }
    });
})();
