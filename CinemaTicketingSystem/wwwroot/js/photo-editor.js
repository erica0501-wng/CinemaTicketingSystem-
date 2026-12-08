// ============================================================================
// Module 2: Profile photo editor (PIC: Yong Qiyuan)
// Used by Register, Profile, User/Create and User/Edit (Views/Shared/_PhotoEditor.cshtml).
// choose file / webcam -> rotate / flip -> crop (1:1) -> 200 x 200 JPEG
// -> put into <input name="Photo">. Uses the HTML5 canvas (no external library).
// ============================================================================

(() => {
    const OUT_W = 200, OUT_H = 200;
    const RATIO = OUT_W / OUT_H;      // 1:1
    const MAX_VIEW = 420;             // max editor size on screen (px)
    const MIN_CROP = 60;              // min crop width on screen (px)

    const photoInput = document.getElementById('Photo');
    const editor = $('#photo-edit');
    const view = document.getElementById('crop-canvas');
    const box = $('#crop-box');
    const preview = $('#photo-preview');
    const originalPreview = preview.attr('src') || '';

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
            // 80% of the largest 1:1 box, in the centre (leaves room to move / enlarge)
            let w = view.width, h = w / RATIO;
            if (h > view.height) {
                h = view.height;
                w = h * RATIO;
            }
            w *= 0.8;
            h *= 0.8;
            crop = { x: (view.width - w) / 2, y: (view.height - h) / 2, w, h };
        }

        drawBox();
        output();
    }

    function drawBox() {
        box.css({ left: crop.x, top: crop.y, width: crop.w, height: crop.h });
    }

    // Crop area -> 200 x 200 JPEG -> File -> <input name="Photo">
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
            dt.items.add(new File([blob], 'photo.jpg', { type: 'image/jpeg' }));
            photoInput.files = dt.files;

            preview.attr('src', URL.createObjectURL(blob)).show();
            $('#RemovePhoto').prop('checked', false);
        }, 'image/jpeg', 0.9);
    }

    // Choose file
    $('#photo-file').on('change', e => {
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
        photoInput.value = '';
        editor.addClass('d-none');
        if (originalPreview) preview.attr('src', originalPreview);
        else preview.hide();
    });

    // Drag to move, drag the corner handle to resize (keeps 1:1)
    let drag = null;

    box.on('pointerdown', e => {
        e.preventDefault();
        drag = {
            resize: $(e.target).hasClass('pe-handle'),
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
