// ============================================================================
// Module 3: Movie Maintenance form (PIC: Erica Wong Xiao Yun)
// 1. Poster editor  : choose file / webcam -> rotate / flip -> crop (2:3)
//                     -> resized to 400 x 600 JPEG -> put into <input name="Poster">
// 2. Multiple photos: drag-and-drop or browse, preview, remove before upload
// 3. Existing photos: delete with AJAX
// All image processing is done with the HTML5 canvas (no external library).
// ============================================================================

// ---------------------------------------------------------------------------
// 1. Poster editor
// ---------------------------------------------------------------------------
(() => {
    const OUT_W = 400, OUT_H = 600;
    const RATIO = OUT_W / OUT_H;      // 2:3
    const MAX_VIEW = 420;             // max editor size on screen (px)
    const MIN_CROP = 60;              // min crop width on screen (px)

    const posterInput = document.getElementById('Poster');
    const editor = $('#poster-editor');
    const view = document.getElementById('crop-canvas');
    const box = $('#crop-box');
    const preview = $('#poster-preview');
    const originalPreview = preview.attr('src');

    let source = null;                // original image
    let rotate = 0, flipH = false, flipV = false;
    let work = null;                  // full-size canvas with rotate / flip applied
    let scale = 1;                    // work px per screen px
    let crop = { x: 0, y: 0, w: 0, h: 0 };   // screen px

    const clamp = (v, min, max) => Math.min(Math.max(v, min), max);

    function load(src) {
        const img = new Image();
        img.onload = () => {
            source = img;
            rotate = 0;
            flipH = flipV = false;
            editor.removeClass('d-none');
            render(true);
        };
        img.src = src;
    }

    // Draw source with rotate / flip into "work", then show it scaled down in "view"
    function render(resetCrop) {
        const swap = rotate % 180 !== 0;
        work = document.createElement('canvas');
        work.width = swap ? source.height : source.width;
        work.height = swap ? source.width : source.height;

        const c = work.getContext('2d');
        c.translate(work.width / 2, work.height / 2);
        c.scale(flipH ? -1 : 1, flipV ? -1 : 1);     // flip in screen direction
        c.rotate(rotate * Math.PI / 180);
        c.drawImage(source, -source.width / 2, -source.height / 2);

        scale = Math.max(work.width, work.height) / MAX_VIEW;
        view.width = Math.round(work.width / scale);
        view.height = Math.round(work.height / scale);
        view.getContext('2d').drawImage(work, 0, 0, view.width, view.height);

        if (resetCrop) {
            // Largest 2:3 box in the centre
            let w = view.width, h = w / RATIO;
            if (h > view.height) {
                h = view.height;
                w = h * RATIO;
            }
            crop = { x: (view.width - w) / 2, y: (view.height - h) / 2, w, h };
        }

        drawBox();
        output();
    }

    function drawBox() {
        box.css({ left: crop.x, top: crop.y, width: crop.w, height: crop.h });
    }

    // Crop area -> 400 x 600 JPEG -> File -> <input name="Poster">
    function output() {
        const out = document.createElement('canvas');
        out.width = OUT_W;
        out.height = OUT_H;

        const c = out.getContext('2d');
        c.imageSmoothingQuality = 'high';
        c.drawImage(work,
            crop.x * scale, crop.y * scale, crop.w * scale, crop.h * scale,
            0, 0, OUT_W, OUT_H);

        out.toBlob(blob => {
            const dt = new DataTransfer();
            dt.items.add(new File([blob], 'poster.jpg', { type: 'image/jpeg' }));
            posterInput.files = dt.files;

            preview.attr('src', URL.createObjectURL(blob)).removeClass('d-none');
            $('#RemovePoster').prop('checked', false);
        }, 'image/jpeg', 0.9);
    }

    // Choose file
    $('#poster-file').on('change', e => {
        const f = e.target.files[0];
        e.target.value = '';
        if (!f) return;

        if (!/^image\/(jpeg|png)$/.test(f.type)) {
            alert('Only JPG and PNG photo is allowed.');
            return;
        }
        load(URL.createObjectURL(f));
    });

    // Rotate / flip / reset / cancel
    $('[data-rotate]').on('click', e => {
        rotate = (rotate + Number(e.currentTarget.dataset.rotate) + 360) % 360;
        render(true);
    });

    $('[data-flip]').on('click', e => {
        if (e.currentTarget.dataset.flip === 'h') flipH = !flipH;
        else flipV = !flipV;
        render(false);
    });

    $('#crop-reset').on('click', () => render(true));

    $('#crop-cancel').on('click', () => {
        posterInput.value = '';
        editor.addClass('d-none');
        if (originalPreview) preview.attr('src', originalPreview);
        else preview.addClass('d-none');
    });

    // Drag to move, drag the corner handle to resize (keeps 2:3)
    let drag = null;

    box.on('pointerdown', e => {
        e.preventDefault();
        drag = {
            resize: $(e.target).hasClass('crop-handle'),
            x: e.clientX,
            y: e.clientY,
            start: { ...crop },
        };
        box[0].setPointerCapture(e.pointerId);
    });

    box.on('pointermove', e => {
        if (!drag) return;
        const dx = e.clientX - drag.x;
        const dy = e.clientY - drag.y;
        const s = drag.start;

        if (drag.resize) {
            let w = s.w + Math.max(dx, dy * RATIO);
            w = clamp(w, MIN_CROP, Math.min(view.width - s.x, (view.height - s.y) * RATIO));
            crop.w = w;
            crop.h = w / RATIO;
        }
        else {
            crop.x = clamp(s.x + dx, 0, view.width - s.w);
            crop.y = clamp(s.y + dy, 0, view.height - s.h);
        }
        drawBox();
    });

    box.on('pointerup pointercancel', () => {
        if (!drag) return;
        drag = null;
        output();
    });

    // Webcam capture -> editor
    const video = document.getElementById('webcam-video');
    let stream = null;

    $('#webcam-modal')
        .on('shown.bs.modal', async () => {
            try {
                stream = await navigator.mediaDevices.getUserMedia({ video: { width: 1280, height: 720 } });
                video.srcObject = stream;
                $('#webcam-error').addClass('d-none');
            }
            catch (err) {
                $('#webcam-error').removeClass('d-none').text('Cannot access webcam: ' + err.message);
            }
        })
        .on('hidden.bs.modal', () => {
            stream?.getTracks().forEach(t => t.stop());
            stream = null;
        });

    $('#webcam-capture').on('click', () => {
        if (!stream || !video.videoWidth) return;

        const c = document.createElement('canvas');
        c.width = video.videoWidth;
        c.height = video.videoHeight;
        c.getContext('2d').drawImage(video, 0, 0);

        load(c.toDataURL('image/jpeg', 0.95));
        bootstrap.Modal.getInstance(document.getElementById('webcam-modal')).hide();
    });
})();

