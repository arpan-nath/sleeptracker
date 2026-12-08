// wwwroot/js/pages/equipment.js — amélioration progressive : filtres multi-catégories et bascule des j’aime.
// Sans JavaScript, tous les formulaires fonctionnent nativement.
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

    const errorEl = document.querySelector("[data-st-like-error]");
    document.querySelectorAll("form[data-st-like-form]").forEach((form) => {
        form.addEventListener("submit", async (event) => {
            event.preventDefault();
            const button = form.querySelector("button[type='submit']");
            if (!(button instanceof HTMLButtonElement) || button.disabled) return;
            button.disabled = true;
            if (errorEl) {
                errorEl.hidden = true;
                errorEl.textContent = "";
            }
            try {
                const response = await fetch(form.action, {
                    method: "POST",
                    body: new FormData(form),
                    headers: { Accept: "application/json" },
                    credentials: "same-origin"
                });
                if (!response.ok) throw new Error(`HTTP ${response.status}`);
                const data = await response.json();
                const liked = Boolean(data.liked);
                button.setAttribute("aria-pressed", liked ? "true" : "false");
                const label = liked ? button.dataset.stLabelUnlike : button.dataset.stLabelLike;
                if (label) button.setAttribute("aria-label", label);
                const countEl = button.querySelector("[data-st-like-count]");
                if (countEl && typeof data.likeCount === "number") {
                    countEl.textContent = String(data.likeCount);
                }
            } catch {
                if (errorEl) {
                    errorEl.textContent = form.dataset.stErrorMsg || "";
                    errorEl.hidden = !errorEl.textContent;
                }
            } finally {
                button.disabled = false;
            }
        });
    });
})();
