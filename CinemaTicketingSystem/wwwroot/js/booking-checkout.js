(() => {
    const timer = $('#bk-timer');
    const deadline = Date.now() + Number(timer.data('seconds')) * 1000;
    const pay = $('#bk-pay');
    let interval;

    function tick() {
        const seconds = Math.max(0, Math.ceil((deadline - Date.now()) / 1000));
        const minutesText = String(Math.floor(seconds / 60)).padStart(2, '0');
        const secondsText = String(seconds % 60).padStart(2, '0');
        $('#bk-left').text(minutesText + ':' + secondsText);
        timer.toggleClass('urgent', seconds <= 60);
        if (seconds === 0) {
            clearInterval(interval);
            pay.find('button').prop('disabled', true);
            const expiredMessage = timer.data('expired-message');
            if (expiredMessage) pay.prop('hidden', true);
            timer.text(expiredMessage || 'Your seat reservation has expired.');
        }
    }

    interval = setInterval(tick, 1000);
    tick();
    pay.on('submit', e => $(e.currentTarget).find('button').prop('disabled', true).text('Processing...'));
})();
