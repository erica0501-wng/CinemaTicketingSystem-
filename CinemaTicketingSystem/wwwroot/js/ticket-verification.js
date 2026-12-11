(() => {
    const form = document.querySelector('#ticket-scan-form');
    const start = document.querySelector('#ticket-camera-start');
    const stopButton = document.querySelector('#ticket-camera-stop');
    const status = document.querySelector('#ticket-camera-status');
    const preview = document.querySelector('#ticket-preview');
    const frame = document.createElement('canvas');
    const context = frame.getContext('2d');
    let active;

    function show(message, accepted) {
        status.textContent = message;
        status.className = accepted == null ? 'mt-2' : 'mt-2 alert ' + (accepted ? 'alert-success' : 'alert-warning');
    }

    function stop() {
        if (!active) return;
        clearTimeout(active.timer);
        active.request.abort();
        active.stream?.getTracks().forEach(track => track.stop());
        active = null;
        preview.srcObject = null;
        preview.hidden = true;
        start.disabled = false;
        stopButton.hidden = true;
    }

    function capture() {
        const scale = Math.min(1, 960 / Math.max(preview.videoWidth, preview.videoHeight));
        frame.width = Math.max(1, Math.round(preview.videoWidth * scale));
        frame.height = Math.max(1, Math.round(preview.videoHeight * scale));
        context.drawImage(preview, 0, 0, frame.width, frame.height);
        return new Promise(resolve => frame.toBlob(resolve, 'image/jpeg', 0.85));
    }

    async function scan(session) {
        if (active !== session) return;
        try {
            if (preview.readyState >= HTMLMediaElement.HAVE_CURRENT_DATA) {
                const image = await capture();
                if (active !== session) return;
                if (image) {
                    const data = new FormData(form);
                    data.set('frame', image, 'frame.jpg');
                    const response = await fetch(form.action, { method: 'POST', body: data, signal: session.request.signal });
                    if (!response.ok || response.redirected) throw new Error('Scan request failed');
                    const result = await response.json();
                    if (active !== session) return;
                    if (result.detected) {
                        stop();
                        show([result.message, result.ticket].filter(Boolean).join(' '), result.accepted);
                        return;
                    }
                }
            }
            session.timer = setTimeout(() => scan(session), 500);
        } catch {
            if (active !== session) return;
            stop();
            show('Could not finish the scan. Check your connection and start the webcam again.', false);
        }
    }

    if (!navigator.mediaDevices?.getUserMedia || !context) {
        start.disabled = true;
        show('The webcam is unavailable. Open CineHub in a browser with camera access over HTTPS.', false);
        return;
    }

    start.addEventListener('click', async () => {
        const session = { request: new AbortController() };
        active = session;
        start.disabled = true;
        stopButton.hidden = false;
        show('Allow camera access if your browser asks.');

        try {
            const stream = await navigator.mediaDevices.getUserMedia({
                video: { facingMode: { ideal: 'environment' }, width: { ideal: 1280 } },
                audio: false
            });
            if (active !== session) {
                stream.getTracks().forEach(track => track.stop());
                return;
            }
            session.stream = stream;
            preview.srcObject = stream;
            preview.hidden = false;
            await preview.play();
            if (active !== session) return;
            show('Hold one ticket QR code steady in the preview.');
            scan(session);
        } catch (error) {
            if (active !== session) return;
            stop();
            show(error.name === 'NotAllowedError'
                ? 'Camera access was blocked. Allow the camera in your browser’s site settings and try again.'
                : 'Could not open the webcam. Check that it is connected and available.', false);
        }
    });

    stopButton.addEventListener('click', () => {
        stop();
        show('Webcam stopped.');
    });
    window.addEventListener('pagehide', stop);
})();
