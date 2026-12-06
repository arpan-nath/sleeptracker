// wwwroot/js/pages/equipment.js — filtres multi-catégories en amélioration progressive.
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
            if (event.target instanceof HTMLInputElement && event.target.type === "checkbox") {
                submit();
            }
        });

        const allLink = form.querySelector("[data-st-filter-all]");
        if (allLink) {
            allLink.addEventListener("click", (event) => {
                if (allLink.getAttribute("aria-current") === "true") {
                    event.preventDefault();
                }
            });
        }
    });
})();
