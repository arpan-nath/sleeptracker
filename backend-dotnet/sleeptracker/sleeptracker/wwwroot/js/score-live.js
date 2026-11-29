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

    const time = new Intl.DateTimeFormat(text.locale, { hour: "2-digit", minute: "2-digit" });

    // Valeur affichée : « 85/100 », ou « Pas encore calculé » quand le score n'existe pas (ou plus).
    // data-st-score-format="plain" : le nombre seul, ou « — » (pastilles où « /100 » ne tient pas).
    function render(element, value) {
        if (element.dataset.stScoreFormat === "plain") {
            element.textContent = value === null || value === undefined ? "—" : String(value);
            return;
        }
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

    // « Scores mis à jour. », ou « Score mis à jour à 07:42. » quand le texte attend une heure ({0})
    // Statut relu à chaque annonce : une page qui se redessine (tableau de bord) peut l'avoir remplacé ou ajouté
    function announce(calculatedAt) {
        const live = document.querySelector("[data-st-score-live]");
        if (!live) return;
        const date = new Date(calculatedAt);
        const message = text.updated.replace("{0}", Number.isNaN(date.getTime()) ? "" : time.format(date));
        // Vider puis remplir : un même texte répété est annoncé à nouveau
        live.textContent = "";
        window.setTimeout(() => { live.textContent = message; }, 50);
    }

    function apply(scores) {
        if (!Array.isArray(scores)) return;
        // Une page peut se redessiner elle-même (ex. tableau de bord) : elle le signale par preventDefault() et se charge
        // alors d'appliquer les valeurs et d'annoncer la mise à jour, une fois son contenu remplacé. Rien n'est donc
        // modifié ni annoncé ici : si sa relecture échoue, la page garde des valeurs cohérentes entre elles.
        const event = new CustomEvent("st:score-updated", { detail: scores, cancelable: true });
        if (!document.dispatchEvent(event)) return;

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
        if (changed && scores.length > 0) announce(scores[scores.length - 1].calculatedAt);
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
