(() => {
    let chart, selectedMetric = 0;
    function render() {
        chart?.destroy();
        chart = null;
        const source = document.getElementById('st-admin-stats-data');
        const canvas = document.querySelector('[data-st-stats-chart]');
        if (!source || !canvas || !window.Chart) return;
        const data = JSON.parse(source.textContent);
        selectedMetric = Math.max(0, Math.min(selectedMetric, data.series.length - 1));
        const select = document.querySelector('[data-st-stats-metric]');
        select.value = String(selectedMetric);
        const metric = selectedMetric;
        const style = getComputedStyle(document.documentElement);
        const foreground = style.getPropertyValue('--bs-body-color').trim();
        const brand = style.getPropertyValue('--st-brand-strong').trim();
        chart = new Chart(canvas, {
            type: 'bar',
            data: { labels: data.labels, datasets: [{ label: data.names[metric], data: data.series[metric], backgroundColor: brand }] },
            options: {
                responsive: true, maintainAspectRatio: false, animation: false,
                plugins: { legend: { display: false } },
                scales: { x: { ticks: { color: foreground, maxTicksLimit: 8 } }, y: { beginAtZero: true, ticks: { color: foreground, precision: 0 } } }
            }
        });
    }
    document.addEventListener('change', event => { if (event.target.matches('[data-st-stats-metric]')) { selectedMetric = Number(event.target.value); render(); } });
    document.addEventListener('st:results-updated', render);
    new MutationObserver(render).observe(document.documentElement, { attributes: true, attributeFilter: ['data-bs-theme'] });
    render();
})();
