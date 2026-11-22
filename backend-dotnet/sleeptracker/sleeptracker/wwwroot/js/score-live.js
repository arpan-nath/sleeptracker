// wwwroot/js/score-live.js — reçoit les scores recalculés (SignalR, message « ScoreUpdated ») et met à jour les
// éléments [data-st-score][data-st-date] de la page, sans rechargement. Tout est optionnel : sans la bibliothèque
// SignalR ou si la connexion est refusée, la page fonctionne comme avant.
(function () {
    const textBlock = document.getElementById("st-score-live-text");
    if (!textBlock || typeof window.signalR === "undefined") return;

    let text;
    try {
        text = JSON.parse(textBlock.textContent);
    } catch {
        return;
    }
    const live = document.querySelector("[data-st-score-live]");

    // Valeur affichée : « 85/100 », ou « Pas encore calculé » quand le score n'existe pas (ou plus)
    function render(element, value) {
        if (value === null || value === undefined) {
            const pending = document.createElement("span");
            pending.className = "st-entry__pending";
            pending.textContent = text.pending;
            element.replaceChildren(pending);
            return;
        }
        const max = document.createElement("small");
        max.textContent = "/100";
        element.replaceChildren(document.createTextNode(String(value)), max);
    }

    function announce() {
        if (!live) return;
        // Vider puis remplir : un même texte répété est annoncé à nouveau
        live.textContent = "";
        window.setTimeout(() => { live.textContent = text.updated; }, 50);
    }

    function apply(scores) {
        if (!Array.isArray(scores)) return;
        let changed = false;
        for (const score of scores) {
            const elements = document.querySelectorAll(`[data-st-score][data-st-date="${CSS.escape(String(score.date))}"]`);
            for (const element of elements) {
                const value = element.dataset.stScore === "habit" ? score.habitScore : score.totalScore;
                render(element, value);
                element.dataset.stUpdatedAt = score.calculatedAt;
                changed = true;
            }
        }
        if (changed) {
            announce();
            document.dispatchEvent(new CustomEvent("st:score-updated", { detail: scores }));
        }
    }

    const connection = new window.signalR.HubConnectionBuilder()
        .withUrl(text.hubUrl)
        .withAutomaticReconnect()
        .configureLogging(window.signalR.LogLevel.Warning)
        .build();
    connection.on("ScoreUpdated", apply);

    connection.start().catch(() => {
        /* hub injoignable ou connexion refusée : la page garde les scores chargés */
    });
})();
