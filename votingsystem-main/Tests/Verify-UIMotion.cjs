/* Offline real-Chrome motion regressions. No npm, server, credentials or DB access.
   Run: node Tests/Verify-UIMotion.cjs */
const fs = require('fs');
const path = require('path');
const { spawn } = require('child_process');
const root = path.join(__dirname, '..');
const artifacts = fs.mkdtempSync(path.join(process.env.LOCALAPPDATA, 'Temp/opencode/sti-motion-'));
const profile = path.join(artifacts, 'chrome');
const read = name => fs.readFileSync(path.join(root, name), 'utf8');
const css = ['shared-theme.css', 'Style.css', 'Admin.css', 'AdminTheme.css', 'Dashboard.css']
    .map(name => read('Content/' + name)).join('\n');
const script = read('Content/UIMotion.js');
const pending = new Map(), errors = [], assertions = [];
let socket, session, nextId = 1;
const browser = spawn(process.env.STI_CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe', [
    '--headless=new', '--disable-gpu', '--no-first-run', '--disable-background-networking',
    '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'
], { stdio: ['ignore', 'ignore', 'pipe'] });
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
function check(condition, label) {
    if (!condition) throw Error('FAIL: ' + label);
    assertions.push(label); console.log('PASS: ' + label);
}
function command(method, params = {}, sessionId = session) {
    return new Promise((resolve, reject) => {
        const id = nextId++; pending.set(id, { resolve, reject });
        socket.send(JSON.stringify({ id, method, params, ...(sessionId ? { sessionId } : {}) }));
    });
}
async function evaluate(expression) {
    const result = await command('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
    if (result.exceptionDetails) throw Error(JSON.stringify(result.exceptionDetails));
    return result.result.value;
}
async function waitFor(expression) {
    for (let n = 0; n < 250; n++) {
        try { if (await evaluate(expression)) return; } catch (_) { /* Web Forms navigation replaces the document. */ }
        await delay(40);
    }
    throw Error('Timeout: ' + expression);
}
async function navigate(url) {
    await command('Page.navigate', { url });
    await waitFor('document.readyState==="complete"&&location.href===' + JSON.stringify(url));
}
async function liveChecks(base) {
    const password = process.env.STI_TEST_PASSWORD;
    if (!password || !/^http:\/\/localhost:\d+$/.test(base)) throw Error('Live checks require the disposable integration runner.');
    await command('Emulation.setDeviceMetricsOverride', { width: 1280, height: 900, deviceScaleFactor: 1, mobile: false });
    await navigate(base + '/Admin/Login.aspx');
    await evaluate(`document.getElementById('txtUsername').value='test-admin';document.getElementById('txtPassword').value=${JSON.stringify(password)};document.getElementById('btnLogin').click()`);
    await waitFor(`document.readyState==='complete'&&location.pathname==='/Admin/Dashboard.aspx'`);
    const pages = ['Dashboard', 'ManageElections', 'ManagePositions', 'ManageCandidates', 'ManageStudents', 'Results', 'ElectionArchives'];
    const modals = { ManageElections: ['btnCreateElection', 'electionModal', 'btnCloseElectionModal'],
        ManagePositions: ['btnAddPosition', 'positionModal', 'btnClosePositionModal'],
        ManageCandidates: ['btnAddCandidate', 'candidateModal', 'btnCloseCandidateModal'] };
    for (const name of pages) {
        await navigate(base + '/Admin/' + name + '.aspx'); await delay(380);
        check(await evaluate(`!!window.STIUIMotion&&!!document.querySelector('.admin-main > .motion-page-enter')&&document.documentElement.scrollWidth<=innerWidth`), 'Live Admin/' + name + ': shared motion initializes without layout overflow');
        if (modals[name]) {
            const [open, dialog, close] = modals[name];
            await evaluate(`document.getElementById(${JSON.stringify(open)}).click()`);
            check(await evaluate(`document.getElementById(${JSON.stringify(dialog)}).open&&getComputedStyle(document.getElementById(${JSON.stringify(dialog)})).animationName==='sti-modal-enter'`), 'Live ' + name + ': existing Add modal opens with shared animation');
            await evaluate(`document.getElementById(${JSON.stringify(close)}).click()`);
            check(await evaluate(`!document.getElementById(${JSON.stringify(dialog)}).open`), 'Live ' + name + ': existing modal closes normally');
        }
        if (name === 'Results') {
            await evaluate(`{const s=document.getElementById('ddlElection');const options=Array.from(s.options).filter(o=>Number(o.value)>0);s.value=(options.find(o=>o.text.includes('Test election'))||options[0]).value;document.getElementById('btnViewResults').click()}`);
            await waitFor(`document.readyState==='complete'&&!!document.getElementById('pnlResults')`); await delay(350);
            check(await evaluate(`document.querySelectorAll('.result-vote-track > span').length>0&&document.getAnimations().filter(a=>a.playState==='running').length===0`), 'Live results postback renders completed numeric/progress animations');
        }
        await command('Emulation.setDeviceMetricsOverride', { width: 375, height: 900, deviceScaleFactor: 1, mobile: false });
        check(await evaluate(`document.documentElement.scrollWidth<=innerWidth`), 'Live Admin/' + name + ': mobile layout preserved');
        await command('Emulation.setDeviceMetricsOverride', { width: 1280, height: 900, deviceScaleFactor: 1, mobile: false });
    }
    await navigate(base + '/Default.aspx');
    await evaluate(`document.getElementById('btnOpenLogin').click();document.querySelector('[data-login-role="student"]').click()`);
    await waitFor(`!document.getElementById('loginFormFrame').hidden&&!!document.getElementById('loginFormFrame').contentDocument.getElementById('txtStudentID')`);
    check(await evaluate(`document.querySelector('.home-content').inert&&document.getElementById('loginOverlay').classList.contains('open')`), 'Live Welcome/Student Login modal retains background isolation');
    await evaluate(`{const d=document.getElementById('loginFormFrame').contentDocument;d.getElementById('txtStudentID').value='partial-browser';d.getElementById('txtPassword').value=${JSON.stringify(password)};d.getElementById('btnLogin').click()}`);
    await waitFor(`document.readyState==='complete'&&location.pathname==='/Student/Information.aspx'`);
    check(await evaluate(`!!window.STIUIMotion&&!document.querySelector('.vote-success-check')`), 'Live modal login redirects to Student Information, without premature success animation');
    await evaluate(`document.getElementById('btnContinue').click()`);
    await waitFor(`document.readyState==='complete'&&location.pathname==='/Student/Dashboard.aspx'`);
    await evaluate(`document.querySelector('.candidate-option input').click();document.querySelector('[data-clear-position]').click()`);
    check(await evaluate(`!document.querySelector('.candidate-option input:checked')`), 'Live ballot retains existing candidate selection and clearing');
    await evaluate(`{const seen=new Set();for(const i of document.querySelectorAll('.candidate-option input')){if(!seen.has(i.name)){i.checked=true;seen.add(i.name)}}document.getElementById('btnReview').click()}`);
    await waitFor(`document.readyState==='complete'&&location.pathname==='/Student/Review.aspx'`);
    check(await evaluate(`!!window.STIUIMotion&&!document.querySelector('.vote-success-check')&&!!document.getElementById('btnConfirmVote')`), 'Live review postback remains functional and never shows success before submission');
    await evaluate(`document.getElementById('btnConfirmVote').click()`);
    await waitFor(`document.readyState==='complete'&&location.pathname==='/Student/Success.aspx'`);
    check(await evaluate(`!!document.querySelector('.vote-success-check')&&document.body.textContent.includes('successfully submitted')`), 'Live database-confirmed submission displays the success checkmark');
    const image = await command('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(path.join(artifacts, 'live-success.png'), Buffer.from(image.data, 'base64'));
    await navigate(base + '/Student/Login.aspx');
    await evaluate(`document.getElementById('txtStudentID').value='partial-browser';document.getElementById('txtPassword').value=${JSON.stringify(password)};document.getElementById('btnLogin').click()`);
    await waitFor(`document.readyState==='complete'&&location.pathname==='/Student/Information.aspx'`);
    check(await evaluate(`document.getElementById('btnContinue').disabled&&document.getElementById('btnContinue').value==='Already Voted'`), 'Live re-login still prevents a second ballot after animated success');
}
async function fixture(reduce = false) {
    await command('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: reduce ? 'reduce' : 'no-preference' }] });
    await command('Page.navigate', { url: 'about:blank' });
    await delay(40);
    await evaluate(`document.open(); document.write(${JSON.stringify(`<!doctype html><html><head><style>${css}\ndialog:not([open]){display:none}</style></head>
        <body class="admin-portal admin-dashboard-page"><form id="form1">
        <div class="admin-layout admin-dashboard"><aside class="admin-sidebar"><nav class="pill-nav"><a class="pill active" href="#">Dashboard</a></nav></aside>
        <main class="admin-main"><div class="card" id="surface"><div class="stat-grid">
        ${Array.from({ length: 7 }, (_, i) => `<div class="stat-box"><div class="stat-value"><span id="metric${i}">${i ? i * 100 : '1,000'}</span></div><div class="stat-label">Metric ${i}</div></div>`).join('')}
        </div><div class="progress-track" style="width:200px"><div class="progress-fill" id="progressVoting" style="width:60%"></div></div>
        <div class="academic-unit-track" data-program="BSIT" style="width:200px"><span style="display:block;width:40%;height:8px"></span></div>
        <svg width="76" height="76"><circle class="turnout-ring-value" r="31" cx="38" cy="38" pathLength="100" stroke-dasharray="60 100" /></svg>
        <button type="button" class="btn dashboard-live-tally" disabled aria-disabled="true">Live Tally</button>
        <div class="result-stat"><strong id="percentage">12.5%</strong></div>
        <div class="result-stat"><strong id="unavailable">Unavailable</strong></div>
        <div role="status"><div class="result-stat"><strong id="announced">30</strong></div></div>
        <div class="result-candidate" data-candidate-id="12"><div class="result-vote-metrics"><strong>50.0%</strong><span class="turnout-caption">50 votes</span></div><div class="result-vote-track"><span style="width:50%"></span></div></div>
        </div></main></div>
        <dialog class="student-modal" id="testDialog"><button type="button">Close</button></dialog>
        <div class="student-modal-overlay" id="testOverlay"><div class="student-modal">Form</div></div>
        <div class="modal-overlay" id="loginOverlay"><div class="login-modal">Login</div></div>
        <div class="student-portal"><div data-ballot-position data-max-votes="1" data-position-name="President">
        <div class="candidate-option" id="choiceA"><label><input type="radio" name="sel_1" value="1" />Candidate A</label></div>
        <div class="candidate-option" id="choiceB"><label><input type="radio" name="sel_1" value="2" />Candidate B</label></div>
        <button type="button" data-clear-position>Skip / Clear Selection</button></div>
        <div id="ballotClientMessage" hidden></div><button type="button" id="btnReview">Review</button></div>
        </form></body></html>`)}); document.close();`);
    await evaluate(`window.loads=[];window.Sys={Application:{add_load(fn){window.loads.push(fn)}}};
        window.metricNode=document.getElementById('metric0');window.enters=0;
        window.motionBars=[];{const original=Element.prototype.animate;Element.prototype.animate=function(frames,options){window.motionBars.push({frames,options});return original.call(this,frames,options)}};
        document.addEventListener('animationstart',e=>{if(e.animationName==='sti-page-enter'||e.animationName==='sti-card-enter')window.enters++});`);
    await evaluate(script);
}
(async () => {
    try {
        const endpoint = await new Promise((resolve, reject) => {
            let output = ''; const timer = setTimeout(() => reject(Error('Chrome startup timeout')), 15000);
            browser.stderr.on('data', chunk => { output += chunk; const found = output.match(/DevTools listening on (ws:\/\/[^\s]+)/);
                if (found) { clearTimeout(timer); resolve(found[1]); } });
            browser.on('error', reject);
        });
        socket = new WebSocket(endpoint);
        await new Promise(resolve => socket.addEventListener('open', resolve));
        socket.addEventListener('message', event => {
            const result = JSON.parse(event.data);
            if (result.method === 'Runtime.exceptionThrown') errors.push(result.params);
            const handler = pending.get(result.id); if (!handler) return;
            pending.delete(result.id);
            if (result.error) handler.reject(Error(result.error.message)); else handler.resolve(result.result);
        });
        const { targetId } = await command('Target.createTarget', { url: 'about:blank' });
        session = (await command('Target.attachToTarget', { targetId, flatten: true })).sessionId;
        await command('Page.enable'); await command('Runtime.enable');
        await fixture();
        await delay(80);
        check(await evaluate(`Number(metricNode.textContent.replace(/,/g,''))>0&&Number(metricNode.textContent.replace(/,/g,''))<1000&&metricNode.getAttribute('aria-label')==='1,000'`), 'Count-up runs while exposing the final accessible value');
        check(await evaluate(`window.motionBars.some(a=>a.frames[0].width==='0%'&&a.frames[1].width==='60%'&&a.options.duration===300)&&progressVoting.style.width==='60%'`), 'Progress animates without changing the authoritative inline width');
        await delay(350);
        check(await evaluate(`metricNode.textContent==='1,000'&&document.getElementById('percentage').textContent==='12.5%'&&document.getElementById('unavailable').textContent==='Unavailable'&&document.getElementById('announced').textContent==='30'&&!metricNode.hasAttribute('aria-label')`), 'Exact grouped/decimal values restored; unavailable text and live announcements left untouched');
        check(await evaluate(`window.enters===8&&getComputedStyle(progressVoting).width==='120px'&&document.querySelector('.turnout-ring-value').getAttribute('stroke-dasharray')==='60 100'`), 'One page fade, seven staggered cards and accurate completed progress');
        check(await evaluate(`getComputedStyle(document.querySelector('.dashboard-live-tally'),'::before').animationName==='none'`), 'Disabled Live Tally has no pulsing indicator');
        await evaluate(`const live=document.querySelector('.dashboard-live-tally');live.disabled=false;live.setAttribute('aria-disabled','false');`);
        check(await evaluate(`getComputedStyle(document.querySelector('.dashboard-live-tally'),'::before').animationName==='sti-live-pulse'`), 'Only enabled Live Tally pulses');
        await evaluate(`metricNode.textContent='1,010';progressVoting.style.width='75%';`);
        await delay(80);
        check(await evaluate(`Number(metricNode.textContent.replace(/,/g,''))>=1000&&Number(metricNode.textContent.replace(/,/g,''))<=1010&&window.enters===8`), 'Live numeric updates interpolate from the previous value without replaying entrances');
        await delay(320);
        check(await evaluate(`metricNode.textContent==='1,010'&&metricNode===document.getElementById('metric0')&&progressVoting.style.width==='75%'&&getComputedStyle(progressVoting).width==='150px'`), 'Updates preserve original server label nodes and final progress');
        await evaluate(`document.getElementById('metric0').outerHTML='<span id="metric0">1,020</span>';window.loads[0]();`);
        await delay(70);
        check(await evaluate(`Number(document.getElementById('metric0').textContent.replace(/,/g,''))>=1010&&window.enters===8&&window.loads.length===1`), 'UpdatePanel-style node replacement reuses prior value and registers one Sys.Application handler');
        await delay(330);
        await evaluate(script);
        check(await evaluate(`window.loads.length===1&&window.enters===8&&document.getElementById('metric0').textContent==='1,020'`), 'Repeated script evaluation is idempotent');
        await evaluate(`document.getElementById('metric0').textContent='900';`);
        await delay(50);
        await evaluate(`document.getElementById('metric0').textContent='850';`);
        await delay(340);
        check(await evaluate(`document.getElementById('metric0').textContent==='850'&&!document.getElementById('metric0').hasAttribute('aria-label')`), 'Rapid/decreasing updates cancel stale frames and restore accessible labels');
        await evaluate(`document.getElementById('metric0').firstChild.data='900';`);
        await delay(40);
        await evaluate(`document.getElementById('metric0').firstChild.data='950';`);
        await delay(340);
        check(await evaluate(`document.getElementById('metric0').textContent==='950'`), 'Direct Text-node updates cannot be overwritten by an older animation frame');
        await evaluate(`document.getElementById('metric0').textContent='2,000';`);
        await delay(40);
        await command('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }] });
        await delay(30);
        check(await evaluate(`document.getElementById('metric0').textContent==='2,000'&&document.getAnimations().length===0`), 'Enabling reduced motion immediately finishes counts and stops motion');
        await fixture(true);
        check(await evaluate(`metricNode.textContent==='1,000'&&document.getAnimations().length===0`), 'Reduced-motion initial render shows final values immediately');
        await fixture(); await delay(400);
        for (const [id, kind] of [['testDialog', 'native'], ['testOverlay', 'overlay'], ['loginOverlay', 'login']]) {
            await evaluate(`{const e=document.getElementById(${JSON.stringify(id)});${kind === 'native' ? 'e.showModal()' : "e.classList.add('open')"};}`);
            check(await evaluate(`getComputedStyle(document.querySelector(${JSON.stringify(kind === 'native' ? '#' + id : '#' + id + ' > div')})).animationName==='sti-modal-enter'`), kind + ' modal uses shared fade/scale entrance');
            await evaluate(`{const e=document.getElementById(${JSON.stringify(id)});${kind === 'native' ? 'e.close()' : "e.classList.remove('open')"};}`);
            check(await evaluate(`getComputedStyle(document.getElementById(${JSON.stringify(id)})).display==='none'`), kind + ' modal closes immediately without delaying operations');
        }
        await evaluate(read('Content/PartialVoting.js'));
        await evaluate(`document.querySelector('#choiceA input').click()`); await delay(200);
        check(await evaluate(`document.querySelector('#choiceA input').checked&&getComputedStyle(document.getElementById('choiceA')).boxShadow!=='none'`), 'Candidate selection smoothly reflects native checked state');
        await evaluate(`document.querySelector('#choiceB input').click()`);
        await waitFor(`getComputedStyle(document.getElementById('choiceA')).boxShadow==='none'`);
        check(await evaluate(`!document.querySelector('#choiceA input').checked&&getComputedStyle(document.getElementById('choiceA')).boxShadow==='none'&&getComputedStyle(document.getElementById('choiceB')).boxShadow!=='none'`), 'Radio changes deselect the previous candidate visually');
        await evaluate(`document.querySelector('[data-clear-position]').click()`);
        await waitFor(`getComputedStyle(document.getElementById('choiceB')).boxShadow==='none'`);
        check(await evaluate(`!document.querySelector('input:checked')&&getComputedStyle(document.getElementById('choiceB')).boxShadow==='none'`), 'Existing Skip/Clear resets selection styling without extra voting state');
        for (const width of [1280, 820, 375, 320]) {
            await command('Emulation.setDeviceMetricsOverride', { width, height: 900, deviceScaleFactor: 1, mobile: false });
            check(await evaluate(`document.documentElement.scrollWidth<=innerWidth`), width + 'px: no horizontal overflow');
        }
        const files = ['Default.aspx', ...['Admin', 'Student'].flatMap(dir => fs.readdirSync(path.join(root, dir))
            .filter(name => name.endsWith('.aspx') && name !== 'Logout.aspx').map(name => dir + '/' + name))];
        check(files.every(name => read(name).includes('UIMotion.js?v=20261201-1') && read(name).includes('shared-theme.css?v=20261201-motion-1')), 'Every rendered Admin/Student page shares the same versioned motion assets');
        const success = read('Student/Success.aspx.cs'), review = read('Student/Review.aspx.cs');
        check(success.includes('VotingService.HasVoted(') && success.indexOf('VotingService.HasVoted(') < success.indexOf('SecurityHelper.EndSession(')
            && review.indexOf('VotingService.CastVote(') < review.indexOf('Response.Redirect("~/Student/Success.aspx"')
            && !read('Student/Review.aspx').includes('vote-success-check') && read('Student/Success.aspx').includes('vote-success-check'), 'Success checkmark exists only behind the existing persisted-vote verification');
        if (process.argv[2]) await liveChecks(process.argv[2]);
        check(errors.length === 0, 'No browser JavaScript exceptions');
        fs.writeFileSync(path.join(artifacts, 'assertions.json'), JSON.stringify(assertions, null, 2));
        console.log('PASS: ' + assertions.length + ' motion assertions. Artifacts: ' + artifacts);
    } catch (error) { console.error(error); process.exitCode = 1; }
    finally { if (socket) socket.close(); browser.kill(); }
})();
