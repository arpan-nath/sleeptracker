// documentation/templates/footer/footer.js — animations du footer
// Dépendance : anime.js v4 (UMD, global « anime »), optionnel.
(function () {
    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    if (typeof window.anime === "undefined" || reduceMotion) return;

    // --- Icônes sociales : rebond au survol ---
    document.querySelectorAll(".st-social").forEach(icon =>
        icon.addEventListener("mouseenter", () => {
            window.anime.animate(icon, { translateY: [0, -4, 0], duration: 400, ease: "outQuad" });
        }));
})();
