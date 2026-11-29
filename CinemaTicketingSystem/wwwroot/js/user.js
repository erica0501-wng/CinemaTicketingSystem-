// ============================================================================
// Module 2: Admin & Member Maintenance (PIC: Yong Qiyuan)
// AJAX search / filter / sort / paging for /User/Admins and /User/Members
// ============================================================================

const filter = $('#filter');

function reload() {
    const query = filter.serialize();
    const url = filter.attr('action') + '?' + query;

    $.ajax({ url, headers: { 'X-Requested-With': 'XMLHttpRequest' } })
        .done(html => {
            $('#list').html(html);
            // Keep the URL in sync so refresh / Back / block-unblock return to the same view
            history.replaceState(null, '', url);
        });
}

// Search (wait until the user stops typing)
let timer;
filter.find('[name=search]').on('input', () => {
    clearTimeout(timer);
    timer = setTimeout(() => {
        filter.find('[name=page]').val(1);
        reload();
    }, 300);
});

// Status filter
filter.find('[name=status]').on('change', () => {
    filter.find('[name=page]').val(1);
    reload();
});

// Enter key -> no full page submit
filter.on('submit', e => {
    e.preventDefault();
    reload();
});

// Sort by column
$('#list').on('click', '[data-sort]', e => {
    e.preventDefault();
    const a = e.currentTarget.dataset;
    filter.find('[name=sort]').val(a.sort);
    filter.find('[name=dir]').val(a.dir);
    filter.find('[name=page]').val(1);
    reload();
});

// Paging
$('#list').on('click', '[data-page]', e => {
    e.preventDefault();
    if ($(e.currentTarget).parent().hasClass('disabled')) return;
    filter.find('[name=page]').val(e.currentTarget.dataset.page);
    reload();
});
