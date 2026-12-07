// ============================================================================
// Interactive seat selection on /Movie/Seats/5 (PIC: Loong Qian Xing)
//   - click available seats (couple seats are selected as a pair)
//   - bottom bar: seat types, seat codes, total price, Confirm - N ticket(s)
//   - keeps the selection when the seat plan auto-refreshes (seat-plan.js)
//   - guest: Confirm -> login -> back here with ?seats=1,2 pre-selected
// ============================================================================
(() => {
    const $bar = $('#sp-bar');
    if (!$bar.length) return;

    const $map = $('#seatmap');
    const max = +$bar.data('max');
    const selected = new Map();     // seat id -> { code, price, cat }

    const info = el => ({ code: el.dataset.code, price: +el.dataset.price, cat: el.dataset.cat });

    function render() {
        // Mark selected seats on the plan
        $map.find('.sp-seat').removeClass('selected');
        selected.forEach((v, id) => $map.find(`.sp-seat[data-id="${id}"]`).addClass('selected'));

        const list = [...selected.entries()];
        $bar.attr('hidden', list.length == 0);
        if (list.length == 0) return;

        // "Standard x 2, Couple x 2"
        const types = {};
        list.forEach(([, v]) => types[v.cat] = (types[v.cat] || 0) + 1);
        $('#sp-bar-types').text(Object.entries(types).map(([k, n]) => `${k.toUpperCase()} x ${n}`).join(', '));

        // "A3, A4" (row, then number)
        const codes = list.map(([, v]) => v.code)
                          .sort((a, b) => a.localeCompare(b, undefined, { numeric: true }));
        $('#sp-bar-codes').text(codes.join(', '));

        const total = list.reduce((sum, [, v]) => sum + v.price, 0);
        $('#sp-bar-total').text('RM ' + total.toFixed(2));
        $('#sp-bar-count').text(`${list.length} ticket(s)`);

        // Hidden inputs posted to /Booking/Hold
        $('#sp-bar-ids').html(list.map(([id]) => `<input type="hidden" name="seatIds" value="${id}">`).join(''));
    }

    // Click a seat (whole couple pair together)
    $map.on('click', '.sp-seat.free', e => {
        const $couple = $(e.currentTarget).closest('.sp-couple');
        const seats = ($couple.length ? $couple.find('.sp-seat') : $(e.currentTarget)).get();

        if (seats.some(el => !el.classList.contains('free'))) return;   // half of the pair is taken

        const isOn = selected.has(e.currentTarget.dataset.id);
        if (isOn) {
            seats.forEach(el => selected.delete(el.dataset.id));
        } else {
            if (selected.size + seats.length > max) {
                alert(`You can select at most ${max} seats.`);
                return;
            }
            seats.forEach(el => selected.set(el.dataset.id, info(el)));
        }
        render();
    });

    // After auto refresh: drop seats that were taken by someone else
    $map.on('seatmap:refreshed', () => {
        const lost = [];
        selected.forEach((v, id) => {
            if (!$map.find(`.sp-seat.free[data-id="${id}"]`).length) {
                lost.push(v.code);
                selected.delete(id);
            }
        });
        render();
        if (lost.length) alert(`Sorry, seat ${lost.join(', ')} was just taken by someone else.`);
    });

    // Guest: log in first, then come back with the same seats
    $bar.on('submit', e => {
        if ($bar.data('member') == 1) return;
        e.preventDefault();
        location = $bar.data('login') + encodeURIComponent([...selected.keys()].join(','));
    });

    // Pre-select ?seats=1,2 (after login)
    const pre = new URLSearchParams(location.search).get('seats');
    if (pre) {
        pre.split(',').forEach(id => {
            const el = $map.find(`.sp-seat.free[data-id="${id}"]`)[0];
            if (el && selected.size < max) selected.set(id, info(el));
        });
        history.replaceState(null, '', location.pathname);
    }

    render();
})();
