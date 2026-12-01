// Amélioration progressive des listes : une réponse périmée ne remplace jamais la recherche courante.
(() => {
    let timer, pending, version = 0;
    const status = document.querySelector('[data-st-live-status]');
    if (!status || !window.fetch || !window.AbortController) return;
    const region = () => document.querySelector('[data-st-live-results]');
    const form = () => document.querySelector('[data-st-live-filter]');
    if (!form() || !region()) return;
    const text = JSON.parse(document.getElementById('st-admin-filter-text').textContent);

    function cancel() {
        clearTimeout(timer);
        pending?.abort();
        version++;
    }
    async function update(url, historyMode = true) {
        cancel();
        const requestVersion = version;
        pending = new AbortController();
        region().setAttribute('aria-busy', 'true');
        status.textContent = text.loading;
        try {
            const response = await fetch(url, { signal: pending.signal, credentials: 'same-origin' });
            if (!response.ok || response.redirected) throw new Error('Navigation requise');
            const parsed = new DOMParser().parseFromString(await response.text(), 'text/html');
            const next = parsed.querySelector('[data-st-live-results]');
            if (!next) throw new Error('Résultats absents');
            if (requestVersion !== version) return;
            const active = document.activeElement;
            const focusedId = region().contains(active) ? active.id : null;
            const selection = active instanceof HTMLInputElement && active.type === 'search'
                ? [active.selectionStart, active.selectionEnd] : null;
            region().replaceWith(next);
            document.dispatchEvent(new Event('st:results-updated'));
            const focused = focusedId && document.getElementById(focusedId);
            if (focused) {
                focused.focus({ preventScroll: true });
                if (selection) focused.setSelectionRange(...selection);
            }
            if (historyMode) history.replaceState(null, '', response.url);
            status.textContent = text.done;
        } catch (error) {
            if (error.name !== 'AbortError' && requestVersion === version)
                status.textContent = text.error;
        } finally {
            if (requestVersion === version) region().removeAttribute('aria-busy');
        }
    }
    function search() {
        if (!form().checkValidity()) return;
        const url = new URL(form().action, location.href);
        for (const [key, value] of new FormData(form())) {
            if (value !== '' && key !== 'page') url.searchParams.set(key, value);
        }
        update(url);
    }
    document.addEventListener('input', event => {
        if (!event.target.closest('[data-st-live-filter]') || event.isComposing) return;
        cancel(); // Invalider dès la frappe, sans attendre le délai de recherche.
        region().removeAttribute('aria-busy');
        timer = setTimeout(search, 350);
    });
    document.addEventListener('compositionend', event => {
        if (event.target.closest('[data-st-live-filter]')) { cancel(); timer = setTimeout(search, 350); }
    });
    document.addEventListener('change', event => {
        if (event.target.matches('[data-st-live-filter] select, [data-st-live-filter] input[type="date"]')) search();
    });
    // Le bouton et Entrée restent une navigation native, également utilisable hors JavaScript.
    document.addEventListener('submit', event => {
        if (event.target.matches('[data-st-live-filter]')) cancel();
    });
    document.addEventListener('click', event => {
        const link = event.target.closest('[data-st-live-page]');
        if (!link || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        update(link.href);
    });
    window.addEventListener('popstate', () => update(location.href, false));
})();
