// wwwroot/js/support-live.js — assistance (#109) : réponses du support en temps réel (hub /hubs/score, message
// « SupportUpdated » : { requestId, unread, reason }). Met à jour le compteur du menu du compte et de « Mon compte », et
// signale une nouvelle réponse sur le fil ouvert. Sans SignalR (script bloqué, connexion refusée), tout est à jour
// au prochain chargement : rien ne dépend de ce script.
(function () {
    "use strict";
    var badges = document.querySelectorAll("[data-st-support-badge]");
    if (!badges.length) return;
    var thread = document.querySelector("[data-st-support-thread]");

    function render(unread) {
        badges.forEach(function (badge) {
            var count = badge.querySelector("[data-st-support-count]");
            if (count) count.textContent = String(unread);
            badge.hidden = unread === 0;
        });
        document.querySelectorAll("[data-st-support-dot]").forEach(function (dot) { dot.hidden = unread === 0; });
        var toggle = document.querySelector("[data-st-support-toggle]");
        if (toggle) {
            var label = toggle.getAttribute(unread > 0 ? "data-st-support-unread-label" : "data-st-support-label");
            if (label) toggle.setAttribute("aria-label", label);
        }
    }

    function onUpdate(update) {
        if (!update || typeof update.unread !== "number" || update.unread < 0) return;
        render(update.unread);
        // Fil ouvert : annonce et lien pour afficher la nouvelle réponse ou la résolution (la page n'est jamais rechargée
        // d'office). Une simple lecture dans un autre onglet (reason « read ») n'annonce rien.
        var reason = update.reason === "reply" ? "reply" : update.reason === "resolved" ? "resolved" : null;
        if (reason && thread && String(update.requestId) === thread.getAttribute("data-st-support-thread")) {
            var notice = thread.querySelector("[data-st-support-notice]");
            if (notice) {
                notice.textContent = "";
                var text = document.createElement("p");
                text.className = "st-status";
                text.textContent = notice.getAttribute("data-" + reason + "-text") + " ";
                var link = document.createElement("a");
                link.href = notice.getAttribute("data-href");
                link.textContent = notice.getAttribute("data-" + reason + "-link");
                text.appendChild(link);
                notice.appendChild(text);
            }
        }
    }

    function connect() {
        if (!window.signalR) return;
        var connection = new window.signalR.HubConnectionBuilder()
            .withUrl("/hubs/score")
            .withAutomaticReconnect()
            .configureLogging(window.signalR.LogLevel.Warning)
            .build();
        connection.on("SupportUpdated", onUpdate);
        connection.start().catch(function () { /* compteur à jour au prochain chargement */ });
    }

    if (window.signalR) { connect(); return; }
    // Même bibliothèque que les scores en direct, chargée seulement ici et après la page
    var script = document.createElement("script");
    script.src = "https://cdn.jsdelivr.net/npm/@microsoft/signalr@8.0.7/dist/browser/signalr.min.js";
    script.crossOrigin = "anonymous";
    script.async = true;
    script.onload = connect;
    document.body.appendChild(script);
})();
