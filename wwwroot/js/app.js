// Shared helpers: busy state, one-click guard, form validation, partial search, row dialogs.
(function () {
    'use strict';

    // ---- busy cursor + "Still working..." after 8s ----
    function setBusy(on, btn) {
        document.body.classList.toggle('is-busy', !!on);
        if (!btn) return;
        if (on) {
            clearTimeout(btn._slowTimer);
            btn._slowTimer = setTimeout(function () {
                if (!btn.isConnected) return;
                var note = document.createElement('div');
                note.className = 'slow-note text-xs text-stone-500 mt-2';
                note.setAttribute('role', 'status');
                note.textContent = 'Still working...';
                btn.parentNode.appendChild(note);
                btn._slowNote = note;
            }, 8000);
        } else {
            clearTimeout(btn._slowTimer);
            if (btn._slowNote) { btn._slowNote.remove(); btn._slowNote = null; }
        }
    }
    window.__appSetBusy = setBusy;

    // ---- one-click guard. Only the submit button changes; inputs keep their values. ----
    function lockForm(form, btn) {
        if (!btn) btn = form.querySelector('[type="submit"]');
        form._locked = true;
        form._lockBtn = btn;
        if (btn) {
            if (btn._origLabel === undefined) btn._origLabel = btn.innerHTML;
            var busy = btn.getAttribute('data-busy') || 'Saving...';
            btn.disabled = true;
            btn.innerHTML = '<span class="spinner" aria-hidden="true"></span> ' + busy;
        }
        setBusy(true, btn);
    }
    function unlockForm(form) {
        if (!form) return;
        form._locked = false;
        var btn = form._lockBtn;
        form._lockBtn = null;
        if (btn) {
            if (btn._origLabel !== undefined) { btn.innerHTML = btn._origLabel; btn._origLabel = undefined; }
            btn.disabled = false;
        }
        setBusy(false, btn);
    }
    window.__appUnlock = unlockForm;

    document.addEventListener('submit', function (e) {
        var form = e.target;
        if (!(form instanceof HTMLFormElement) || (form.method || '').toLowerCase() !== 'post') return;
        if (form.dataset.noLock) return;
        if (form._locked) { e.preventDefault(); return; }
        // Invalid form: the browser (or our own check) stops it. Do not lock.
        if (!form.checkValidity()) return;
        lockForm(form, e.submitter);
    }, true);

    window.addEventListener('pageshow', function () {
        document.body.classList.remove('is-busy');
        document.querySelectorAll('form').forEach(function (f) {
            if (f._locked) unlockForm(f);
        });
        document.querySelectorAll('.slow-note').forEach(function (n) { n.remove(); });
    });

    // ---- Enter in Add/Edit Book text inputs must not submit (only Save submits) ----
    document.querySelectorAll('form[data-no-enter]').forEach(function (form) {
        form.addEventListener('keydown', function (e) {
            if (e.key !== 'Enter') return;
            var t = e.target;
            if (t && (t.tagName === 'TEXTAREA' || t.type === 'submit')) return;
            if (t && t.dataset.enterLookup !== undefined) return;
            if (t && t.classList.contains('combobox-input')) return;
            e.preventDefault();
        });
    });

    // ---- name fields: letters, spaces, . ' - , only (any language) ----
    var NAME_RE = /^[\p{L}\p{M}][\p{L}\p{M} '\-.,]*$/u;
    var NAME_MESSAGE = "Name can only contain letters, spaces, and . ' - , (no numbers).";
    document.querySelectorAll('input[data-name]').forEach(function (input) {
        function check() {
            var value = input.value.replace(/\s+/g, ' ').trim();
            if (!value) { input.setCustomValidity(''); return; }
            var letters = (value.match(/[\p{L}\p{M}]/gu) || []).length;
            input.setCustomValidity(NAME_RE.test(value) && letters >= 2 ? '' : NAME_MESSAGE);
        }
        input.addEventListener('input', check);
        input.addEventListener('blur', check);
        check();
    });

    // ---- show what is wrong instead of doing nothing (forms marked data-validate) ----
    function labelFor(field) {
        var label = field.id ? document.querySelector('label[for="' + field.id + '"]') : null;
        var text = label ? label.textContent.replace(/\*/g, '').trim() : (field.name || 'This field');
        return text.split('\n')[0].trim();
    }
    function markInvalid(form) {
        var fields = Array.prototype.filter.call(
            form.querySelectorAll('input, select, textarea'),
            function (el) { return el.willValidate && !el.disabled && !el.checkValidity(); });
        if (!fields.length) return;

        var box = form.querySelector('[data-client-errors]');
        if (!box) {
            box = document.createElement('div');
            box.setAttribute('data-client-errors', '');
            box.setAttribute('role', 'alert');
            box.className = 'bg-[#F9EDE6] border border-[#E7CFC3] text-[#8C381E] text-sm rounded-2xl px-6 py-3';
            form.insertBefore(box, form.firstChild);
        }
        var list = '<ul class="list-disc pl-5 space-y-1">';
        fields.forEach(function (field) {
            if (!field.id) field.id = 'field-' + (field.name || Math.random().toString(36).slice(2));
            list += '<li><a href="#' + field.id + '" class="underline font-medium">' + labelFor(field) + ':</a> ' +
                (field.validationMessage || 'Check this field.') + '</li>';
            field.classList.add('input-validation-error');
            field.setAttribute('aria-invalid', 'true');
            var msg = form.querySelector('[data-valmsg-for="' + field.name + '"]');
            if (msg) {
                msg.textContent = field.validationMessage || 'Check this field.';
                msg.classList.remove('field-validation-valid');
                msg.classList.add('field-validation-error');
            }
            field.classList.remove('error-pulse');
            void field.offsetWidth;
            field.classList.add('error-pulse');
        });
        box.innerHTML = list;

        var first = fields[0];
        first.scrollIntoView({ behavior: 'smooth', block: 'center' });
        first.focus({ preventScroll: true });
    }
    document.querySelectorAll('form[data-validate]').forEach(function (form) {
        form.addEventListener('submit', function (e) {
            if (!form.checkValidity()) { e.preventDefault(); markInvalid(form); return; }
            var box = form.querySelector('[data-client-errors]');
            if (box) box.remove();
        }, true);
        form.addEventListener('input', function (e) {
            var field = e.target;
            if (field && field.willValidate && field.checkValidity()) {
                field.classList.remove('input-validation-error');
                field.removeAttribute('aria-invalid');
                var msg = form.querySelector('[data-valmsg-for="' + field.name + '"]');
                if (msg) { msg.textContent = ''; msg.classList.remove('field-validation-error'); }
            }
        });
    });

    // ---- focus first invalid field / summary after a failed server submit ----
    function focusFirstError() {
        var summary = document.querySelector('[data-error-summary], [data-client-errors]');
        if (!summary) return;
        var firstField = document.querySelector('.input-validation-error, [aria-invalid="true"]');
        var target = firstField || summary;
        target.scrollIntoView({ behavior: 'smooth', block: 'start' });
        if (target === summary) { summary.setAttribute('tabindex', '-1'); summary.focus({ preventScroll: true }); }
        else target.focus({ preventScroll: true });
    }
    if (document.querySelector('[data-error-summary]')) focusFirstError();

    // ---- partial results: one request per form, cooldown, cache, 429 handling ----
    var resultsCache = new Map(); // url -> { html, at }
    var CACHE_MS = 15000;
    var COOLDOWN_MS = 1500;

    function normaliseUrl(url) {
        var u = new URL(url, location.origin);
        var params = [];
        u.searchParams.forEach(function (value, key) {
            if (value !== '' && !(key === 'page' && value === '1')) params.push([key, value]);
        });
        params.sort(function (a, b) { return a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0; });
        return u.pathname + (params.length ? '?' + params.map(function (p) {
            return encodeURIComponent(p[0]) + '=' + encodeURIComponent(p[1]);
        }).join('&') : '');
    }
    function formUrl(form) {
        var data = new FormData(form);
        var parts = [];
        data.forEach(function (value, key) { if (value !== '') parts.push([key, value]); });
        parts.sort(function (a, b) { return a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0; });
        return form.action.split('?')[0] + (parts.length ? '?' + parts.map(function (p) {
            return encodeURIComponent(p[0]) + '=' + encodeURIComponent(p[1]);
        }).join('&') : '');
    }

    function setWait(btn, text, ms) {
        if (!btn) return;
        if (!btn._origLabel) btn._origLabel = btn.innerHTML;
        btn.disabled = true;
        btn.textContent = text;
        clearTimeout(btn._waitTimer);
        btn._waitTimer = setTimeout(function () {
            if (!btn.isConnected) return;
            btn.disabled = false;
            if (btn._origLabel) btn.innerHTML = btn._origLabel;
        }, ms);
    }

    function showResultsMessage(target, text) {
        var note = target.querySelector('[data-results-note]');
        if (!note) {
            note = document.createElement('p');
            note.setAttribute('data-results-note', '');
            note.setAttribute('role', 'status');
            note.className = 'px-6 py-3 text-xs text-[#8C381E] bg-[#F9EDE6] border-t border-[#E7CFC3]';
            target.appendChild(note);
        }
        note.textContent = text;
    }

    function bindPartial(target) {
        target.querySelectorAll('a[data-partial-link]').forEach(function (a) {
            if (a._bound) return; a._bound = true;
            a.addEventListener('click', function (e) {
                e.preventDefault();
                var form = document.querySelector('form[data-partial]');
                if (form) requestPartial(form, a.href, a);
                else window.location.href = a.href;
            });
        });
    }

    function requestPartial(form, url, link) {
        var targetSel = form.getAttribute('data-partial');
        var target = document.querySelector(targetSel);
        if (!target) return;
        var st = form._state || (form._state = { busy: false, cooldownUntil: 0, lastUrl: null });
        var next = normaliseUrl(url || formUrl(form));

        if (st.busy) return;                                  // one at a time
        if (next === st.lastUrl) return;                      // nothing changed
        if (Date.now() < st.cooldownUntil) return;            // short cooldown

        var cached = resultsCache.get(next);
        if (cached && Date.now() - cached.at < CACHE_MS) {
            st.lastUrl = next;
            target.innerHTML = cached.html;
            bindPartial(target);
            try { history.pushState(null, '', next); } catch (e) { }
            return;
        }

        var btn = form.querySelector('[type="submit"]');
        st.busy = true;
        st.cooldownUntil = Date.now() + COOLDOWN_MS;
        setWait(btn, 'Wait...', COOLDOWN_MS);
        target.classList.add('is-dimmed');

        fetch(next, { headers: { 'X-Partial': '1' } })
            .then(function (r) {
                if (r.status === 429) {
                    var wait = parseInt(r.headers.get('Retry-After') || '5', 10);
                    var seconds = isNaN(wait) ? 5 : wait;
                    st.cooldownUntil = Date.now() + seconds * 1000;
                    setWait(btn, 'Wait ' + seconds + 's', seconds * 1000);
                    return r.text().then(function (text) {
                        showResultsMessage(target, 'Too many requests. Please wait ' + seconds + ' seconds.');
                        return null;
                    });
                }
                if (!r.ok) throw new Error('HTTP ' + r.status);
                return r.text();
            })
            .then(function (html) {
                if (html === null) return;
                st.lastUrl = next;
                resultsCache.set(next, { html: html, at: Date.now() });
                target.innerHTML = html;
                bindPartial(target);
                try { history.pushState(null, '', next); } catch (e) { }
            })
            .catch(function () {
                window.location.href = next;   // let the server show the real page
            })
            .finally(function () {
                st.busy = false;
                target.classList.remove('is-dimmed');
            });
    }
    window.__appRequestPartial = requestPartial;

    document.querySelectorAll('form[data-partial]').forEach(function (form) {
        form._state = { busy: false, cooldownUntil: 0, lastUrl: normaliseUrl(location.href) };

        var searchInput = form.querySelector('input[type="search"], input[name="search"], input[name="q"]');
        if (searchInput) {
            var timer = null;
            searchInput.addEventListener('input', function () {
                clearTimeout(timer);
                var v = searchInput.value.trim();
                if (v.length === 1) return;             // wait for 2 characters or empty
                timer = setTimeout(function () { requestPartial(form); }, 500);
            });
            searchInput.addEventListener('keydown', function (e) {
                if (e.key !== 'Enter') return;
                e.preventDefault();
                clearTimeout(timer);
                requestPartial(form);
            });
        }
        form.querySelectorAll('select').forEach(function (s) {
            s.addEventListener('change', function () { requestPartial(form); });
        });
        form.addEventListener('submit', function (e) {
            e.preventDefault();
            requestPartial(form);
        });
    });
    document.querySelectorAll('#results').forEach(bindPartial);
    window.addEventListener('popstate', function () {
        var form = document.querySelector('form[data-partial]');
        if (form) { form._state.lastUrl = normaliseUrl(location.href); window.location.reload(); }
    });

    // ---- toast auto-hide (success stays 4s, errors stay until dismissed) ----
    document.querySelectorAll('[data-toast]').forEach(function (el) {
        var t = setTimeout(function () { el.remove(); }, 4000);
        var close = el.querySelector('.toast-close');
        if (close) close.addEventListener('click', function () { clearTimeout(t); el.remove(); });
    });

    // ---- row dialog buttons + role controls ----
    function openDialog(id) { var d = document.getElementById(id); if (d && !d.open) d.showModal(); return d; }

    function bindRowButtons(scope) {
        var root = scope && scope.querySelectorAll ? scope : document;
        root.querySelectorAll('[data-block-toggle]').forEach(function (btn) {
            if (btn._bound) return; btn._bound = true;
            btn.addEventListener('click', function () {
                var d = openDialog('borrower-block-dialog');
                if (!d) return;
                d._borrowerId = btn.getAttribute('data-borrower-id');
                d._token = btn.getAttribute('data-token') || '';
                document.getElementById('borrower-block-title').textContent = 'Block ' + btn.getAttribute('data-borrower-name') + '?';
            });
        });
        root.querySelectorAll('[data-archive-toggle]').forEach(function (btn) {
            if (btn._bound) return; btn._bound = true;
            btn.addEventListener('click', function () {
                var d = openDialog('borrower-archive-dialog');
                if (!d) return;
                d._borrowerId = btn.getAttribute('data-borrower-id');
                d._token = btn.getAttribute('data-token') || '';
                document.getElementById('borrower-archive-title').textContent = 'Archive ' + btn.getAttribute('data-borrower-name') + '?';
            });
        });
        root.querySelectorAll('[data-report-archive-toggle]').forEach(function (btn) {
            if (btn._bound) return; btn._bound = true;
            btn.addEventListener('click', function () {
                var d = openDialog('report-archive-dialog');
                if (!d) return;
                d._reportId = btn.getAttribute('data-report-id');
                d._reportToken = btn.getAttribute('data-token') || '';
                document.getElementById('report-archive-title').textContent = 'Archive “' + btn.getAttribute('data-report-title') + '” ?';
            });
        });
        root.querySelectorAll('[data-staff-block-toggle]').forEach(function (btn) {
            if (btn._bound) return; btn._bound = true;
            btn.addEventListener('click', function () {
                var d = openDialog('staff-block-dialog');
                if (!d) return;
                d._staffId = btn.getAttribute('data-staff-id');
                d._token = btn.getAttribute('data-token') || '';
                document.getElementById('staff-block-title').textContent = 'Block ' + btn.getAttribute('data-staff-name') + '?';
            });
        });
        root.querySelectorAll('[data-staff-archive-toggle]').forEach(function (btn) {
            if (btn._bound) return; btn._bound = true;
            btn.addEventListener('click', function () {
                var d = openDialog('staff-archive-dialog');
                if (!d) return;
                d._staffId = btn.getAttribute('data-staff-id');
                d._token = btn.getAttribute('data-token') || '';
                document.getElementById('staff-archive-title').textContent = 'Archive ' + btn.getAttribute('data-staff-name') + '?';
            });
        });
        root.querySelectorAll('[data-role-form]').forEach(function (form) {
            if (form._bound) return; form._bound = true;
            var sel = form.querySelector('[data-role-select]');
            var save = form.querySelector('[data-role-save]');
            var cancel = form.querySelector('[data-role-cancel]');
            if (!sel) return;
            var original = sel.value;
            function reset() {
                sel.value = original;
                if (save) save.hidden = true;
                if (cancel) cancel.hidden = true;
                unlockForm(form);
            }
            sel.addEventListener('change', function () {
                if (save) save.hidden = sel.value === original;
                if (cancel) cancel.hidden = sel.value === original;
            });
            if (cancel) cancel.addEventListener('click', reset);
            form.addEventListener('submit', function (e) {
                if (sel.value === original) { e.preventDefault(); return; }
                if (!window.confirm('Change role to ' + sel.value + '?')) { e.preventDefault(); reset(); return; }
                lockForm(form, save);   // busy starts only after the confirm
            });
        });
    }
    bindRowButtons(document);

    document.querySelectorAll('[data-close-dialog]').forEach(function (btn) {
        btn.addEventListener('click', function () { var d = document.getElementById(btn.getAttribute('data-close-dialog')); if (d) d.close(); });
    });

    function submitRowAction(dialogId, build) {
        var d = document.getElementById(dialogId);
        if (!d) return;
        var form = d.querySelector('form');
        if (!form || form._bound) return; form._bound = true;
        form.addEventListener('submit', function (e) { e.preventDefault(); build(d, form); });
    }
    function makePostForm(action, fields) {
        var f = document.createElement('form');
        f.method = 'post'; f.action = action;
        var tokenInput = document.querySelector('input[name="__RequestVerificationToken"]');
        if (tokenInput) {
            var t = document.createElement('input'); t.type = 'hidden'; t.name = '__RequestVerificationToken'; t.value = tokenInput.value; f.appendChild(t);
        }
        fields.forEach(function (pair) { var i = document.createElement('input'); i.type = 'hidden'; i.name = pair[0]; i.value = pair[1]; f.appendChild(i); });
        document.body.appendChild(f);
        return f;
    }
    function toggleOtherReason(prefix) {
        var sel = document.getElementById(prefix + '-reason');
        var otherWrap = document.getElementById(prefix + '-other-wrap');
        if (sel && otherWrap) otherWrap.hidden = sel.value !== 'Other';
    }
    // Returns the two fields the controller binds (blockReason, blockReasonOther),
    // or null when the Other text is too short.
    function blockFields(prefix) {
        var sel = document.getElementById(prefix + '-reason');
        var other = document.getElementById(prefix + '-other');
        var err = document.getElementById(prefix + '-error');
        var value = sel ? sel.value : '';
        var otherText = value === 'Other' && other ? other.value.trim() : '';
        if (err) err.hidden = true;
        if (value === 'Other' && otherText.length < 5) {
            if (err) { err.textContent = 'Please write at least 5 characters for an Other reason.'; err.hidden = false; }
            if (other) other.focus();
            return null;
        }
        return [['blockReason', value], ['blockReasonOther', otherText]];
    }
    function bindReasonSelect(prefix) {
        var sel = document.getElementById(prefix + '-reason');
        if (!sel || sel._bound) return; sel._bound = true;
        sel.addEventListener('change', function () { toggleOtherReason(prefix); });
    }
    bindReasonSelect('borrower-block');
    bindReasonSelect('staff-block');

    submitRowAction('borrower-block-dialog', function (d, form) {
        var fields = blockFields('borrower-block'); if (!fields) return;
        fields.push(['status', 'blocked']);
        if (d._token) fields.push(['formToken', d._token]);
        makePostForm('/Borrowers/SetStatus/' + d._borrowerId, fields).submit();
    });
    submitRowAction('borrower-archive-dialog', function (d, form) {
        var reason = document.getElementById('borrower-archive-reason').value.trim().slice(0, 120);
        var fields = [];
        if (reason) fields.push(['archiveReason', reason]);
        if (d._token) fields.push(['formToken', d._token]);
        makePostForm('/Borrowers/Archive/' + d._borrowerId, fields).submit();
    });
    submitRowAction('report-archive-dialog', function (d, form) {
        var reason = document.getElementById('report-archive-reason').value.trim().slice(0, 120);
        var fields = [];
        if (reason) fields.push(['archiveReason', reason]);
        if (d._reportToken) fields.push(['formToken', d._reportToken]);
        makePostForm('/Reports/Archive/' + d._reportId, fields).submit();
    });
    submitRowAction('staff-block-dialog', function (d, form) {
        var fields = blockFields('staff-block'); if (!fields) return;
        fields.push(['status', 'blocked']);
        if (d._token) fields.push(['formToken', d._token]);
        makePostForm('/Staff/SetStatus/' + d._staffId, fields).submit();
    });
    submitRowAction('staff-archive-dialog', function (d, form) {
        var reason = document.getElementById('staff-archive-reason').value.trim().slice(0, 120);
        var fields = [];
        if (reason) fields.push(['archiveReason', reason]);
        if (d._token) fields.push(['formToken', d._token]);
        makePostForm('/Staff/Archive/' + d._staffId, fields).submit();
    });
})();
