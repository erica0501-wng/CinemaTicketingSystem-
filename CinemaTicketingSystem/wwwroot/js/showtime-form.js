// ============================================================================
// Module 5: Showtime form (PIC: Erica Wong Xiao Yun)
// - Cinema -> load its halls (AJAX, JSON)
// - Quick time buttons
// - Live hall availability / clash check (AJAX) + calculated end time
// ============================================================================
(() => {
    const form = $('#showtime-form');
    const id = form.find('[name=Id]').val();
    const cinema = $('#CinemaId');
    const hall = $('#HallId');
    const movie = $('#MovieId');
    const date = $('#Date');
    const time = $('#Time');
    const clash = $('#clash');

    // Load halls of the selected cinema
    cinema.on('change', () => {
        hall.html('<option value="">-- Select --</option>');
        if (!cinema.val()) return check();

        $.getJSON('/Showtime/Halls', { cinemaId: cinema.val() })
            .done(list => {
                list.forEach(h => hall.append($('<option>').val(h.id).text(h.name)));
                if (list.length === 1) hall.val(list[0].id);
                check();
            });
    });

    // Quick pick time
    $('#quick-times').on('click', '[data-time]', e => {
        time.val(e.currentTarget.dataset.time).trigger('change');
        time.valid?.();
    });

    // Movie not released yet -> earliest date = release date
    movie.on('change', () => {
        const release = movie.find(':selected').data('release');
        const d = new Date();   // local date (toISOString() is UTC -> yesterday before 8am in MY)
        const today = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
        const min = release && release > today ? release : today;
        date.attr('min', min);
        if (date.val() && date.val() < min) date.val(min).trigger('change');
    });

    // Live clash check
    let request = null;

    function check() {
        const data = {
            id: id || 0,
            hallId: hall.val(),
            movieId: movie.val(),
            date: date.val(),
            time: time.val(),
        };

        if (!data.hallId || !data.movieId || !data.date || !data.time) {
            clash.addClass('d-none');
            return;
        }

        request?.abort();
        request = $.getJSON('/Showtime/CheckClash', data)
            .done(res => {
                if (!res.message) return clash.addClass('d-none');
                clash.removeClass('d-none alert-secondary alert-success alert-danger')
                     .addClass(res.ok ? 'alert-success' : 'alert-danger')
                     .html(`<i class="bi ${res.ok ? 'bi-check-circle' : 'bi-x-circle'}"></i> `)
                     .append(document.createTextNode(res.message));
            });
    }

    hall.add(movie).add(date).add(time).on('change', check);
    movie.trigger('change');
    check();
})();
