// Admin sidebar show / hide (remembered in the browser). Loaded only for Admin users.
(function () {
    var KEY = 'adminSidebarHidden';
    var root = document.documentElement;

    // apply immediately so the page does not flash
    if (localStorage.getItem(KEY) === '1') root.classList.add('admin-sidebar-hidden');

    document.addEventListener('DOMContentLoaded', function () {
        var btn = document.getElementById('admin-sidebar-toggle');
        if (!btn) return;
        btn.addEventListener('click', function () {
            var hidden = root.classList.toggle('admin-sidebar-hidden');
            localStorage.setItem(KEY, hidden ? '1' : '0');
        });
    });
})();
