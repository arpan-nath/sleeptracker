// wwwroot/js/pages/articles.js — amélioration progressive : filtres Type/Tag, bascule des j’aime sans rechargement
// et compteur de caractères des commentaires. Sans JavaScript, tous les formulaires fonctionnent nativement.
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
                const textEl = button.querySelector("[data-st-like-text]");
                if (textEl) {
                    const nextText = liked ? button.dataset.stTextUnlike : button.dataset.stTextLike;
                    if (nextText) textEl.textContent = nextText;
                }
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

    const commentInput = document.querySelector("[data-st-comment-input]");
    const commentCounter = document.querySelector("[data-st-comment-counter]");
    if (commentInput instanceof HTMLTextAreaElement && commentCounter instanceof HTMLElement) {
        const template = commentCounter.dataset.stCounterTemplate || "{0} / {1}";
        const max = commentCounter.dataset.stCounterMax || "2000";
        const updateCounter = () => {
            commentCounter.textContent = template
                .replace("{0}", String(commentInput.value.length))
                .replace("{1}", max);
        };
        commentInput.addEventListener("input", updateCounter);
        updateCounter();
    }
})();
