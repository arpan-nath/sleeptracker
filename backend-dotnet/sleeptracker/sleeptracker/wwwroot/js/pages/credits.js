// Amélioration progressive : le formulaire fonctionne aussi sans JavaScript.
(() => {
    const source = document.getElementById("st-credits-text");
    if (!source) return;
    const text = JSON.parse(source.textContent);
    const forms = [...document.querySelectorAll("[data-st-checkout]")];
    const status = document.querySelector("[data-st-checkout-status]");
    let submitting = false;
    forms.forEach(form => form.addEventListener("submit", event => {
        if (submitting) { event.preventDefault(); return; }
        submitting = true;
        forms.forEach(item => {
            const button = item.querySelector("button[type=submit]");
            if (button && !button.disabled) { button.dataset.stRestore = "true"; button.disabled = true; }
        });
        if (status) status.textContent = text.redirecting;
    }));
    window.addEventListener("pageshow", () => {
        submitting = false;
        document.querySelectorAll("[data-st-restore]").forEach(button => {
            button.disabled = false;
            delete button.dataset.stRestore;
        });
        if (status) status.textContent = "";
    });
})();
