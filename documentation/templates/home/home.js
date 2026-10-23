// documentation/templates/home/home.js — animations de la page d'accueil (apparition au défilement, compteurs)
// Dépendances : anime.js v4 (UMD, global « anime ») et ../layout/layout.js.
// Sans anime.js (ou avec « réduire les animations »), le contenu reste affiché tel quel.
(function () {
    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const hasAnime = typeof window.anime !== "undefined" && !reduceMotion;
    if (!hasAnime || !("IntersectionObserver" in window)) return;

    const { animate, stagger } = window.anime;

    // --- Apparition des blocs quand ils entrent dans l'écran ---
    // Les éléments déjà visibles au chargement (hero) apparaissent en cascade tout de suite.
    const revealables = [...document.querySelectorAll("[data-st-reveal]")];
    revealables.forEach(el => { el.style.opacity = "0"; });

    const revealObserver = new IntersectionObserver(entries => {
        const visible = entries.filter(e => e.isIntersecting).map(e => e.target);
        if (!visible.length) return;
        visible.forEach(el => revealObserver.unobserve(el));
        animate(visible, {
            opacity: { from: 0, to: 1 },
            translateY: { from: 18, to: 0 },
            duration: 650,
            delay: stagger(90),
            ease: "outQuad"
        });
    }, { rootMargin: "0px 0px -8% 0px" });
    revealables.forEach(el => revealObserver.observe(el));

    // --- Compteurs de la bande de chiffres ---
    const format = new Intl.NumberFormat("fr-CA");
    const countObserver = new IntersectionObserver(entries => {
        entries.filter(e => e.isIntersecting).forEach(({ target: el }) => {
            countObserver.unobserve(el);
            const end = Number(el.dataset.stCount);
            const suffix = el.dataset.stSuffix || "";
            const counter = { value: 0 };
            animate(counter, {
                value: end,
                duration: 1400,
                ease: "outExpo",
                onUpdate: () => { el.textContent = format.format(Math.round(counter.value)) + suffix; }
            });
        });
    }, { threshold: 0.6 });
    document.querySelectorAll("[data-st-count]").forEach(el => countObserver.observe(el));
})();
