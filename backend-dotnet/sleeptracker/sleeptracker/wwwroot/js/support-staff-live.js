// wwwroot/js/support-staff-live.js — assistance (#109), côté support : nouvelles demandes et réponses en temps réel
// (hub /hubs/support, message « SupportQueueUpdated » : { requestId, open, reason }). Met à jour le compteur du menu
// d'administration et de l'onglet « Ouvertes », et signale le changement sur la liste ou le fil ouvert, avec un lien :
// la page n'est jamais rechargée d'office (réponse en cours de saisie). Sans SignalR, tout est à jour au prochain
// chargement : rien ne dépend de ce script.
(function () {
    "use strict";
    var badges = document.querySelectorAll("[data-st-support-queue-badge]");
    if (!badges.length) return;
    var reasons = ["created", "reply", "answered", "resolved"];

    function render(open) {
        badges.forEach(function (badge) {
            var count = badge.querySelector("[data-st-support-queue-count]");
            if (count) count.textContent = String(open);
            badge.hidden = open === 0;
        });
        document.querySelectorAll("[data-st-support-open-count]").forEach(function (count) { count.textContent = String(open); });
    }

    // Annonce dans la région role="status" toujours présente : texte puis lien vers la page à jour
    function announce(region, text, label, href) {
        region.textContent = "";
        var p = document.createElement("p");
        p.className = "st-status";
        p.textContent = text + " ";
        var link = document.createElement("a");
        link.href = href;
        link.textContent = label;
        p.appendChild(link);
        region.appendChild(p);
    }

    function onUpdate(update) {
        if (!update || typeof update.open !== "number" || update.open < 0 || reasons.indexOf(update.reason) < 0) return;
        render(update.open);

        var list = document.querySelector("[data-st-support-queue-notice]");
        if (list) {
            announce(list, list.getAttribute("data-text"), list.getAttribute("data-link"), list.getAttribute("data-href"));
            return;
        }
        // Fil ouvert : seulement s'il s'agit de cette demande (une nouvelle demande ne la concerne jamais)
        var thread = document.querySelector("[data-st-support-staff-thread]");
        if (!thread || update.reason === "created" || String(update.requestId) !== thread.getAttribute("data-st-support-staff-thread")) return;
        announce(thread, thread.getAttribute("data-" + update.reason + "-text"), thread.getAttribute("data-" + update.reason + "-link"),
            thread.getAttribute("data-href"));
    }

    function connect() {
        if (!window.signalR) return;
        var connection = new window.signalR.HubConnectionBuilder()
            .withUrl("/hubs/support")
            .withAutomaticReconnect()
            .configureLogging(window.signalR.LogLevel.Warning)
            .build();
        connection.on("SupportQueueUpdated", onUpdate);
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
