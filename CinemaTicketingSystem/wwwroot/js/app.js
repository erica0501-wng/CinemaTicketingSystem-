// ============================================================================
// Shared site scripts (jQuery). Put module-specific scripts in a separate
// file (e.g. /js/seat.js) and include it with @section foot { ... }
// ============================================================================

// All tabs share one login cookie. When another tab logs in / out / switches
// user, reload this tab so it does not keep showing the old user (e.g. a
// Member page whose next click would open as Admin).
(() => {
    const me = $('meta[name=login-user]').attr('content') ?? '';
    try { localStorage.setItem('login-user', me); } catch { }
    window.addEventListener('storage', e => {
        if (e.key === 'login-user' && e.newValue !== me) location.reload();
    });
})();

// Auto hide flash message (TempData["Info"])
setTimeout(() => $('#info').fadeOut(), 5000);

// Navigate on click:  <tr data-get="/Movie/Detail/1">
$(document).on('click', '[data-get]', e => {
    e.preventDefault();
    location = e.currentTarget.dataset.get;
});

// POST on click:  <button data-post="/Movie/Delete/1" data-confirm="Delete?">
$(document).on('click', '[data-post]', e => {
    e.preventDefault();
    const el = e.currentTarget;
    if (el.dataset.confirm && !confirm(el.dataset.confirm)) return;

    const token = $('input[name=__RequestVerificationToken]').first().val();
    const f = $('<form method="post">').attr('action', el.dataset.post);
    if (token) f.append($('<input type="hidden" name="__RequestVerificationToken">').val(token));
    f.appendTo(document.body).trigger('submit');
});

// Confirm before submit:  <form data-confirm="Are you sure?">
$(document).on('submit', 'form[data-confirm]', e => {
    if (!confirm(e.currentTarget.dataset.confirm)) e.preventDefault();
});

// Photo preview:  <input type="file" data-preview="#img">
$(document).on('change', 'input[type=file][data-preview]', e => {
    const input = e.currentTarget;
    const img = $(input.dataset.preview);
    const f = input.files[0];

    if (f && f.type.startsWith('image/')) {
        img.attr('src', URL.createObjectURL(f));
    }
});

// Back button (top-left of every page, see _Layout.cshtml):
// return to the previous page of this site, otherwise go to the homepage
$(document).on('click', '[data-back]', e => {
    let fromThisSite = false;
    try { fromThisSite = new URL(document.referrer).origin === location.origin; } catch { }

    if (fromThisSite && history.length > 1) {
        e.preventDefault();
        history.back();
    }
});
