// Les tableaux gardent toutes leurs lignes si le script ne se charge pas.
(function () {
    const tableSelector = "[data-st-paged-table]";
    const pageSize = 10;

    function show(table, requestedPage) {
        const rows = Array.from(table.querySelector("tbody")?.rows ?? []);
        if (rows.length <= pageSize) return;

        const pager = table.querySelector("[data-st-table-pagination]");
        const pageCount = Math.ceil(rows.length / pageSize);
        const page = Math.min(Math.max(requestedPage, 1), pageCount);
        const start = (page - 1) * pageSize;

        rows.forEach((row, index) => { row.hidden = index < start || index >= start + pageSize; });
        table.dataset.stTablePage = String(page);

        pager.querySelector("[data-st-table-step='-1']").setAttribute("aria-disabled", String(page === 1));
        pager.querySelector("[data-st-table-step='1']").setAttribute("aria-disabled", String(page === pageCount));
        pager.querySelector("[data-st-page-status]").textContent = pager.dataset.stPageLabel
            .replace("{0}", page).replace("{1}", pageCount);
        pager.hidden = false;
    }

    function init(root) {
        for (const table of root.querySelectorAll(tableSelector)) {
            if (!table.hasAttribute("data-st-table-page")) show(table, 1);
        }
    }

    document.addEventListener("click", (event) => {
        const button = event.target.closest("[data-st-table-step]");
        if (!button || button.getAttribute("aria-disabled") === "true") return;
        const table = button.closest(tableSelector);
        show(table, Number(table.dataset.stTablePage) + Number(button.dataset.stTableStep));
    });

    window.stTablePagination = { init, show };
})();
