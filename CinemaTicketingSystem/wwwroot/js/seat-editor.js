// ============================================================================
// Module 4: Seat maintenance — interactive seat map editor (PIC: Erica Wong Xiao Yun)
// - Choose a brush (seat category / disable / enable)
// - Click or drag over seats (or click a row letter) to paint
// - Save only the changed seats with AJAX (JSON)
// ============================================================================
(() => {
    const editor = $('#seat-editor');
    const colors = editor.data('colors');           // { categoryId: "#color" }
    const token = $('input[name=__RequestVerificationToken]').val();

    let brush = null;
    let painting = false;

    // Remember the original state of every seat (for "changed" + undo)
    $('.seat[data-id]').each((_, el) => {
        el.dataset.origCategory = el.dataset.category;
        el.dataset.origActive = el.dataset.active;
    });

    // Brush selection
    $('#brushes').on('click', '.brush', e => {
        $('.brush').removeClass('active');
        const b = $(e.currentTarget).addClass('active');
        brush = b.data('category') !== undefined
            ? { category: String(b.data('category')) }
            : { active: String(b.data('active')) };
    });
    $('.brush').first().trigger('click');

    function paint(el) {
        if (!brush) return;

        if (brush.category) {
            el.dataset.category = brush.category;
            el.style.setProperty('--seat-color', colors[brush.category]);
        }
        else {
            el.dataset.active = brush.active;
            el.classList.toggle('off', brush.active === 'false');
        }

        const changed = el.dataset.category !== el.dataset.origCategory ||
                        el.dataset.active !== el.dataset.origActive;
        el.classList.toggle('changed', changed);
        summary();
    }

    // Click / drag painting (mouse + touch via pointer events)
    editor.on('pointerdown', '.seat[data-id]', e => {
        e.preventDefault();
        painting = true;
        paint(e.currentTarget);
    });

    editor.on('pointerover', '.seat[data-id]', e => {
        if (painting) paint(e.currentTarget);
    });

    $(document).on('pointerup pointercancel', () => painting = false);

    // Touch: pointerover does not fire while dragging a finger -> use elementFromPoint
    editor.on('pointermove', e => {
        if (!painting || e.pointerType === 'mouse') return;
        const el = document.elementFromPoint(e.clientX, e.clientY);
        if (el && el.matches('.seat[data-id]')) paint(el);
    });

    // Click row letter -> paint the whole row
    editor.on('click', '.seat-label', e => {
        $(`.seat[data-row="${e.currentTarget.dataset.row}"]`).each((_, el) => paint(el));
    });

    function changedSeats() {
        return $('.seat.changed').map((_, el) => ({
            id: Number(el.dataset.id),
            seatCategoryId: Number(el.dataset.category),
            isActive: el.dataset.active === 'true',
        })).get();
    }

    function summary() {
        const all = $('.seat[data-id]');
        const off = all.filter('.off').length;
        const changed = $('.seat.changed').length;

        const parts = [];
        $('#brushes [data-category]').each((_, b) => {
            const n = all.filter(`[data-category="${b.dataset.category}"]:not(.off)`).length;
            parts.push(`<span class="legend" style="background:${b.dataset.color}"></span>${$(b).contents().first().text().trim()}: <b>${n}</b>`);
        });
        parts.push(`Disabled: <b>${off}</b>`, `Total active: <b>${all.length - off}</b>`);
        if (changed) parts.push(`<span class="text-warning">${changed} unsaved change(s)</span>`);

        $('#seat-summary').html(parts.join(' &nbsp;·&nbsp; '));
        $('#seat-save, #seat-undo').prop('disabled', changed === 0);
    }

    // Undo all unsaved changes
    $('#seat-undo').on('click', () => {
        $('.seat.changed').each((_, el) => {
            el.dataset.category = el.dataset.origCategory;
            el.dataset.active = el.dataset.origActive;
            el.style.setProperty('--seat-color', colors[el.dataset.category]);
            el.classList.toggle('off', el.dataset.active === 'false');
            el.classList.remove('changed');
        });
        summary();
    });

    // Save with AJAX (JSON body, antiforgery token in header)
    $('#seat-save').on('click', () => {
        const seats = changedSeats();
        if (seats.length === 0) return;

        $('#seat-save').prop('disabled', true);

        $.ajax({
            url: editor.data('save'),
            method: 'POST',
            contentType: 'application/json',
            data: JSON.stringify(seats),
            headers: { RequestVerificationToken: token },
        })
        .done(res => {
            const skipped = new Set(res.skipped);

            $('.seat.changed').each((_, el) => {
                const code = el.dataset.row + el.textContent.trim();
                if (skipped.has(code)) return;   // keep as unsaved
                el.dataset.origCategory = el.dataset.category;
                el.dataset.origActive = el.dataset.active;
                el.classList.remove('changed');
            });

            let msg = `${res.changed} seat(s) saved.`;
            if (res.skipped.length) {
                msg += `\n\nThese seats have bookings for upcoming showtimes and cannot be disabled: ${res.skipped.join(', ')}`;
            }
            alert(msg);
            summary();
        })
        .fail(() => {
            alert('Unable to save seats. Please try again.');
            summary();
        });
    });

    // Warn before leaving with unsaved changes
    window.addEventListener('beforeunload', e => {
        if ($('.seat.changed').length) e.preventDefault();
    });

    summary();
})();
