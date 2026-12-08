// ============================================================================
// Cinema showtimes page /Cinema/Showtimes (PIC: Erica Wong Xiao Yun)
//   Sidebar     -> load the cinema's movies & showtimes with AJAX
//   Date strip  -> show only showtimes on that day
//   Filter by   -> genre / language / rating / sort (done in the browser)
// ============================================================================
(() => {
    // Date strip sticks right under the (sticky) site header
    const setHeader = () => document.documentElement.style.setProperty('--md-header', ($('.site-header').outerHeight() || 0) + 'px');
    setHeader();
    $(window).on('resize', setHeader);

    let date = $('.md-date.active').data('date');

    // Applied filter (changed only when "Apply" is clicked)
    let filter = { genre: [], language: [], rating: [], sort: 'default' };

    // ------------------------------------------------------------------------
    // Show / hide / sort movie rows of the current panel
    // ------------------------------------------------------------------------
    function render() {
        const $panel = $('#cl-panel');
        const $list = $panel.find('.cl-movies');
        const $movies = $list.children('.cl-movie');

        // Dates with no showtime at this cinema are faded
        $('.md-date').each((i, el) => {
            $(el).toggleClass('empty', $panel.find(`.md-time[data-date="${el.dataset.date}"]`).length == 0);
        });

        $movies.each((i, el) => {
            const $m = $(el);
            const d = el.dataset;
            const match = (filter.genre.length == 0 || filter.genre.includes(d.genre)) &&
                          (filter.language.length == 0 || filter.language.includes(d.language)) &&
                          (filter.rating.length == 0 || filter.rating.includes(d.rating));

            $m.find('.md-time').each((j, t) => $(t).toggle(t.dataset.date == date));
            $m.find('.cl-hall').each((j, h) => $(h).toggle($(h).find(`.md-time[data-date="${date}"]`).length > 0));

            const first = $m.find(`.md-time[data-date="${date}"]`).first().data('start');
            $m.attr('data-first', first ?? 9999);
            $m.toggle(match && first != null);
        });

        // Sort
        const rows = $movies.get();
        if (filter.sort == 'latest') rows.sort((a, b) => b.dataset.release - a.dataset.release);
        else if (filter.sort == 'earliest') rows.sort((a, b) => a.dataset.first - b.dataset.first);
        else rows.sort((a, b) => a.dataset.index - b.dataset.index);
        $list.append(rows);

        $panel.find('.cl-none').attr('hidden', $movies.filter(':visible').length > 0);

        // Number of active filters on the "Filter By" button
        const n = filter.genre.length + filter.language.length + filter.rating.length + (filter.sort != 'default' ? 1 : 0);
        $panel.find('.cl-filter-count').text(n).attr('hidden', n == 0);
    }

    // Remember the original (A-Z) order for "Default" sort
    const index = () => $('#cl-panel .cl-movie').each((i, el) => el.dataset.index = i);

    // ------------------------------------------------------------------------
    // Date strip
    // ------------------------------------------------------------------------
    $('.md-date').on('click', e => {
        $('.md-date').removeClass('active');
        $(e.currentTarget).addClass('active');
        date = e.currentTarget.dataset.date;
        render();
    });

    // ------------------------------------------------------------------------
    // Sidebar: load another cinema (AJAX), keep the URL shareable
    // ------------------------------------------------------------------------
    $('.md-cinema').on('click', e => {
        e.preventDefault();
        const a = e.currentTarget;

        $('.md-cinema').removeClass('active');
        $(a).addClass('active');
        history.replaceState(null, '', a.href);

        $('#cl-panel').addClass('loading').load(a.href, () => {
            $('#cl-panel').removeClass('loading');
            index();
            render();
            if (window.innerWidth < 992) $('#cl-panel')[0].scrollIntoView({ behavior: 'smooth' });
        });
    });

    // Favourite heart (visual only)
    $('.md-cinema i').on('click', e => {
        e.preventDefault();
        e.stopPropagation();
        $(e.currentTarget).toggleClass('bi-heart bi-heart-fill');
    });

    // ------------------------------------------------------------------------
    // Filter panel
    // ------------------------------------------------------------------------
    const $f = $('#cl-filter');

    // Genre chips: multi-select. Sort chips: single-select.
    $f.on('click', '[data-group="genre"] .cl-chip', e => $(e.currentTarget).toggleClass('active'));
    $f.on('click', '[data-group="sort"] .cl-chip', e => {
        $(e.currentTarget).addClass('active').siblings().removeClass('active');
    });

    // Show the applied filter again when the panel is opened
    $f.on('show.bs.offcanvas', () => {
        $f.find('[data-group="genre"] .cl-chip').each((i, el) => $(el).toggleClass('active', filter.genre.includes(el.dataset.value)));
        $f.find('[data-group="sort"] .cl-chip').each((i, el) => $(el).toggleClass('active', el.dataset.value == filter.sort));
        $f.find('[data-group="language"] input').each((i, el) => el.checked = filter.language.includes(el.value));
        $f.find('[data-group="rating"] input').each((i, el) => el.checked = filter.rating.includes(el.value));
    });

    $('#cl-apply').on('click', () => {
        filter = {
            genre: $f.find('[data-group="genre"] .cl-chip.active').map((i, el) => el.dataset.value).get(),
            language: $f.find('[data-group="language"] input:checked').map((i, el) => el.value).get(),
            rating: $f.find('[data-group="rating"] input:checked').map((i, el) => el.value).get(),
            sort: $f.find('[data-group="sort"] .cl-chip.active').data('value') || 'default',
        };
        bootstrap.Offcanvas.getOrCreateInstance($f[0]).hide();
        render();
    });

    $('#cl-reset').on('click', () => {
        $f.find('.cl-chip').removeClass('active');
        $f.find('[data-group="sort"] .cl-chip[data-value="default"]').addClass('active');
        $f.find('input[type="checkbox"]').prop('checked', false);
    });

    // Info icon -> scroll to cinema details
    $(document).on('click', '.cl-info', e => {
        e.preventDefault();
        document.getElementById('cl-details')?.scrollIntoView({ behavior: 'smooth' });
    });

    if ($('#cl-panel').length) {
        index();
        render();
    }
})();
