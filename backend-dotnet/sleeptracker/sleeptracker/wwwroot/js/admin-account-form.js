// Le serveur applique la même règle : les rôles administratifs seuls ne créent pas de profil personnel.
(() => {
    const profile = document.querySelector('[data-st-personal-profile]');
    const roles = [...document.querySelectorAll('[data-st-account-role]')];
    if (!profile || !roles.length) return;
    function update() {
        const personal = roles.some(role => role.checked && (role.value === 'User' || role.value === 'Redacteur'));
        profile.hidden = !personal;
        profile.disabled = !personal;
        profile.querySelectorAll('input, select, textarea').forEach(field => field.required = personal);
    }
    roles.forEach(role => role.addEventListener('change', update));
    update();
})();
