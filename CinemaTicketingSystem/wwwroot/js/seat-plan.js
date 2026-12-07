// ============================================================================
// Seat availability page /Movie/Seats/5 (PIC: Erica Wong Xiao Yun)
//   - zoom in / out / reset the seat plan
//   - refresh seat availability every 10 seconds (AJAX)
// ============================================================================
(() => {
    const $plan = $('#sp-plan');
    const $map = $('#seatmap');
    if (!$plan.length) return;

    // ---------------- Zoom ----------------
    let zoom = 100;

    function setZoom(z) {
        zoom = Math.min(200, Math.max(50, z));
        $plan.css('zoom', zoom / 100);      // CSS zoom keeps the layout scrollable
        $('#sp-zoom').text(zoom + '%');
    }

    $('#sp-in').on('click', () => setZoom(zoom + 10));
    $('#sp-out').on('click', () => setZoom(zoom - 10));
    $('#sp-reset').on('click', () => setZoom(100));

    // ---------------- Auto refresh ----------------
    setInterval(() => {
        if (document.hidden) return;
        $.ajax({ url: $map.data('url'), headers: { 'X-Requested-With': 'XMLHttpRequest' } })
            .done(html => $map.html(html).trigger('seatmap:refreshed'));
    }, 10000);
})();
