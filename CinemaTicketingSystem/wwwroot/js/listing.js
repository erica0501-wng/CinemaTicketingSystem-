// ============================================================================
// Listing pages /Movie and /Cinema/List — tab bar + "Filter By" panel
// (PIC: Erica Wong Xiao Yun)
// The AJAX reload itself is done by cinema.js (form#filter submit -> #list).
// Chips are checkboxes / radios, so the form sends e.g. ?genre=1&genre=3.
// ============================================================================
(() => {
    const $form = $('#filter');
    if (!$form.length) return;

    const submit = () => $form.trigger('submit');

    // Tabs: set a hidden field and apply immediately
    //   <button class="ml-tab" data-name="status" data-value="Now Showing">
    $form.on('click', '.ml-tab', e => {
        const t = e.currentTarget.dataset;
        $form.find('.ml-tab').removeClass('active');
        $(e.currentTarget).addClass('active');
        $form.find(`[name="${t.name}"]`).val(t.value);
        submit();
    });

    // Reset: clear chips + keyword in the panel, sort back to Default, reload
    $('#ml-reset').on('click', () => {
        $form.find('.ml-chips input[type=checkbox]').prop('checked', false);
        $form.find('[name=sort][value=latest]').prop('checked', true);
        $form.find('.ml-panel input[type=search]').val('');
        submit();
    });

    // Update the number on "Filter By"; close the panel after "Search"
    $form.on('submit', e => {
        const $sort = $form.find('[name=sort]:checked');
        const n = $form.find('.ml-chips input[type=checkbox]:checked').length +
                  ($sort.length && $sort.val() != 'latest' ? 1 : 0) +
                  ($form.find('.ml-panel input[type=search]').val() ? 1 : 0);

        $form.find('.ml-count').text(n).attr('hidden', n == 0);
        $form.find('.ml-filter-btn').toggleClass('has', n > 0);

        if (e.originalEvent?.submitter?.type == 'submit') {
            bootstrap.Collapse.getOrCreateInstance('#ml-panel', { toggle: false }).hide();
        }
    });
})();
