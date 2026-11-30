// wwwroot/js/pages/articles.js — application immédiate des filtres Type et Tag en amélioration progressive.
// Sans JavaScript, le formulaire GET et le bouton « Appliquer les filtres » dans <noscript> fonctionnent tels quels.
(() => {
    document.querySelectorAll("form[data-st-auto-filter]").forEach((form) => {
        const submit = () => {
            const params = new URLSearchParams();
            for (const [key, value] of new FormData(form).entries()) {
                if (typeof value === "string" && value !== "") {
                    params.append(key, value);
                }
            }
            const action = form.getAttribute("action") || window.location.pathname;
            const query = params.toString();
            window.location.assign(query ? `${action}?${query}` : action);
        };

        form.addEventListener("change", (event) => {
            if (event.target instanceof HTMLInputElement || event.target instanceof HTMLSelectElement) {
                submit();
            }
        });
    });
})();
