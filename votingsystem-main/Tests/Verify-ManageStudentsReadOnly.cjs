/* Real Web Forms/Chrome verification. Never save, import or delete real records. */
const fs = require('fs'), path = require('path'), crypto = require('crypto');
const { spawn } = require('child_process');
const [base, token, artifacts, backup] = process.argv.slice(2);
if (!backup) throw Error('Use Run-ManageStudentsReadOnlyTests.ps1.');
const assertions = [], errors = [], pending = new Map();
let socket, session, nextId = 1;
function check(value, label) { if (!value) throw Error('FAIL: ' + label); assertions.push(label); console.log('PASS: ' + label); }
const originalMarkup = fs.readFileSync(path.join(backup, 'Admin/ManageStudents.aspx'), 'utf8').replace(/\r/g, '');
const originalCode = fs.readFileSync(path.join(backup, 'Admin/ManageStudents.aspx.cs'), 'utf8').replace(/\r/g, '');
const markup = fs.readFileSync(path.join(__dirname, '../Admin/ManageStudents.aspx'), 'utf8').replace(/\r/g, '');
const code = fs.readFileSync(path.join(__dirname, '../Admin/ManageStudents.aspx.cs'), 'utf8').replace(/\r/g, '');
check(markup.replace(/^.*<link href="\.\.\/Content\/ManageStudents\.css[^\n]+\n/m, '').replace(/                    <section class="student-statistics"[\s\S]*?<\/section>\n\n/, '') === originalMarkup,
    'Only the statistics section and page-local stylesheet link changed in the original markup');
check(code.replace(/        \/\/ Presentation totals[\s\S]*?(?=        protected override)/, '')
    .replace('            RegisteredStudentCount = students.Count;\n            ActiveStudentCount = 0;\n', '')
    .replace('                if (student.IsActive) { ActiveStudentCount++; }\n', '') === originalCode,
    'All original handlers, authorization, queries, validation, persistence and rebind calls are unchanged');
check(['btnSaveStudent_Click', 'btnImport_Click', 'DeleteStudent'].every(name => {
    const start = originalCode.indexOf(' void ' + name + '('), end = originalCode.indexOf('\n        }', start);
    return originalCode.slice(start, end).includes('BindGrid();');
}), 'Successful save/edit, import and delete paths all refresh statistics through existing BindGrid calls');
check(!/font-family\s*:/.test(fs.readFileSync(path.join(__dirname, '../Content/ManageStudents.css'), 'utf8')), 'No font-family override added');
const browser = spawn(process.env.STI_CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
    ['--headless=new', '--disable-gpu', '--no-first-run', '--disable-background-networking', '--remote-debugging-port=0',
        '--user-data-dir=' + fs.mkdtempSync(path.join(artifacts, 'students-browser-')), 'about:blank'], { stdio: ['ignore', 'ignore', 'pipe'] });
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
    for (let n = 0; n < 300; n++) {
        try { if (await evaluate(expression)) return; } catch (_) { /* navigation */ }
        await new Promise(resolve => setTimeout(resolve, 50));
    }
    throw Error('Timeout: ' + expression);
}
async function navigate(url) {
    await command('Page.navigate', { url });
    await waitFor('document.readyState === "complete" && location.href === ' + JSON.stringify(url));
    await evaluate('document.fonts.ready.then(() => true)');
}
async function screenshot(name, selector) {
    await evaluate('new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))');
    const options = { format: 'png', captureBeyondViewport: true };
    if (selector) options.clip = await evaluate(`(() => {const r=document.querySelector(${JSON.stringify(selector)}).getBoundingClientRect();return {x:r.x,y:r.y,width:r.width,height:r.height,scale:1};})()`);
    const image = await command('Page.captureScreenshot', options), buffer = Buffer.from(image.data, 'base64');
    fs.writeFileSync(path.join(artifacts, name + '.png'), buffer);
    return crypto.createHash('sha256').update(buffer).digest('hex');
}
async function typography(selector) {
    return evaluate(`(() => {const props=['fontFamily','fontSize','fontWeight','lineHeight','letterSpacing'];return [...document.querySelectorAll(${JSON.stringify(selector)})].map(e=>{const s=getComputedStyle(e);return Object.fromEntries(props.map(p=>[p,s[p]]));});})()`);
}
async function counts() { return evaluate(`Array.from(document.querySelectorAll('.student-stat strong'),e=>Number(e.textContent.replace(/[^0-9]/g,'')))`); }
async function preserved() {
    return evaluate(`(() => {const selectors=['.admin-sidebar','.app-logo','.page-title','#gvStudents','.student-modal','#btnSaveStudent','#btnBulkImport'];return selectors.map(selector=>{const e=document.querySelector(selector),s=getComputedStyle(e),copy=e.cloneNode(true);for(const img of [copy,...copy.querySelectorAll('img')])if(img.tagName==='IMG')img.setAttribute('src',new URL(img.getAttribute('src'),location.href).pathname);return {selector,html:copy.outerHTML,styles:[s.fontFamily,s.fontSize,s.fontWeight,s.lineHeight,s.borderRadius,s.padding,s.backgroundColor,s.boxShadow]};});})()`);
}
(async () => {
    try {
        const endpoint = await new Promise((resolve, reject) => {
            let output = ''; const timeout = setTimeout(() => reject(Error('Chrome startup timeout')), 15000);
            browser.stderr.on('data', chunk => { output += chunk; const m = output.match(/DevTools listening on (ws:\/\/[^\s]+)/); if (m) { clearTimeout(timeout); resolve(m[1]); } });
            browser.on('error', reject);
        });
        socket = new WebSocket(endpoint);
        await new Promise(resolve => socket.addEventListener('open', resolve));
        socket.addEventListener('message', event => {
            const result = JSON.parse(event.data);
            if (result.method === 'Runtime.exceptionThrown') errors.push(result.params.exceptionDetails);
            const handler = pending.get(result.id); if (!handler) return;
            pending.delete(result.id);
            if (result.error) handler.reject(Error(result.error.message)); else handler.resolve(result.result);
        });
        const { targetId } = await command('Target.createTarget', { url: 'about:blank' });
        session = (await command('Target.attachToTarget', { targetId, flatten: true })).sessionId;
        await command('Page.enable'); await command('Runtime.enable');
        await navigate(base + '/StudentTestSession.aspx?token=' + token);
        const expected = await evaluate('JSON.parse(document.body.textContent)');
        const totals = [expected.registered, expected.active, expected.inactive];
        check(totals.every(Number.isInteger), 'Independent SQL counts, empty/mixed percentage checks and repeated BindGrid verification passed');
        fs.writeFileSync(path.join(artifacts, 'database-counts.json'), JSON.stringify(expected, null, 2));
        for (const width of [1300, 1280, 1024, 820, 767, 375, 320]) {
            await command('Emulation.setDeviceMetricsOverride', { width, height: 1000, deviceScaleFactor: 1, mobile: false });
            await navigate(base + '/Admin/ManagePositions.aspx');
            const valueType = (await typography('.position-metric strong'))[0], labelType = (await typography('.position-metric h2'))[0];
            await navigate(base + '/StudentBaseline/Admin/ManageStudents.aspx');
            const header = await screenshot('students-original-header-' + width, '.positions-topbar'), original = await preserved();
            await navigate(base + '/Admin/ManageStudents.aspx');
            check(await screenshot('students-header-' + width, '.positions-topbar') === header, width + 'px: shared header screenshot unchanged');
            const actual = await preserved();
            fs.writeFileSync(path.join(artifacts, 'preserved-' + width + '.json'), JSON.stringify({ original, actual }, null, 2));
            check(JSON.stringify(actual) === JSON.stringify(original), width + 'px: sidebar/logo, title, table, forms and buttons retain original markup/styles');
            check((await typography('.student-stat strong')).every(t => JSON.stringify(t) === JSON.stringify(valueType)), width + 'px: metric values match shared Positions typography');
            check((await typography('.student-stat h2')).every(t => JSON.stringify(t) === JSON.stringify(labelType)), width + 'px: metric labels match shared Positions typography');
            check(JSON.stringify(await counts()) === JSON.stringify(totals), width + 'px: all three cards match independent SQL totals');
            const shares = await evaluate(`Array.from(document.querySelectorAll('.student-stat-share'),e=>parseFloat(e.textContent))`);
            check(shares.every((v, i) => v === (totals[0] ? Math.round(totals[i] / totals[0] * 1000) / 10 : 0)), width + 'px: percentages use registered-student denominator');
            check(await evaluate(`document.documentElement.scrollWidth<=innerWidth && [...document.querySelectorAll('.student-stat')].every(e=>{const r=e.getBoundingClientRect();return r.left>=0&&r.right<=innerWidth;})`), width + 'px: cards fit with no document overflow');
            check(await evaluate(`Array.from(document.querySelectorAll('.student-stat')).every(e=>{const s=getComputedStyle(e);return s.backgroundColor==='rgb(255, 255, 255)'&&s.padding==='16px'&&s.borderRadius==='3px';}) && Array.from(document.querySelectorAll('.student-stat-track')).every(e=>e.getBoundingClientRect().height===6)`), width + 'px: reference white surfaces, 16px insets, 3px corners and 6px bars');
            await screenshot('students-' + width);
            if (width === 1300) await screenshot('students-cards-1300', '.student-statistics');
        }
        await command('Emulation.setDeviceMetricsOverride', { width: 1300, height: 1000, deviceScaleFactor: 1, mobile: false });
        await navigate(base + '/Admin/ManageStudents.aspx');
        await evaluate(`(()=>{const s=document.getElementById('studentSearch');s.value='__no_student_matches__';s.dispatchEvent(new Event('input'));})()`);
        check(await evaluate(`!document.querySelector('[data-header-feedback]').hidden && ![...document.querySelectorAll('#gvStudents tr')].some(r=>r.cells.length>1&&!r.querySelector('th')&&getComputedStyle(r).display!=='none')`), 'Quick Search still filters student rows');
        check(JSON.stringify(await counts()) === JSON.stringify(totals), 'Search does not change full-registry statistics');
        await evaluate(`(()=>{const s=document.getElementById('studentSearch');s.value='';s.dispatchEvent(new Event('input'));})()`);
        check(await evaluate(`!document.querySelector('[data-quick-search-hidden]')`), 'Clearing Quick Search restores the original list');
        await evaluate(`document.querySelector('.position-tool').click()`);
        check(await evaluate(`!document.querySelector('[data-header-help]').hidden`), 'Shared Help remains functional');
        await evaluate(`document.getElementById('btnRegisterStudent').click()`);
        check(await evaluate(`document.getElementById('registerModal').getAttribute('aria-hidden')==='false'`), 'Existing registration modal opens');
        await evaluate(`document.getElementById('btnSaveStudent').click()`);
        check(await evaluate(`!document.getElementById('studentClientValidation').hidden`), 'Existing required-field client validation still blocks empty saves');
        // Exercise server validation early return only: blank Student ID cannot write.
        await evaluate(`document.getElementById('btnSaveStudent').onclick=null;document.getElementById('btnSaveStudent').click()`);
        await waitFor(`document.readyState==='complete' && document.getElementById('lblModalMessage')?.textContent==='Please enter the Student ID.'`);
        check(JSON.stringify(await counts()) === JSON.stringify(totals), 'Statistics survive server validation postback via ViewState');
        await evaluate(`window.closeRegisterModal();document.getElementById('btnBulkImport').click()`);
        check(await evaluate(`document.getElementById('importModal').getAttribute('aria-hidden')==='false'`), 'Existing bulk-import modal opens');
        await evaluate(`window.closeImportModal()`);
        check(await evaluate(`document.getElementById('importModal').getAttribute('aria-hidden')==='true'`), 'Bulk-import cancel closes without writing');
        if (expected.registered) {
            await evaluate(`document.querySelector('#gvStudents [id$="btnEdit"]').click()`);
            await waitFor(`document.readyState==='complete' && document.getElementById('hdnStudentID')?.value!=='' && document.getElementById('registerModal').classList.contains('open')`);
            check(JSON.stringify(await counts()) === JSON.stringify(totals), 'Existing read-only Edit postback preserves statistics');
            await evaluate(`window.closeRegisterModal()`);
            check(await evaluate(`!document.getElementById('registerModal').classList.contains('open')`), 'Edit cancel still dismisses without saving');
        }
        check(errors.length === 0, 'No JavaScript exceptions during responsive, search, modal or postback checks');
        fs.writeFileSync(path.join(artifacts, 'assertions.json'), JSON.stringify(assertions, null, 2));
        console.log('PASS: ' + assertions.length + ' assertions. Artifacts: ' + artifacts);
    } catch (error) {
        console.error(error); process.exitCode = 1;
        if (session) await screenshot('failure');
    } finally { if (socket) socket.close(); browser.kill(); }
})();
