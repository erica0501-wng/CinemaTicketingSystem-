(() => {
    if (!window.BarcodeDetector || !navigator.mediaDevices?.getUserMedia) return;

    const controls = document.querySelector('#ticket-camera-controls');
    const button = document.querySelector('#ticket-camera');
    const status = document.querySelector('#ticket-camera-status');
    const preview = document.querySelector('#ticket-preview');
    const input = document.querySelector('#ticket-code');
    controls.hidden = false;

    let stream;
    let timer;

    function stop() {
        clearTimeout(timer);
        stream?.getTracks().forEach(track => track.stop());
        stream = null;
        preview.srcObject = null;
        preview.hidden = true;
        button.disabled = false;
    }

    button.addEventListener('click', async () => {
        button.disabled = true;
        try {
            const detector = new BarcodeDetector({ formats: ['qr_code'] });
            stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: { ideal: 'environment' } } });
            preview.srcObject = stream;
            preview.hidden = false;
            await preview.play();

            const scan = async () => {
                if (!stream) return;
                try {
                    const codes = await detector.detect(preview);
                    const ticket = codes.find(item =>
                        /^[\da-f]{8}-[\da-f]{4}-[\da-f]{4}-[\da-f]{4}-[\da-f]{12}$/i.test(item.rawValue));
                    if (ticket) {
                        input.value = ticket.rawValue;
                        status.textContent = 'Code scanned. Select Verify and check in to admit the ticket.';
                        stop();
                        input.focus();
                        return;
                    }
                    timer = setTimeout(scan, 250);
                } catch {
                    stop();
                    status.textContent = 'The camera scan failed. Paste or scan the code into the field.';
                }
            };
            status.textContent = 'Position the ticket QR code in the camera preview.';
            scan();
        } catch {
            stop();
            status.textContent = 'Camera access is unavailable. Paste or scan the code into the field.';
        }
    });

    window.addEventListener('pagehide', stop);
})();
