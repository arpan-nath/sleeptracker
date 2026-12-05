// La synthèse est liée à la sélection affichée. Une réponse tardive ne survit pas au remplacement des statistiques.
(() => {
    const resource = document.getElementById('st-admin-ai-text');
    if (!resource) return;
    const text = JSON.parse(resource.textContent);
    let pending;
    const activate = () => document.querySelectorAll('[data-st-ai-button]').forEach(button => button.hidden = false);
    activate();
    document.addEventListener('st:results-updated', () => { pending?.abort(); activate(); });
    document.addEventListener('submit', async event => {
        const form = event.target.closest('[data-st-ai-form]');
        if (!form) return;
        event.preventDefault();
        const panel = form.closest('[data-st-ai-summary]');
        const button = panel.querySelector('[data-st-ai-button]');
        if (button.disabled) return;
        pending?.abort();
        const request = new AbortController();
        pending = request;
        const status = panel.querySelector('[data-st-ai-status]');
        const result = panel.querySelector('[data-st-ai-result]');
        button.disabled = true;
        panel.setAttribute('aria-busy', 'true');
        result.hidden = true;
        status.textContent = text.loading;
        try {
            const response = await fetch(form.action, { method: 'POST', body: new FormData(form),
                credentials: 'same-origin', signal: request.signal, headers: { Accept: 'application/json' } });
            if (!panel.isConnected || pending !== request) return;
            if (!response.ok || response.redirected) {
                status.textContent = response.redirected || response.status === 403 ? text.forbidden
                    : response.status === 429 ? text.limited : response.status === 422 ? text.invalid
                    : response.status === 504 ? text.timeout : text.unavailable;
                return;
            }
            const data = await response.json();
            if (!panel.isConnected || pending !== request) return;
            if (typeof data.summary !== 'string' || !data.summary.trim()) throw new Error('Réponse vide');
            panel.querySelector('[data-st-ai-text]').textContent = data.summary;
            result.hidden = false;
            status.textContent = text.done;
        } catch (error) {
            if (error.name !== 'AbortError' && panel.isConnected) status.textContent = text.unavailable;
        } finally {
            button.disabled = false;
            button.textContent = text.retry;
            panel.removeAttribute('aria-busy');
        }
    });
})();
