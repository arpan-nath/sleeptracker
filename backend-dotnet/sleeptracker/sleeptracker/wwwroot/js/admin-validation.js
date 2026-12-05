// Aide immédiate à la saisie ; les services restent responsables des règles et des autorisations.
(() => {
    const resource = document.getElementById('st-admin-validation-text');
    if (!resource) return;
    const text = JSON.parse(resource.textContent);
    const policy = JSON.parse(document.getElementById('st-admin-password-policy')?.textContent || '{}');
    const format = (message, value) => message.replace('{0}', String(value));
    for (const form of document.querySelectorAll('[data-st-admin-validate]')) {
        const fields = [...form.querySelectorAll('input:not([type=hidden]):not([type=checkbox]), select, textarea')];
        const roles = [...form.querySelectorAll('[data-st-account-role]')];
        const summary = document.createElement('p');
        summary.className = 'st-admin__hint';
        summary.setAttribute('role', 'alert');
        summary.hidden = true;
        form.prepend(summary);
        const touched = new Set();
        let submitted = false;
        // Les annotations Required sont déjà localisées par MVC.
        fields.forEach(field => {
            if (field.hasAttribute('data-val-required')) field.required = true;
        });
        function message(field) {
            if (field.matches(':disabled')) return '';
            const value = field.type === 'password' ? field.value : field.value.trim();
            if (field.validity.badInput) return text.number;
            if (field.required && !value) return field.dataset.valRequired || text.required;
            if (!value) return '';
            if (field.maxLength >= 0 && value.length > field.maxLength) return format(text.maximum, field.maxLength);
            if (field.minLength > 0 && value.length < field.minLength) return format(text.minimum, field.minLength);
            if (field.type === 'email' && field.validity.typeMismatch) return text.email;
            if (field.type === 'url') {
                try {
                    const url = new URL(value);
                    if (!['http:', 'https:'].includes(url.protocol) || !url.hostname || url.username || url.password) return text.url;
                } catch { return text.url; }
            }
            if (field.type === 'number' && (!Number.isInteger(Number(value)) || field.validity.rangeOverflow
                || field.validity.rangeUnderflow || field.validity.stepMismatch)) return text.number;
            if (field.type === 'date' && (field.validity.rangeOverflow || field.validity.rangeUnderflow)) return text.date;
            if (field.dataset.stMatch && value !== form.elements.namedItem(field.dataset.stMatch)?.value) return text.mismatch;
            if (field.name === 'Form.Slug' && !/^[a-z0-9]+(?:-[a-z0-9]+)*$/i.test(value)) return text.slug;
            if (field.name === 'Form.TagsText' && value.split(/[,\r\n]/).some(tag => tag.trim().length > 100)) return text.tags;
            if (field.hasAttribute('data-st-password-policy')) {
                if (value.length < policy.length) return format(text.minimum, policy.length);
                for (const [key, regex] of [['upper', /[A-Z]/], ['lower', /[a-z]/], ['digit', /[0-9]/], ['symbol', /[^a-zA-Z0-9]/]])
                    if (policy[key] && !regex.test(value)) return text[key];
                if (new Set(value).size < policy.unique) return format(text.unique, policy.unique);
            }
            return '';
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
            const invalid = form.querySelector('[aria-invalid="true"]');
            summary.hidden = !invalid;
            summary.textContent = invalid ? text.summary : '';
        }
        fields.forEach(field => {
            field.addEventListener('blur', () => { touched.add(field); validate(field); if (submitted) refreshSummary(); });
            field.addEventListener('input', () => {
                if (submitted || touched.has(field)) validate(field);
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
        if (serverError) { submitted = true; refreshSummary(); serverError.focus(); }
    }
})();
