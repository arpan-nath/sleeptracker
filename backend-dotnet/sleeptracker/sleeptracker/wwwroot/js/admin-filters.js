// Amélioration progressive des listes : une réponse périmée ne remplace jamais la recherche courante.
(() => {
    let pending, version = 0;
    const status = document.querySelector('[data-st-live-status]');
    if (!status || !window.fetch || !window.AbortController) return;
    const region = () => document.querySelector('[data-st-live-results]');
    const form = () => document.querySelector('[data-st-live-filter]');
    if (!form() || !region()) return;
    document.querySelectorAll('[data-st-filter-fallback]').forEach(button => button.hidden = true);
    const text = JSON.parse(document.getElementById('st-admin-filter-text').textContent);

    function syncReferenceFields() {
        const mode = form()?.querySelector('[data-st-comparison-mode]');
        const reference = form()?.querySelector('[data-st-reference-period]');
        if (!mode || !reference) return;
        const custom = mode.value === 'Custom';
        reference.hidden = !custom; reference.disabled = !custom;
        for (const field of reference.querySelectorAll('input')) field.required = custom;
    }
    syncReferenceFields();
    document.addEventListener('st:results-updated', syncReferenceFields);

    function cancel() {
        pending?.abort();
        version++;
    }

    function showFieldErrors(parsed) {
        status.textContent = '';
        for (const error of form().querySelectorAll('[data-st-field-error]')) {
            error.textContent = parsed.getElementById(error.id)?.textContent.trim() ?? '';
            const field = form().elements.namedItem(error.dataset.stFieldError);
            if (error.textContent) field.setAttribute('aria-invalid', 'true');
            else field.removeAttribute('aria-invalid');
        }
    }

    async function update(url, historyMode = true) {
        cancel();
        const requestVersion = version;
        pending = new AbortController();
        region().setAttribute('aria-busy', 'true');
        status.textContent = text.loading;
        try {
            const response = await fetch(url, { signal: pending.signal, credentials: 'same-origin' });
            const invalid = response.status === 422 && form().hasAttribute('data-st-live-validation');
            if ((!response.ok && !invalid) || response.redirected) throw new Error('Navigation requise');
            const parsed = new DOMParser().parseFromString(await response.text(), 'text/html');
            const next = parsed.querySelector('[data-st-live-results]');
            if (!next) throw new Error('Résultats absents');
            if (requestVersion !== version) return;
            if (invalid) {
                showFieldErrors(parsed);
                return;
            }
            const active = document.activeElement;
            const focusedId = region().contains(active) ? active.id : null;
            const selection = active instanceof HTMLInputElement && active.type === 'search'
                ? [active.selectionStart, active.selectionEnd] : null;
            const draft = form().querySelector('input[type="search"]');
            const nextSearch = next.querySelector('input[type="search"]');
            if (draft && nextSearch) nextSearch.value = draft.value;
            region().replaceWith(next);
            // Le bouton de création est hors de la région remplacée, mais doit suivre ses filtres.
            const create = document.querySelector('[data-st-list-create]');
            const nextCreate = parsed.querySelector('[data-st-list-create]');
            if (create && nextCreate) create.setAttribute('href', nextCreate.getAttribute('href'));
            document.querySelectorAll('[data-st-filter-fallback]').forEach(button => button.hidden = true);
            document.dispatchEvent(new Event('st:results-updated'));
            const focused = focusedId && document.getElementById(focusedId);
            if (focused) {
                focused.focus({ preventScroll: true });
                if (selection) focused.setSelectionRange(...selection);
            }
            if (historyMode) history.replaceState(null, '', response.url);
            status.textContent = text.done;
        } catch (error) {
            if (error.name !== 'AbortError' && requestVersion === version) {
                status.textContent = text.error;
                document.querySelectorAll('[data-st-filter-fallback]').forEach(button => button.hidden = false);
            }
        } finally {
            if (requestVersion === version) region().removeAttribute('aria-busy');
        }
    }
    function search() {
        const validateOnServer = form().hasAttribute('data-st-live-validation');
        if (!validateOnServer && !form().checkValidity()) return;
        const url = new URL(form().getAttribute('action') || location.href, location.href);
        const fields = new FormData(form());
        // Un filtre ne valide pas une recherche encore en cours de saisie.
        const draft = form().querySelector('input[type="search"]');
        if (draft) fields.set(draft.name, new URL(location.href).searchParams.get(draft.name) || '');
        for (const [key, value] of fields) {
            if (key !== 'page' && (value !== '' || (validateOnServer && form().elements.namedItem(key)?.required)))
                url.searchParams.set(key, value);
        }
        update(url);
    }
    document.addEventListener('change', event => {
        if (event.target.matches('[data-st-comparison-mode]')) syncReferenceFields();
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
