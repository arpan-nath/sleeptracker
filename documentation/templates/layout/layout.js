// documentation/templates/layout/layout.js — interactions du header/footer (thème, langue, animations)
// Dépendances : bootstrap.bundle.min.js (dropdown, collapse) et anime.js v4 (UMD, global « anime »).
(function () {
    const root = document.documentElement;
    const THEME_KEY = "st-theme";
    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

    // anime.js est optionnel : sans lui (ou avec « réduire les animations »), tout fonctionne sans animation
    const hasAnime = typeof window.anime !== "undefined" && !reduceMotion;
    const animate = (targets, params) => hasAnime && window.anime.animate(targets, params);
    const stagger = (value) => (hasAnime ? window.anime.stagger(value) : 0);

    // --- Thème clair/sombre (Bootstrap 5.3 : data-bs-theme) ---
    // Deux boutons : un dans la barre (≥ sm), un dans le menu burger (< sm)
    const themeBtns = document.querySelectorAll("[data-st-theme-toggle]");
    let fadeTimer;
    function applyTheme(theme) {
        root.setAttribute("data-bs-theme", theme);
        themeBtns.forEach(btn => btn.setAttribute("aria-pressed", String(theme === "dark")));
    }
    applyTheme(root.getAttribute("data-bs-theme") || "light");

    themeBtns.forEach(themeBtn => themeBtn.addEventListener("click", () => {
        const next = root.getAttribute("data-bs-theme") === "dark" ? "light" : "dark";

        // Fondu des couleurs pendant le changement (sauf si « réduire les animations »)
        if (!reduceMotion) {
            root.classList.add("st-theme-fading");
            clearTimeout(fadeTimer);
            fadeTimer = setTimeout(() => root.classList.remove("st-theme-fading"), 350);
        }
        applyTheme(next);
        try { localStorage.setItem(THEME_KEY, next); } catch { /* stockage indisponible */ }
        animate(themeBtn.querySelectorAll("svg"), {
            rotate: { from: -90, to: 0 },
            scale: { from: 0.6, to: 1 },
            duration: 450,
            ease: "outBack"
        });
    }));

    // --- Langue : soumission automatique ---
    document.querySelectorAll("[data-st-autosubmit]").forEach(select =>
        select.addEventListener("change", () => select.form.submit()));

    // --- Menu utilisateur : éléments qui apparaissent en cascade ---
    document.querySelectorAll(".st-header .dropdown").forEach(dd =>
        dd.addEventListener("shown.bs.dropdown", () => {
            animate(dd.querySelectorAll(".dropdown-item"), {
                opacity: { from: 0, to: 1 },
                translateY: { from: -6, to: 0 },
                duration: 260,
                delay: stagger(40),
                ease: "outQuad"
            });
        }));

    // --- Menu mobile : liens en cascade à l'ouverture ---
    document.getElementById("st-nav")?.addEventListener("show.bs.collapse", e => {
        animate(e.target.querySelectorAll(".nav-item"), {
            opacity: { from: 0, to: 1 },
            translateX: { from: -12, to: 0 },
            duration: 300,
            delay: stagger(35),
            ease: "outQuad"
        });
    });

    // --- Logo : petit balancement de la lune au survol ---
    const logo = document.querySelector("[data-st-logo]");
    logo?.closest("a")?.addEventListener("mouseenter", () => {
        animate(logo.querySelector("svg"), {
            rotate: [0, -18, 10, 0],
            duration: 700,
            ease: "inOutSine"
        });
    });

    // --- Icônes sociales : rebond au survol ---
    document.querySelectorAll(".st-social").forEach(icon =>
        icon.addEventListener("mouseenter", () => {
            animate(icon, { translateY: [0, -4, 0], duration: 400, ease: "outQuad" });
        }));

    // --- Ombre du header au défilement ---
    const header = document.querySelector("[data-st-header]");
    const onScroll = () => header?.classList.toggle("is-scrolled", window.scrollY > 4);
    window.addEventListener("scroll", onScroll, { passive: true });
    onScroll();
})();