// ---------------------------------------------------------------------------
// 2. Multiple photos — drag-and-drop
// 3. Existing photos — delete with AJAX
// ---------------------------------------------------------------------------
(() => {
    const MAX_MB = 2;
    const zone = $('#dropzone');
    const input = document.getElementById('Photos');
    const thumbs = $('#new-photos');
    let max = Number(zone.data('max'));
    let files = [];

    zone.on('click', () => $('#photo-picker').trigger('click'));

    $('#photo-picker').on('change', e => {
        add(e.target.files);
        e.target.value = '';
    });

    zone.on('dragenter dragover', e => {
        e.preventDefault();
        zone.addClass('dragover');
    });

    zone.on('dragleave drop', e => {
        e.preventDefault();
        zone.removeClass('dragover');
    });

    zone.on('drop', e => add(e.originalEvent.dataTransfer.files));

    function add(list) {
        const errors = [];

        for (const f of list) {
            if (!/^image\/(jpeg|png)$/.test(f.type)) {
                errors.push(`${f.name}: only JPG and PNG allowed.`);
            }
            else if (f.size > MAX_MB * 1024 * 1024) {
                errors.push(`${f.name}: larger than ${MAX_MB}MB.`);
            }
            else if (files.length >= max) {
                errors.push(`Maximum ${max} more photo(s) allowed.`);
                break;
            }
            else {
                files.push(f);
            }
        }

        $('#photo-error').text(errors.join(' '));
        sync();
    }

    // Copy the selected files into the real <input name="Photos"> + show previews
    function sync() {
        const dt = new DataTransfer();
        files.forEach(f => dt.items.add(f));
        input.files = dt.files;

        thumbs.empty();
        files.forEach((f, i) => {
            const div = $('<div class="thumb">');
            $('<img>').attr('src', URL.createObjectURL(f)).appendTo(div);
            $('<button type="button" class="btn btn-sm btn-danger" title="Remove">&times;</button>')
                .attr('data-remove', i).appendTo(div);
            $('<div class="small text-truncate text-body-secondary">').text(f.name).appendTo(div);
            thumbs.append(div);
        });

        $('#photo-count').text(files.length ? `${files.length} new photo(s) ready to upload` : '');
    }

    thumbs.on('click', '[data-remove]', e => {
        files.splice(Number(e.currentTarget.dataset.remove), 1);
        $('#photo-error').text('');
        sync();
    });

    // Delete an existing photo immediately (AJAX)
    $('#existing-photos').on('click', '[data-delete-photo]', e => {
        if (!confirm('Delete this photo? This cannot be undone.')) return;

        const btn = e.currentTarget;
        const token = $('input[name=__RequestVerificationToken]').val();

        $.post('/Movie/DeletePhoto/' + btn.dataset.deletePhoto, { __RequestVerificationToken: token })
            .done(() => {
                $(btn).closest('.thumb').fadeOut(200, function () { $(this).remove(); });
                max++;
            })
            .fail(() => alert('Unable to delete the photo.'));
    });
})();
