// ============================================================================
// Module 1: Security (PIC: Yong Qiyuan)
// ============================================================================

// Show / hide password:  <button type="button" data-toggle-password="#Password">
$(document).on('click', '[data-toggle-password]', e => {
    const btn = e.currentTarget;
    const input = $(btn.dataset.togglePassword);
    const show = input.attr('type') === 'password';
    input.attr('type', show ? 'text' : 'password');
    $(btn).find('i').toggleClass('bi-eye', !show).toggleClass('bi-eye-slash', show);
});

// Refresh captcha image
$('#captcha-refresh').on('click', () => {
    $('#captcha-img').attr('src', '/Account/Captcha?t=' + Date.now());
    $('#Captcha').val('').trigger('focus');
});

// OTP countdown:  <span id="otp-countdown" data-expiry="2026-11-29T10:00:00">
const countdown = $('#otp-countdown');
if (countdown.length) {
    const expiry = new Date(countdown.data('expiry'));

    const tick = () => {
        const s = Math.max(0, Math.floor((expiry - new Date()) / 1000));
        if (s === 0) {
            countdown.text('expired').addClass('text-danger');
            clearInterval(timer);
            return;
        }
        const mm = String(Math.floor(s / 60)).padStart(2, '0');
        const ss = String(s % 60).padStart(2, '0');
        countdown.text(`${mm}:${ss}`);
    };

    const timer = setInterval(tick, 1000);
    tick();
}
