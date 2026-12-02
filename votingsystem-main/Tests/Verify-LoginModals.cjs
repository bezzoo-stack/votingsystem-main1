/* Live IIS Express/Chrome tests. Called by Run-IntegrationTests.ps1 -BrowserTests
   against its disposable database, not real student or administrator accounts.
   Requires Node 22+ (built-in WebSocket); no npm packages are needed. */
const fs = require('fs');
const os = require('os');
const path = require('path');
const { spawn } = require('child_process');
const base = process.argv[2];
const password = process.env.STI_TEST_PASSWORD;
if (!base || !password) throw new Error('Run this through Run-IntegrationTests.ps1 -BrowserTests.');
const artifacts = process.env.STI_TEST_ARTIFACTS || path.join(os.tmpdir(), 'opencode');
const profile = fs.mkdtempSync(path.join(artifacts, 'modal-browser-'));
const chrome = process.env.STI_CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const browser = spawn(chrome, ['--headless=new', '--disable-gpu', '--no-first-run', '--no-default-browser-check',
    '--disable-background-networking', '--disable-save-password-bubble', '--password-store=basic',
    '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'], { stdio: ['ignore', 'ignore', 'pipe'] });
let socket, nextId = 1, checks = 0;
const pending = new Map();
const results = [];
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
function check(condition, label) {
    if (!condition) throw new Error('FAIL: ' + label);
    checks++; results.push(label);
}
function command(method, params = {}, sessionId) {
    return new Promise((resolve, reject) => {
        const id = nextId++;
        pending.set(id, { resolve, reject });
        socket.send(JSON.stringify({ id, method, params, ...(sessionId ? { sessionId } : {}) }));
    });
}
async function evaluate(session, expression) {
    const result = await command('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true }, session);
    if (result.exceptionDetails) throw new Error(result.exceptionDetails.exception
        ? result.exceptionDetails.exception.description.split('\n')[0] : result.exceptionDetails.text);
    return result.result.value;
}
async function waitFor(session, expression, label) {
    for (let i = 0; i < 300; i++) {
        try { if (await evaluate(session, expression)) return; } catch (_) { /* navigation replaces execution contexts */ }
        await delay(40);
    }
    throw new Error('Timed out: ' + label);
}
async function page(width, height = 900) {
    const { browserContextId } = await command('Target.createBrowserContext');
    const { targetId } = await command('Target.createTarget', { url: 'about:blank', browserContextId });
    const { sessionId } = await command('Target.attachToTarget', { targetId, flatten: true });
    await command('Page.enable', {}, sessionId);
    await command('Runtime.enable', {}, sessionId);
    await command('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: false }, sessionId);
    return { session: sessionId, context: browserContextId };
}
async function navigate(session, url) {
    await command('Page.navigate', { url }, session);
    await waitFor(session, 'document.readyState === "complete" && location.href === ' + JSON.stringify(url), 'page navigation');
}
async function key(session, keyName, shift = false) {
    const code = keyName === 'Tab' ? 9 : 27;
    await command('Input.dispatchKeyEvent', { type: 'keyDown', key: keyName, code: keyName, windowsVirtualKeyCode: code, modifiers: shift ? 8 : 0 }, session);
    await command('Input.dispatchKeyEvent', { type: 'keyUp', key: keyName, code: keyName, windowsVirtualKeyCode: code, modifiers: 0 }, session);
}
const frameDoc = 'document.getElementById("loginFormFrame").contentDocument';
const isOpen = 'document.getElementById("loginOverlay").classList.contains("open")';
async function openForm(session, role) {
    await evaluate(session, 'document.getElementById("btnOpenLogin").click()');
    await waitFor(session, isOpen, 'selection modal');
    const selection = await evaluate(session, `(() => { const e=document.getElementById('loginDialog'), s=getComputedStyle(e); return {width:e.getBoundingClientRect().width,radius:s.borderRadius,shadow:s.boxShadow}; })()`);
    await evaluate(session, 'document.querySelector(' + JSON.stringify('[data-login-role="' + role + '"]') + ').click()');
    await waitFor(session, `!document.getElementById('loginFormFrame').hidden && ${frameDoc}.body.classList.contains('login-embedded') && document.getElementById('loginFormStatus').hidden`, 'embedded login form');
    return selection;
}
async function submit(session, role, secret) {
    const id = role === 'student' ? 'txtStudentID' : 'txtUsername';
    const username = role === 'student' ? 'session' : 'test-admin';
    await evaluate(session, `(() => { const d=${frameDoc}; d.getElementById(${JSON.stringify(id)}).value=${JSON.stringify(username)}; d.getElementById('txtPassword').value=${JSON.stringify(secret)}; d.getElementById('btnLogin').click(); })()`);
}
async function modalCase(role, width, height = 900) {
    const { session, context } = await page(width, height);
    const label = role + ' at ' + width + 'x' + height + 'px: ';
    try {
        await navigate(session, base + '/Default.aspx');
        const selection = await openForm(session, role);
        const first = role === 'student' ? 'txtStudentID' : 'txtUsername';
        await waitFor(session, `${frameDoc}.activeElement.id === ${JSON.stringify(first)}`, 'initial form focus');
        check(true, label + 'first credential field receives focus');
        const state = await evaluate(session, `(() => {
            const f=document.getElementById('loginFormFrame'), d=f.contentDocument, modal=document.getElementById('loginDialog');
            const m=getComputedStyle(modal), overlay=getComputedStyle(document.getElementById('loginOverlay'));
            return {width:modal.getBoundingClientRect().width,radius:m.borderRadius,shadow:m.boxShadow,background:m.backgroundColor,
                blur:overlay.backdropFilter,dim:overlay.backgroundColor,button:d.defaultView.getComputedStyle(d.getElementById('btnLogin')).backgroundColor,
                inert:document.querySelector('.home-content').inert,fields:d.querySelectorAll('input.form-control').length,
                overflow:d.documentElement.scrollWidth>f.clientWidth || document.documentElement.scrollWidth>innerWidth,
                parentForms:document.querySelectorAll('form').length,childForms:d.querySelectorAll('form').length,
                inViewport:modal.getBoundingClientRect().top >= 19.5 && modal.getBoundingClientRect().bottom <= innerHeight - 19.5}; })()`);
        check(Math.abs(state.width - selection.width) < 1 && state.radius === selection.radius && state.shadow === selection.shadow, label + 'reuses selection modal dimensions, corners and shadow');
        check(state.background === 'rgb(255, 255, 255)' && state.blur === 'blur(6px)' && state.dim === 'rgba(20, 55, 94, 0.4)', label + 'white modal with original blurred/darkened backdrop');
        check(state.button === (role === 'student' ? 'rgb(47, 123, 216)' : 'rgb(20, 55, 94)'), label + 'correct role-specific button color');
        check(state.inert && !state.overflow && state.inViewport && state.fields === 2 && state.parentForms === 1 && state.childForms === 1, label + 'responsive fields, inert background and separate Web Forms');

        await key(session, 'Tab', true);
        await waitFor(session, 'document.activeElement.id === "btnCloseModal"', 'Shift-Tab from iframe');
        await key(session, 'Tab');
        await waitFor(session, `${frameDoc}.activeElement.id === ${JSON.stringify(first)} && document.activeElement.id === 'loginFormFrame'`, 'Tab into iframe');
        await evaluate(session, `${frameDoc}.getElementById('btnLogin').focus()`);
        await key(session, 'Tab');
        await waitFor(session, 'document.activeElement.id === "btnCloseModal"', 'Tab after submit button');
        check(true, label + 'keyboard focus stays inside the modal across iframe boundaries');
        await evaluate(session, 'window.postMessage({type:"sti-login-close"},location.origin)');
        await delay(60);
        check(await evaluate(session, isOpen), label + 'ignores messages not sent by the login frame');

        // Simulate the login form outliving its original session cookie.
        await command('Network.clearBrowserCookies', {}, session);
        await submit(session, role, 'wrong-password');
        await waitFor(session, `${frameDoc}.getElementById('lblMessage') && ${frameDoc}.getElementById('lblMessage').textContent.includes('Invalid') && document.getElementById('loginFormStatus').hidden`, 'invalid credentials postback');
        check(await evaluate(session, `${isOpen} && location.pathname.endsWith('/Default.aspx') && ${frameDoc}.getElementById('txtPassword').value === ''`), label + 'failed authentication stays in Home modal and clears password');
        check(await evaluate(session, `${frameDoc}.activeElement.id === 'lblMessage' && ${frameDoc}.getElementById('lblMessage').getAttribute('role') === 'alert'`), label + 'server error is announced and focused');
        await evaluate(session, `${frameDoc}.getElementById('txtPassword').focus()`);
        await key(session, 'Escape');
        await waitFor(session, '!' + isOpen, 'Escape closes modal');
        check(await evaluate(session, 'document.activeElement.id === "btnOpenLogin" && !document.querySelector(".home-content").inert'), label + 'Escape closes and restores Home focus');

        await openForm(session, role);
        check(await evaluate(session, `${frameDoc}.getElementById('txtPassword').value === '' && ${frameDoc}.getElementById(${JSON.stringify(first)}).value === ''`), label + 'reopening discards previous credentials');
        await evaluate(session, 'document.getElementById("btnCloseModal").click()');
        await waitFor(session, '!' + isOpen, 'X closes modal');
        check(true, label + 'X closes the modal');
        await openForm(session, role);
        await submit(session, role, password);
        const destination = role === 'student' ? '/Student/Information.aspx' : '/Admin/Dashboard.aspx';
        await waitFor(session, 'location.pathname.endsWith(' + JSON.stringify(destination) + ') && document.readyState === "complete"', 'successful top-level redirect');
        check(await evaluate(session, 'window.top === window && !document.getElementById("loginFormFrame")'), label + 'successful existing handler redirects the full window to ' + destination);
    } catch (error) {
        const screenshot = await command('Page.captureScreenshot', { format: 'png' }, session);
        fs.writeFileSync(path.join(profile, 'failure-' + role + '-' + width + '.png'), Buffer.from(screenshot.data, 'base64'));
        fs.writeFileSync(path.join(profile, 'completed-checks.json'), JSON.stringify(results, null, 2));
        throw error;
    } finally { await command('Target.disposeBrowserContext', { browserContextId: context }); }
}
async function directCase(role) {
    const { session, context } = await page(375);
    try {
        const login = base + (role === 'student' ? '/Student/Login.aspx' : '/Admin/Login.aspx');
        await navigate(session, login);
        await waitFor(session, '!!window.STILoginForm', 'standalone login setup');
        check(await evaluate(session, `!document.body.classList.contains('login-embedded') && getComputedStyle(document.getElementById('loginPageOverlay')).display === 'flex' && document.getElementById('loginPageDialog').getBoundingClientRect().width <= 460`), role + ': direct URL remains a working standalone modal');
        await key(session, 'Escape');
        await waitFor(session, 'location.pathname.endsWith("/Default.aspx")', 'standalone Escape');
        check(true, role + ': standalone Escape returns safely to Home');
        await navigate(session, login);
        await evaluate(session, 'document.getElementById("btnCloseLogin").click()');
        await waitFor(session, 'location.pathname.endsWith("/Default.aspx")', 'standalone close');
        check(true, role + ': standalone X returns to Home');
    } finally { await command('Target.disposeBrowserContext', { browserContextId: context }); }
}
(async () => {
    try {
        const endpoint = await new Promise((resolve, reject) => {
            let output = '';
            const timeout = setTimeout(() => reject(new Error('Chrome did not start.')), 15000);
            browser.stderr.on('data', chunk => {
                output += chunk;
                const match = output.match(/DevTools listening on (ws:\/\/[^\s]+)/);
                if (match) { clearTimeout(timeout); resolve(match[1]); }
            });
            browser.on('error', reject);
            browser.on('exit', code => { clearTimeout(timeout); reject(new Error('Chrome exited: ' + code)); });
        });
        socket = new WebSocket(endpoint);
        await new Promise((resolve, reject) => { socket.addEventListener('open', resolve); socket.addEventListener('error', reject); });
        socket.addEventListener('message', event => {
            const data = JSON.parse(event.data);
            if (!data.id || !pending.has(data.id)) return;
            const handler = pending.get(data.id); pending.delete(data.id);
            if (data.error) handler.reject(new Error(data.error.message)); else handler.resolve(data.result);
        });
        for (const role of ['student', 'admin']) {
            for (const width of [1280, 375, 320]) await modalCase(role, width);
            await modalCase(role, 375, 420);
            await directCase(role);
        }
        await require('./Verify-PartialVoting.cjs')({
            base, password, page, navigate, evaluate, waitFor, command, check, artifacts: profile
        });
        await require('./Verify-UILayout.cjs')({
            base, password, page, navigate, evaluate, waitFor, command, check, artifacts: profile
        });
        fs.writeFileSync(path.join(profile, 'assertions.json'), JSON.stringify(results, null, 2));
        console.log('PASS: ' + checks + ' live Chrome UI assertions (all pages, validation layout, desktop/tablet/mobile, modals, postbacks, focus and redirects).');
    } catch (error) {
        console.error(error.message);
        if (socket && socket.readyState === WebSocket.OPEN) {
            try {
                const targets = await command('Target.getTargets');
                for (const target of targets.targetInfos.filter(t => t.type === 'page')) {
                    const { sessionId } = await command('Target.attachToTarget', { targetId: target.targetId, flatten: true });
                    const screenshot = await command('Page.captureScreenshot', { format: 'png' }, sessionId);
                    fs.writeFileSync(path.join(profile, 'failure-' + target.targetId + '.png'), Buffer.from(screenshot.data, 'base64'));
                }
            } catch (_) { /* Best-effort diagnostics, never credentials. */ }
        }
        console.error('Browser artifacts: ' + profile);
        process.exitCode = 1;
    } finally {
        if (socket) socket.close();
        browser.kill();
    }
})();
