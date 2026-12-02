/* Modal presentation only. Credentials and redirects remain owned by the
   existing Student/Login.aspx and Admin/Login.aspx Web Forms handlers. */
(function () {
    'use strict';

    function focusable(root) {
        return Array.prototype.filter.call(root.querySelectorAll(
            'a[href], button:not([disabled]), input:not([type="hidden"]):not([disabled]), select:not([disabled]), textarea:not([disabled]), iframe:not([hidden])'
        ), function (el) { return el.getClientRects().length > 0 && window.getComputedStyle(el).visibility !== 'hidden'; });
    }

    function trapTab(event, root) {
        if (event.key !== 'Tab') { return; }
        var items = focusable(root);
        if (!items.length) { event.preventDefault(); root.focus(); return; }
        if (event.shiftKey && document.activeElement === items[0]) {
            event.preventDefault(); items[items.length - 1].focus();
        } else if (!event.shiftKey && document.activeElement === items[items.length - 1]) {
            event.preventDefault(); items[0].focus();
        }
    }

    var overlay = document.getElementById('loginOverlay');
    if (overlay) {
        var dialog = document.getElementById('loginDialog');
        var choices = document.getElementById('loginChoices');
        var host = document.getElementById('loginFormHost');
        var frame = document.getElementById('loginFormFrame');
        var status = document.getElementById('loginFormStatus');
        var direct = document.getElementById('loginDirectLink');
        var title = document.getElementById('loginModalTitle');
        var close = document.getElementById('btnCloseModal');
        var background = document.querySelector('.home-content');
        var previousFocus = null;
        var activeRole = null;
        var expectedLogin = null;
        var expectedDestination = null;

        function isOpen() { return overlay.classList.contains('open'); }

        function showFailure() {
            frame.hidden = true;
            status.hidden = false;
            status.textContent = 'The login form could not be loaded. Please reopen it or use the direct login page.';
            direct.hidden = false;
            direct.focus();
        }

        function resizeFrame() {
            if (!isOpen() || !activeRole) { return; }
            try {
                var fields = frame.contentDocument.querySelector('.login-fields');
                if (fields) { frame.style.height = Math.ceil(fields.getBoundingClientRect().height + 2) + 'px'; }
            } catch (ignore) { /* Only same-origin login documents are supported. */ }
        }

        function focusForm(method) {
            try {
                var api = frame.contentWindow.STILoginForm;
                if (api) { api[method](); } else { close.focus(); }
            } catch (ignore) { close.focus(); }
        }

        window.openLogin = function () {
            if (isOpen()) { return; }
            previousFocus = document.getElementById('btnOpenLogin') || document.activeElement;
            activeRole = null;
            title.textContent = 'Log in';
            choices.hidden = false;
            host.hidden = true;
            overlay.classList.add('open');
            overlay.setAttribute('aria-hidden', 'false');
            document.body.classList.add('login-modal-open');
            background.inert = true;
            background.setAttribute('aria-hidden', 'true');
            choices.querySelector('a').focus();
        };

        window.closeLogin = function () {
            if (!isOpen()) { return; }
            overlay.classList.remove('open');
            overlay.setAttribute('aria-hidden', 'true');
            document.body.classList.remove('login-modal-open');
            background.inert = false;
            background.removeAttribute('aria-hidden');
            activeRole = null;
            expectedLogin = null;
            frame.hidden = true;
            frame.src = 'about:blank'; // Discard entered credentials and stale forms.
            if (previousFocus && document.contains(previousFocus)) { previousFocus.focus(); }
        };

        choices.addEventListener('click', function (event) {
            var link = event.target.closest('a[data-login-role]');
            if (!link || !choices.contains(link)) { return; }
            event.preventDefault();
            activeRole = link.getAttribute('data-login-role');
            if (activeRole !== 'student' && activeRole !== 'admin') { return; }
            expectedLogin = new URL(link.href, window.location.href);
            expectedDestination = new URL(activeRole === 'student' ? 'Information.aspx' : 'Dashboard.aspx', expectedLogin);
            direct.href = expectedLogin.href;
            direct.hidden = true;
            expectedLogin.searchParams.set('modal', '1');
            title.textContent = activeRole === 'student' ? 'Student Login' : 'Administrator Login';
            frame.title = title.textContent + ' form';
            choices.hidden = true;
            host.hidden = false;
            status.textContent = 'Loading login form...';
            status.hidden = false;
            frame.hidden = true;
            frame.style.visibility = '';
            close.focus();
            frame.src = expectedLogin.href;
        });

        frame.addEventListener('load', function () {
            if (!isOpen() || !activeRole) { return; }
            try {
                var location = frame.contentWindow.location;
                // Let the original HTTP redirect finish, then leave the iframe.
                // No session flag or client-side credential check is substituted.
                if (location.origin === window.location.origin && location.pathname === expectedDestination.pathname) {
                    window.location.assign(location.href);
                    return;
                }
                if (location.origin !== window.location.origin || location.pathname !== expectedLogin.pathname
                    || !frame.contentWindow.STILoginForm) {
                    showFailure();
                    return;
                }
                frame.hidden = false;
                frame.style.visibility = '';
                status.hidden = true;
                direct.hidden = true;
                resizeFrame();
                focusForm('focusInitial');
            } catch (ignore) { showFailure(); }
        });

        window.addEventListener('message', function (event) {
            if (!isOpen() || !activeRole || event.origin !== window.location.origin
                || event.source !== frame.contentWindow || !event.data) { return; }
            switch (event.data.type) {
                case 'sti-login-close': window.closeLogin(); break;
                case 'sti-login-focus-close': close.focus(); break;
                case 'sti-login-resize': resizeFrame(); break;
                case 'sti-login-submitting':
                    frame.style.visibility = 'hidden';
                    status.textContent = 'Checking credentials...';
                    status.hidden = false;
                    break;
            }
        });

        document.addEventListener('keydown', function (event) {
            if (!isOpen()) { return; }
            if (event.key === 'Escape') { event.preventDefault(); window.closeLogin(); return; }
            if (activeRole && !frame.hidden && frame.style.visibility !== 'hidden'
                && event.key === 'Tab' && document.activeElement === close) {
                event.preventDefault();
                focusForm(event.shiftKey ? 'focusLast' : 'focusFirst');
                return;
            }
            trapTab(event, dialog);
        });
        window.addEventListener('resize', resizeFrame);

        // Logout opens the existing role picker, never a role-specific form.
        // Consume the flag so closing/reloading stays on the landing page.
        var entryUrl = new URL(window.location.href);
        if (entryUrl.searchParams.get('login') === '1') {
            entryUrl.searchParams.delete('login');
            window.history.replaceState(window.history.state, '', entryUrl.href);
            window.openLogin();
        }
        return;
    }

    var loginDialog = document.getElementById('loginPageDialog');
    if (!loginDialog) { return; }
    var embedded = window.parent !== window && new URLSearchParams(window.location.search).get('modal') === '1';
    var fields = loginDialog.querySelector('.login-fields');
    var closeLink = document.getElementById('btnCloseLogin');

    function notify(type) {
        if (embedded) { window.parent.postMessage({ type: type }, window.location.origin); }
    }

    function focusFirst() {
        var items = focusable(fields);
        if (items.length) { items[0].focus(); }
    }

    function focusLast() {
        var items = focusable(fields);
        if (items.length) { items[items.length - 1].focus(); }
    }

    function focusInitial() {
        var message = document.getElementById('lblMessage');
        if (message && message.textContent.trim() && message.getClientRects().length) {
            message.setAttribute('role', 'alert');
            message.setAttribute('tabindex', '-1');
            message.focus();
        } else { focusFirst(); }
    }

    window.STILoginForm = { focusFirst: focusFirst, focusLast: focusLast, focusInitial: focusInitial };
    if (embedded) {
        document.documentElement.classList.add('login-embedded-root');
        document.body.classList.add('login-embedded');
        loginDialog.removeAttribute('role');
        loginDialog.removeAttribute('aria-modal');
        loginDialog.removeAttribute('aria-labelledby');
        if (window.ResizeObserver) {
            new ResizeObserver(function () { notify('sti-login-resize'); }).observe(fields);
        }
        window.addEventListener('resize', function () { notify('sti-login-resize'); });
        document.getElementById('form1').addEventListener('submit', function () { notify('sti-login-submitting'); });
    } else {
        var pageBackground = document.querySelector('.home-content');
        pageBackground.inert = true;
        pageBackground.setAttribute('aria-hidden', 'true');
        focusInitial();
    }

    document.addEventListener('keydown', function (event) {
        if (event.key === 'Escape') {
            event.preventDefault();
            if (embedded) { notify('sti-login-close'); } else { window.location.assign(closeLink.href); }
            return;
        }
        if (!embedded) { trapTab(event, loginDialog); return; }
        if (event.key !== 'Tab') { return; }
        var items = focusable(fields);
        if (items.length && ((event.shiftKey && document.activeElement === items[0])
            || (!event.shiftKey && document.activeElement === items[items.length - 1]))) {
            event.preventDefault(); notify('sti-login-focus-close');
        }
    });
})();
