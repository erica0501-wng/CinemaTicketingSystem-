// ============================================================================
// Homepage (PIC: Erica Wong Xiao Yun)
// - Now Showing / Coming Soon tabs
// - Auto-sliding poster carousel with arrows (pauses on hover), loops back
// - Click a card -> movie detail (links inside the card work normally)
// ============================================================================
(() => {
    const AUTO_MS = 3500;

    // Tabs
    $('.showtime-tabs').on('click', '[data-tab]', e => {
        const btn = e.currentTarget;
        $('.showtime-tabs [data-tab]').removeClass('active');
        $(btn).addClass('active');

        $('[data-tab-panel]').addClass('d-none');
        const panel = $(`[data-tab-panel="${btn.dataset.tab}"]`).removeClass('d-none');
        $('#view-all').attr('href', btn.dataset.all);

        panel[0].querySelector('.car-track').scrollLeft = 0;
        panel.trigger('car:update');
    });

    // Carousel
    $('.car').each((_, wrap) => {
        const track = wrap.querySelector('.car-track');
        let paused = false;

        // Width of one card + gap
        function step() {
            const card = track.querySelector('.show-card');
            const gap = parseFloat(getComputedStyle(track).columnGap) || 0;
            return card ? card.offsetWidth + gap : 300;
        }

        function move(dir) {
            const max = track.scrollWidth - track.clientWidth;
            if (max <= 5) return;

            if (dir > 0 && track.scrollLeft >= max - 5) {
                track.scrollTo({ left: 0, behavior: 'smooth' });          // loop to start
            }
            else if (dir < 0 && track.scrollLeft <= 5) {
                track.scrollTo({ left: max, behavior: 'smooth' });        // loop to end
            }
            else {
                track.scrollBy({ left: dir * step(), behavior: 'smooth' });
            }
        }

        // Hide arrows when all posters fit on screen
        function update() {
            wrap.classList.toggle('no-scroll', track.scrollWidth - track.clientWidth <= 5);
        }

        $(wrap).find('.prev').on('click', () => move(-1));
        $(wrap).find('.next').on('click', () => move(1));
        $(wrap).on('mouseenter', () => paused = true)
               .on('mouseleave', () => paused = false)
               .on('car:update', update);

        // Pause while the user is swiping on touch screens
        track.addEventListener('touchstart', () => paused = true, { passive: true });
        track.addEventListener('touchend', () => setTimeout(() => paused = false, 4000), { passive: true });

        setInterval(() => {
            // Only the visible tab, and only when the browser tab is active
            if (!paused && !document.hidden && wrap.offsetParent) move(1);
        }, AUTO_MS);

        $(window).on('resize', update);
        $(window).on('load', update);
        update();
    });

    // Card click -> movie detail
    $(document).on('click', '.show-card', e => {
        if ($(e.target).closest('a').length) return;
        window.location.href = e.currentTarget.dataset.href;
    });
})();
