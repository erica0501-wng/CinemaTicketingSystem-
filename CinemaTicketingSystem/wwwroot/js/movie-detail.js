// ============================================================================
// Movie detail page (PIC: Erica Wong Xiao Yun)
//   Date strip  -> show showtimes of that day only
//   Regions     -> show cinemas of one state/area only (default: header location)
//   Gallery     -> enlarge photo
// ============================================================================
(() => {
    // Date strip sticks right under the (sticky) site header
    const setHeader = () => document.documentElement.style.setProperty('--md-header', ($('.site-header').outerHeight() || 0) + 'px');
    setHeader();
    $(window).on('resize', setHeader);

    let date = $('.md-date.active').data('date');
    let region = $('.st-region-menu .active').data('region') ?? '';

    function render() {
        let shown = 0;

        $('.st-cinema').each((i, el) => {
            const $c = $(el);
            const $times = $c.find('.st-time');

            $times.each((j, t) => $(t).toggle(t.dataset.date == date));

            const visible = (region == '' || el.dataset.region == region) &&
                            $times.filter(`[data-date="${date}"]`).length > 0;
            $c.toggle(visible);
            if (visible) shown++;
        });

        $('.st-none').attr('hidden', shown > 0);

        // Fade dates that have no showtime in the selected region
        $('.md-date').each((i, el) => {
            const sel = region == '' ? '.st-cinema' : `.st-cinema[data-region="${region}"]`;
            $(el).toggleClass('empty', $(`${sel} .st-time[data-date="${el.dataset.date}"]`).length == 0);
        });
    }

    $('.md-date').on('click', e => {
        $('.md-date').removeClass('active');
        $(e.currentTarget).addClass('active');
        date = e.currentTarget.dataset.date;
        render();
    });

    // Regions dropdown
    $('.st-region-menu').on('click', '[data-region]', e => {
        region = e.currentTarget.dataset.region;
        $('.st-region-menu .dropdown-item').removeClass('active');
        $(e.currentTarget).addClass('active');
        $('.st-region-value').text(region || 'All');
        window.setLocation?.(region || 'all');   // keep the header location in sync (location.js)
        render();
    });

    // Favourite heart (visual only)
    $('.st-fav').on('click', e => $(e.currentTarget).toggleClass('on'));

    if ($('.st-cinema').length) render();

    // Photo gallery: close "More info", show large photo, then return
    $('.gallery img').on('click', e => {
        $('#photo-large').attr('src', e.currentTarget.src);
        bootstrap.Modal.getOrCreateInstance('#info-modal').hide();
        bootstrap.Modal.getOrCreateInstance('#photo-modal').show();
    });

    $('#photo-modal').on('hidden.bs.modal', () => bootstrap.Modal.getOrCreateInstance('#info-modal').show());
})();
