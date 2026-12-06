// Amélioration progressive : le formulaire fonctionne aussi sans JavaScript.
(() => {
    const source = document.getElementById("st-credits-text");
    if (!source) return;
    const text = JSON.parse(source.textContent);
    const referralLink = document.getElementById("st-referral-link");
    const copyReferral = document.querySelector("[data-st-copy-referral]");
    const referralStatus = document.querySelector("[data-st-referral-status]");
    if (referralLink && copyReferral && referralStatus && navigator.clipboard?.writeText) {
        copyReferral.hidden = false;
        copyReferral.addEventListener("click", async () => {
            try {
                await navigator.clipboard.writeText(referralLink.value);
                referralStatus.textContent = text.copied;
            } catch {
                referralLink.focus();
                referralLink.select();
                referralStatus.textContent = text.copyManually;
            }
        });
    }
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
