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
            updateBulk();   // table was replaced -> selection is cleared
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
filter.find('select').on('change', () => {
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

// ============================================================================
// Bulk actions (block / unblock / delete) and CSV export
// ============================================================================

function selectedIds() {
    return $('#list .row-check:checked').map((_, el) => el.value).get();
}

function updateBulk() {
    const n = selectedIds().length;
    const total = $('#list .row-check').length;

    $('#bulk').toggleClass('d-none', n === 0).toggleClass('d-flex', n > 0);
    $('#bulk-count').text(n);
    $('#check-all').prop('checked', total > 0 && n === total);
}

$('#list').on('change', '.row-check', updateBulk);

$('#list').on('change', '#check-all', e => {
    $('#list .row-check').prop('checked', e.currentTarget.checked);
    updateBulk();
});

$('#bulk').on('click', '[data-bulk]', e => {
    const action = e.currentTarget.dataset.bulk;
    const ids = selectedIds();
    if (ids.length === 0) return;

    const warn = action === 'delete' ? ' This cannot be undone.' : '';
    if (!confirm(`${action[0].toUpperCase() + action.slice(1)} ${ids.length} selected account(s)?${warn}`)) return;

    const token = $('input[name=__RequestVerificationToken]').first().val();
    const f = $('<form method="post" action="/User/Bulk">');
    f.append($('<input type="hidden" name="__RequestVerificationToken">').val(token));
    f.append($('<input type="hidden" name="action">').val(action));
    ids.forEach(id => f.append($('<input type="hidden" name="ids">').val(id)));
    f.appendTo(document.body).trigger('submit');
});

// Export the current search / status filter (all pages)
$('.export').on('click', e => {
    const a = e.currentTarget;
    const q = new URLSearchParams({
        role: a.dataset.role,
        format: a.dataset.format,
        search: filter.find('[name=search]').val(),
        status: filter.find('[name=status]').val(),
    });
    a.href = '/User/Export?' + q;
});
