// Show/hide password buttons. One listener covers every field on the page,
// so the button works after focus changes, a failed sign-in and a page reload.
document.addEventListener('click', function (event) {
    var button = event.target.closest('[data-password-toggle]');

    if (button) {
        var input = document.getElementById(button.getAttribute('data-password-toggle'));

        if (input) {
            var show = input.type === 'password';

            input.type = show ? 'text' : 'password';
            button.setAttribute('aria-pressed', show ? 'true' : 'false');
            button.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
            input.focus();
        }

        return;
    }

    // Copy button for a temporary password shown once.
    var copyButton = event.target.closest('[data-copy]');

    if (copyButton && navigator.clipboard) {
        navigator.clipboard.writeText(copyButton.getAttribute('data-copy')).then(function () {
            var original = copyButton.textContent;

            copyButton.textContent = 'Copied';
            setTimeout(function () {
                copyButton.textContent = original;
            }, 1500);
        });
    }
});
