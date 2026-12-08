// ============================================================================
// Movie / Cinema / Showtime modules (PIC: Erica Wong Xiao Yun)
// 1. Custom client-side validation for [TodayOrLater]
// 2. Generic AJAX list: <form id="filter"> + <div id="list"> (partial view)
//    - search (typing), filters (select / date), sort (th), paging
// ============================================================================

// 1. [TodayOrLater] -> data-val-todayorlater
if ($.validator && $.validator.unobtrusive) {
    $.validator.addMethod('todayorlater', value => {
        if (!value) return true;
        const today = new Date();
        today.setHours(0, 0, 0, 0);
        return new Date(value + 'T00:00:00') >= today;
    });
    $.validator.unobtrusive.adapters.addBool('todayorlater');
}

// 2. AJAX list
(() => {
    const filter = $('#filter');
    const list = $('#list');
    if (!filter.length || !list.length) return;

    let request = null;

    function reload() {
        const url = filter.attr('action') + '?' + filter.serialize();

        request?.abort();   // ignore older, slower responses
        list.addClass('loading');

        request = $.ajax({ url, headers: { 'X-Requested-With': 'XMLHttpRequest' } })
            .done(html => {
                list.html(html);
                // Keep URL in sync so refresh / Back returns to the same view
                history.replaceState(null, '', url);
            })
            .always(() => list.removeClass('loading'));
    }

    function firstPage() {
        filter.find('[name=page]').val(1);
    }

    // Search: wait until the user stops typing
    let timer;
    filter.on('input', 'input[type=search]', () => {
        clearTimeout(timer);
        timer = setTimeout(() => { firstPage(); reload(); }, 300);
    });

    // Filters
    filter.on('change', 'select, input[type=date]', () => {
        firstPage();
        reload();
    });

    // Clear all filters
    filter.on('click', '[data-clear]', e => {
        e.preventDefault();
        filter.find('input[type=search], input[type=date], select:not([data-keep])').val('');
        firstPage();
        reload();
    });

    // Enter key -> no full page submit
    filter.on('submit', e => {
        e.preventDefault();
        firstPage();
        reload();
    });

    // Sort by column
    list.on('click', '[data-sort]', e => {
        e.preventDefault();
        const a = e.currentTarget.dataset;
        filter.find('[name=sort]').val(a.sort);
        filter.find('[name=dir]').val(a.dir);
        firstPage();
        reload();
    });

    // Paging
    list.on('click', '[data-page]', e => {
        e.preventDefault();
        if ($(e.currentTarget).parent().hasClass('disabled')) return;
        filter.find('[name=page]').val(e.currentTarget.dataset.page);
        reload();
        $('html, body').animate({ scrollTop: filter.offset().top - 80 }, 200);
    });
})();
