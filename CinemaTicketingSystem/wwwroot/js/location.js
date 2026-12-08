// ============================================================================
// Header: preferred state/area picker (PIC: Erica Wong Xiao Yun)
// The choice is saved in the "Location" cookie and read on the server with
// hp.GetLocation() to filter cinemas, showtimes and movies.
// Default (no cookie yet) = Kuala Lumpur.
//   Remember ticked   -> cookie kept for 1 year
//   Remember unticked -> cookie until the browser is closed
// Other pages can change it too:  window.setLocation('Penang')  /  ('all')
//   (e.g. the "Regions" dropdown on the movie detail page)
// ============================================================================
(() => {
    const modal = document.getElementById('location-modal');
    if (!modal) return;

    let selected = $(modal).find('.location-item.active').attr('data-value') || 'all';

    // Save the cookie. "LocationRemember" keeps the 1-year choice when the
    // location is changed later from another page.
    function saveCookie(value, remember) {
        const age = remember ? '; max-age=31536000' : '';
        document.cookie = `Location=${encodeURIComponent(value)}; path=/; SameSite=Lax` + age;
        document.cookie = remember ? 'LocationRemember=1; path=/; SameSite=Lax; max-age=31536000'
                                   : 'LocationRemember=; path=/; SameSite=Lax; max-age=0';
    }

    // Change the location without reloading: cookie + header button + modal
    window.setLocation = value => {
        value = value || 'all';
        selected = value;
        saveCookie(value, document.cookie.split('; ').includes('LocationRemember=1'));

        $('.location-btn').empty()
            .append('<i class="bi bi-geo-alt-fill"></i> ')
            .append(document.createTextNode(value == 'all' ? 'All States/Areas' : value));

        $(modal).find('.location-item').removeClass('active')
            .filter((i, el) => el.dataset.value == value).addClass('active');
    };

    $(modal).on('click', '.location-item', e => {
        $(modal).find('.location-item').removeClass('active');
        $(e.currentTarget).addClass('active');
        selected = e.currentTarget.dataset.value;
    });

    // Double click = choose and confirm
    $(modal).on('dblclick', '.location-item', () => $('#location-confirm').trigger('click'));

    $('#location-confirm').on('click', () => {
        saveCookie(selected, $('#location-remember').is(':checked'));
        window.location.reload();
    });

    // Scroll the selected item into view when opened
    modal.addEventListener('shown.bs.modal', () => {
        modal.querySelector('.location-item.active')?.scrollIntoView({ block: 'nearest' });
    });
})();
