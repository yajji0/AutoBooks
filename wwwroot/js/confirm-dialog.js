// One small centred dialog for every confirm. Without JavaScript the submit button still posts the form.
(function () {
    var dialog = document.getElementById('confirm-dialog');
    if (!dialog || typeof dialog.showModal !== 'function') return;

    var titleEl = dialog.querySelector('#confirm-title');
    var textEl = dialog.querySelector('#confirm-text');
    var okBtn = dialog.querySelector('#confirm-ok');
    var cancelBtn = dialog.querySelector('#confirm-cancel');
    var pendingForm = null;
    var pendingButton = null;

    function close(restoreFocus) {
        if (dialog.open) dialog.close();
        if (restoreFocus && pendingButton) pendingButton.focus();
    }

    document.addEventListener('click', function (event) {
        var button = event.target.closest('[data-confirm-title]');
        if (!button || dialog.open) return;

        var form = button.form || document.getElementById(button.getAttribute('data-confirm-form'));
        if (!form) return;

        event.preventDefault();
        titleEl.textContent = button.getAttribute('data-confirm-title');
        textEl.textContent = button.getAttribute('data-confirm-text') || '';
        okBtn.textContent = button.getAttribute('data-confirm-label') || 'Confirm';

        var danger = (button.getAttribute('data-confirm-danger') || '') === 'true';
        var green = (button.getAttribute('data-confirm-green') || '') === 'true';
        okBtn.className = 'text-white text-xs font-semibold px-4 py-2 rounded-lg transition cursor-pointer ' +
            (danger ? 'bg-[#B84A27] hover:bg-[#9C3D20]' : green ? 'bg-[#3F5C48] hover:bg-[#334937]' : 'bg-[#3F5C48] hover:bg-[#334937]');

        if (textEl) textEl.style.display = textEl.textContent ? '' : 'none';
        pendingForm = form;
        pendingButton = button;
        dialog.showModal();
        cancelBtn.focus();
    });

    cancelBtn.addEventListener('click', function () { close(true); });
    okBtn.addEventListener('click', function () {
        var form = pendingForm;
        if (dialog.open) dialog.close();
        if (form) form.requestSubmit ? form.requestSubmit() : form.submit();
    });
    dialog.addEventListener('close', function () {
        if (pendingButton) pendingButton.focus();
        pendingButton = null;
        pendingForm = null;
    });
    dialog.addEventListener('click', function (event) {
        if (event.target === dialog) close(true);
    });

    // Help tips: tap toggles, Esc or clicking away closes.
    document.addEventListener('click', function (event) {
        var tipBtn = event.target.closest('.help-tip-btn');
        document.querySelectorAll('.help-tip.open').forEach(function (tip) {
            if (!tip.contains(event.target)) { tip.classList.remove('open'); var b = tip.querySelector('.help-tip-btn'); if (b) b.setAttribute('aria-expanded', 'false'); }
        });
        if (tipBtn) {
            var tip = tipBtn.closest('.help-tip');
            var open = tip.classList.toggle('open');
            tipBtn.setAttribute('aria-expanded', open ? 'true' : 'false');
        }
    });
    document.addEventListener('keydown', function (event) {
        if (event.key === 'Escape') {
            document.querySelectorAll('.help-tip.open').forEach(function (tip) { tip.classList.remove('open'); });
        }
    });
})();
