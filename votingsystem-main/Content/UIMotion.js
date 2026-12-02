/* Presentation only: no requests, submit handlers, timers or voting state.
   Server-rendered numbers/progress remain authoritative. */
(function () {
    'use strict';
    if (window.STIUIMotion) { return; }

    var preference = window.matchMedia('(prefers-reduced-motion: reduce)');
    var numbers = new WeakMap();
    var bars = new WeakMap();
    var previous = new Map();
    var running = new Set();
    var pending = 0;
    var webFormsApplication = null;
    var numberSelector = [
        '.stat-value', '.student-stat-value strong', '.student-stat-share',
        '.positions-metrics strong', '.candidate-metric > strong',
        '.result-stat > strong', '.result-vote-metrics > strong',
        '.result-vote-metrics > .turnout-caption', '.dashboard-participation dd',
        '.turnout-percentage', '.academic-unit-percent', '.turnout-count > strong'
    ].join(',');
    var barSelector = [
        '.progress-fill', '.academic-unit-track > span',
        '.result-turnout-track > span', '.result-vote-track > span',
        '.student-stat-track > span', '.turnout-ring-value'
    ].join(',');

    function reduced() { return preference.matches || document.hidden; }

    function key(element, selector) {
        var election = document.getElementById('ddlElection');
        var candidate = element.closest('[data-candidate-id]');
        var position = element.closest('[data-position-id]');
        var unit = element.closest('[data-program]');
        return (election ? election.value : '') + '|' + selector + '|'
            + (element.id || (candidate ? 'candidate:' + candidate.dataset.candidateId
                : position ? 'position:' + position.dataset.positionId
                : unit ? 'unit:' + unit.dataset.program : 'index')) + '|'
            + (element.id ? '' : candidate || unit ? element.tagName + '.' + element.className
                : Array.prototype.indexOf.call(document.querySelectorAll(selector), element));
    }

    function stop(state) {
        if (!state) { return; }
        cancelAnimationFrame(state.frame);
        if (state.animation) { state.animation.cancel(); }
        if (state.cleanup) { state.cleanup(); state.cleanup = null; }
        running.delete(state);
    }

    function animateNumber(element) {
        // Retain ASP.NET Label spans and all existing markup/control IDs.
        while (element.children.length === 1) { element = element.firstElementChild; }
        if (element.children.length || !element.firstChild || element.firstChild.nodeType !== 3) { return; }
        var text = element.textContent;
        var state = numbers.get(element);
        if (state && (text === state.drawn || text === state.target)) { return; }
        stop(state);
        var match = /^(\s*)(\d[\d,]*)(\.\d+)?(%| votes?|)(\s*)$/.exec(text);
        if (!match) { numbers.delete(element); return; }
        var target = Number(match[2].replace(/,/g, '') + (match[3] || ''));
        if (!Number.isFinite(target)) { return; }
        var identity = key(element, numberSelector);
        var cached = previous.get(identity);
        var start = state ? state.current : cached === undefined ? 0 : cached;
        previous.set(identity, target);
        state = { target: text, drawn: text, current: start, frame: 0 };
        numbers.set(element, state);
        if (reduced() || start === target || element.closest('[aria-live], [role="status"], [role="alert"]')) {
            state.current = target;
            return;
        }

        var node = element.firstChild;
        var decimals = match[3] ? match[3].length - 1 : 0;
        var label = element.getAttribute('aria-label');
        // Expose the final value, not the intermediate frames, to assistive tech.
        element.setAttribute('aria-label', label || text.trim());
        state.cleanup = function () {
            if (label === null) { element.removeAttribute('aria-label'); }
            else { element.setAttribute('aria-label', label); }
        };
        var began = performance.now();
        state.finish = function () {
            // Never overwrite a newer server/partial-update value awaiting refresh.
            if (node.data === state.drawn) { node.data = text; }
            state.drawn = text;
            state.current = target;
            stop(state);
        };
        running.add(state);
        function frame(now) {
            if (!element.isConnected) { state.finish(); return; }
            // A partial updater may edit the same Text node between frames.
            // Let refresh read that value before an old frame can overwrite it.
            if (node.parentElement !== element || node.data !== state.drawn) {
                stop(state);
                schedule();
                return;
            }
            var progress = Math.min(1, (now - began) / 280);
            state.current = start + (target - start) * (1 - Math.pow(1 - progress, 3));
            if (progress === 1 || reduced()) { state.finish(); return; }
            var formatted = state.current.toFixed(decimals);
            if (match[2].indexOf(',') !== -1) {
                formatted = formatted.replace(/\B(?=(\d{3})+(?!\d))/g, ',');
            }
            state.drawn = match[1] + formatted + match[4] + match[5];
            node.data = state.drawn;
            state.frame = requestAnimationFrame(frame);
        }
        state.frame = requestAnimationFrame(frame);
    }

    function animateBar(element) {
        var ring = element.classList.contains('turnout-ring-value');
        var target = ring ? element.getAttribute('stroke-dasharray') : element.style.width;
        if (!target) { return; }
        var state = bars.get(element);
        if (state && target === state.target) { return; }
        var identity = key(element, barSelector);
        var from = state ? window.getComputedStyle(element)[ring ? 'strokeDasharray' : 'width'] : previous.get(identity);
        stop(state);
        previous.set(identity, target);
        state = { target: target };
        bars.set(element, state);
        if (reduced() || !element.animate || from === target) { return; }
        var frames = ring ? [{ strokeDasharray: from || '0 100' }, { strokeDasharray: target }]
            : [{ width: from || '0%' }, { width: target }];
        state.animation = element.animate(frames, { duration: 300, easing: 'cubic-bezier(0.2, 0, 0.2, 1)' });
        state.finish = function () { stop(state); };
        state.animation.onfinish = state.finish;
        running.add(state);
    }

    function bindWebForms() {
        // Sys.Application.load runs after UpdatePanel replacement/startup scripts.
        // Register once even if the shared script is evaluated again by a panel.
        if (window.Sys && window.Sys.Application && webFormsApplication !== window.Sys.Application) {
            webFormsApplication = window.Sys.Application;
            webFormsApplication.add_load(refresh);
        }
    }

    function refresh() {
        pending = 0;
        bindWebForms();
        document.querySelectorAll(numberSelector).forEach(animateNumber);
        document.querySelectorAll(barSelector).forEach(animateBar);
    }

    function schedule() {
        if (!pending) { pending = requestAnimationFrame(refresh); }
    }

    function finishAll() {
        Array.from(running).forEach(function (state) { state.finish(); });
    }

    function celebrate() {
        if (reduced() || !document.querySelector('.vote-success-check') || document.querySelector('.sti-confetti-layer')) { return; }
        var layer = document.createElement('div');
        layer.className = 'sti-confetti-layer';
        layer.setAttribute('aria-hidden', 'true');
        var colors = ['#2F7BD8', '#E6CD70', '#1E8449', '#FEB320', '#E74C3C', '#9B59B6'];
        for (var i = 0; i < 28; i++) {
            var piece = document.createElement('span');
            piece.className = 'sti-confetti';
            piece.style.left = (Math.random() * 100) + '%';
            piece.style.backgroundColor = colors[i % colors.length];
            piece.style.animationDelay = (Math.random() * 0.6) + 's';
            piece.style.animationDuration = (2.2 + Math.random() * 1.4) + 's';
            piece.style.setProperty('--confetti-drift', (Math.random() * 120 - 60) + 'px');
            piece.style.setProperty('--confetti-spin', (Math.random() * 720 - 360) + 'deg');
            layer.appendChild(piece);
        }
        document.body.appendChild(layer);
        window.setTimeout(function () {
            if (layer.parentNode) { layer.parentNode.removeChild(layer); }
        }, 4200);
    }

    function start() {
        document.querySelectorAll('.admin-main > .card, .admin-main > .elections-workspace, .student-portal .container > .card, .welcome-card')
            .forEach(function (element) { element.classList.add('motion-page-enter'); });
        document.querySelectorAll('.admin-dashboard-page .stat-box').forEach(function (element, index) {
            element.style.setProperty('--motion-delay', Math.min(index * 20, 120) + 'ms');
            element.classList.add('motion-card-enter');
        });
        document.querySelectorAll('progress.election-progress-bar').forEach(function (element) {
            element.classList.add('motion-progress-enter');
        });
        refresh();
        celebrate();
        // Observe only number/progress changes, not class changes, focus or inputs.
        // Own text frames are ignored, preventing self-triggered refresh loops.
        new MutationObserver(function (records) {
            var changed = records.some(function (record) {
                if (record.type === 'characterData') {
                    var state = numbers.get(record.target.parentElement);
                    return !state || record.target.data !== state.drawn;
                }
                return record.type === 'childList' || record.target.matches(barSelector);
            });
            if (changed) { schedule(); }
        }).observe(document.body, { subtree: true, childList: true, characterData: true,
            attributes: true, attributeFilter: ['style', 'stroke-dasharray'] });
    }

    window.STIUIMotion = { refresh: schedule };
    if (preference.addEventListener) { preference.addEventListener('change', finishAll); }
    else { preference.addListener(finishAll); }
    document.addEventListener('visibilitychange', function () { if (document.hidden) { finishAll(); } });
    window.addEventListener('beforeprint', finishAll);
    if (document.readyState === 'loading') { document.addEventListener('DOMContentLoaded', start, { once: true }); }
    else { start(); }
})();
