// Aide immédiate à la saisie ; les services restent responsables des règles et des autorisations.
(() => {
    const resource = document.getElementById('st-admin-validation-text');
    if (!resource) return;
    const text = JSON.parse(resource.textContent);
    const policy = JSON.parse(document.getElementById('st-admin-password-policy')?.textContent || '{}');
    const format = (message, ...values) => values.reduce((result, value, i) => result.replaceAll(`{${i}}`, String(value)), message);
    for (const form of document.querySelectorAll('[data-st-admin-validate]')) {
        const fields = [...form.querySelectorAll('input:not([type=hidden]):not([type=checkbox]), select, textarea')];
        const roles = [...form.querySelectorAll('[data-st-account-role]')];
        const summary = document.createElement('div');
        summary.className = 'st-admin__hint';
        summary.setAttribute('role', 'alert');
        summary.hidden = true;
        form.prepend(summary);
        const serverErrors = new Map(fields.filter(field => field.getAttribute('aria-invalid') === 'true')
            .map(field => [field, { value: field.value, message: errorElement(field)?.textContent.trim() }]));
        const counters = new Map();
        for (const field of fields.filter(field => field.maxLength > 0 && field.type !== 'password')) {
            const counter = document.createElement('p'); counter.className = 'st-admin__hint';
            counter.id = `${field.id}-counter`;
            (errorElement(field) || field).insertAdjacentElement('afterend', counter);
            field.setAttribute('aria-describedby', `${field.getAttribute('aria-describedby') || ''} ${counter.id}`.trim());
            counters.set(field,counter);
        }
        function updateCounter(field) {
            const counter = counters.get(field);
            if (counter) { counter.textContent = format(text.characters, field.value.length, field.maxLength); counter.hidden = field.matches(':disabled'); }
        }
        fields.forEach(updateCounter);
        const touched = new Set();
        let submitted = false;
        // Les annotations Required sont déjà localisées par MVC.
        fields.forEach(field => {
            if (field.hasAttribute('data-val-required')) field.required = true;
        });
        function message(field) {
            if (field.matches(':disabled')) return '';
            const value = field.type === 'password' ? field.value : field.value.trim();
            const serverError = serverErrors.get(field);
            if (serverError?.value === field.value && serverError.message) return serverError.message;
            serverErrors.delete(field);
            if (field.validity.badInput) return field.type === 'date' ? text.date : text.number;
            // Paire de champs (nom et description traduits) : tous deux remplis ou tous deux vides
            const partner = pairOf(field);
            if (partner && !value && partner.value.trim()) return field.dataset.stPairMissing || text.required;
            if (field.required && !value) return field.dataset.stRequired || field.dataset.valRequired || text.required;
            if (!value) return '';
            if (field.maxLength >= 0 && value.length > field.maxLength) return format(text.maximum, field.maxLength);
            if (field.minLength > 0 && value.length < field.minLength) return format(text.minimum, field.minLength);
            if (field.type === 'email' && field.validity.typeMismatch) return text.email;
            if (field.type === 'url' && !isWebUrl(value)) return text.url;
            // Image : adresse web, ou fichier local sous /img/ (même règle que ImageUrlRules.IsAllowed).
            if (field.dataset.stImageUrl && !isWebUrl(value)
                && (value.includes('..') || !/^\/img(\/[A-Za-z0-9_-][A-Za-z0-9._-]*)+$/.test(value))) return field.dataset.stImageUrl;
            if (field.type === 'number') {
                if (field.validity.rangeOverflow || field.validity.rangeUnderflow) return format(text.range, field.min, field.max);
                if (!Number.isFinite(Number(value)) || field.validity.stepMismatch) return text.number;
            }
            if (field.type === 'date' && (field.validity.rangeOverflow || field.validity.rangeUnderflow)) return text.date;
            if (field.dataset.stMatch && value !== form.elements.namedItem(field.dataset.stMatch)?.value) return text.mismatch;
            if (field.name === 'Form.Slug' && !/^[a-z0-9]+(?:-[a-z0-9]+)*$/i.test(value)) return text.slug;
            if (field.name === 'Form.Body' && /<\s*[!/?a-zA-Z][^>]*>/.test(value)) return text.plainText;
            if (field.name === 'Form.TagsText' && value.split(/[,\r\n]/).some(tag => tag.trim().length > 100)) return text.tags;
            if (field.hasAttribute('data-st-password-policy')) {
                if (value.length < policy.length) return format(text.minimum, policy.length);
                for (const [key, regex] of [['upper', /[A-Z]/], ['lower', /[a-z]/], ['digit', /[0-9]/], ['symbol', /[^a-zA-Z0-9]/]])
                    if (policy[key] && !regex.test(value)) return text[key];
                if (new Set(value).size < policy.unique) return format(text.unique, policy.unique);
            }
            return '';
        }
        function isWebUrl(value) {
            try {
                const url = new URL(value);
                return ['http:', 'https:'].includes(url.protocol) && !!url.hostname && !url.username && !url.password;
            } catch { return false; }
        }
        function pairOf(field) {
            return field.dataset.stPair ? document.getElementById(field.dataset.stPair) : null;
        }
        function errorElement(field) {
            return (field.getAttribute('aria-describedby') || '').split(/\s+/)
                .map(id => document.getElementById(id)).find(element => element && /error/i.test(element.id));
        }
        function validate(field) {
            const error = message(field);
            const target = errorElement(field);
            if (target) target.textContent = error;
            field.setAttribute('aria-invalid', error ? 'true' : 'false');
            field.classList.toggle('is-invalid', !!error);
            return !error;
        }
        function validateRoles() {
            const invalid = roles.length > 0 && !roles.some(role => role.checked);
            const target = form.querySelector('#error-Roles');
            if (target) target.textContent = invalid ? text.roles : '';
            roles[0]?.closest('fieldset')?.setAttribute('aria-invalid', invalid ? 'true' : 'false');
            return !invalid;
        }
        function refreshSummary() {
            const invalidFields = fields.filter(field => !field.matches(':disabled') && field.getAttribute('aria-invalid') === 'true');
            const invalidRoles = roles.length > 0 && !roles.some(role => role.checked);
            summary.hidden = !invalidFields.length && !invalidRoles;
            summary.replaceChildren();
            if (summary.hidden) return;
            const heading = document.createElement('p'); heading.textContent = text.summary;
            const list = document.createElement('ul');
            function add(field, label, message) {
                const item = document.createElement('li'); const link = document.createElement('a');
                link.href = '#' + encodeURIComponent(field.id); link.textContent = `${label} : ${message}`;
                link.addEventListener('click', event => { event.preventDefault(); field.focus(); });
                item.append(link); list.append(item);
            }
            if (invalidRoles) add(roles[0], text.rolesLabel, text.roles);
            for (const field of invalidFields) add(field, field.labels?.[0]?.textContent.trim() || text.field, errorElement(field)?.textContent || text.required);
            summary.append(heading,list);
        }
        fields.forEach(field => {
            field.addEventListener('blur', () => { touched.add(field); validate(field); if (submitted) refreshSummary(); });
            field.addEventListener('input', () => {
                updateCounter(field);
                if (submitted || touched.has(field)) validate(field);
                // Le refus serveur de l'autre champ de la paire ne tient plus quand celui-ci change
                const partner = pairOf(field);
                if (partner) { serverErrors.delete(partner); if (submitted || touched.has(partner)) validate(partner); }
                if (field.name === 'Password') {
                    const confirmation = form.elements.namedItem('ConfirmPassword');
                    if (confirmation && (submitted || touched.has(confirmation))) validate(confirmation);
                }
                if (submitted) refreshSummary();
            });
            field.addEventListener('change', () => { touched.add(field); validate(field); if (submitted) refreshSummary(); });
        });
        roles.forEach(role => role.addEventListener('change', () => {
            // Le gestionnaire du profil a fini de masquer/désactiver ses champs avant cette vérification.
            queueMicrotask(() => {
                validateRoles();
                fields.forEach(updateCounter);
                fields.filter(field => field.matches(':disabled') || submitted || touched.has(field)).forEach(validate);
                if (submitted) refreshSummary();
            });
        }));
        form.addEventListener('submit', event => {
            submitted = true;
            const validity = fields.map(validate);
            const rolesValid = validateRoles();
            if (validity.some(valid => !valid) || !rolesValid) {
                event.preventDefault();
                refreshSummary();
                if (!rolesValid) roles[0].focus();
                else fields.find((field, index) => !validity[index]).focus();
            }
        });
        // Après un refus serveur (doublon, droit retiré, règle métier), l'erreur reste visible et ciblée.
        const serverError = fields.find(field => field.getAttribute('aria-invalid') === 'true');
        if (serverError || roles[0]?.closest('fieldset')?.getAttribute('aria-invalid') === 'true') { submitted = true; refreshSummary(); (serverError || roles[0]).focus(); }
    }
})();
