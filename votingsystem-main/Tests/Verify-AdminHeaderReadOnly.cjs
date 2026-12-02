/* Real Web Forms rendering in a temporary copied site. No record writes, test
   accounts, schema changes, or production authentication changes. Node 22+. */
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const { spawn } = require('child_process');
const [base, token, artifacts, mode] = process.argv.slice(2);
if (!base || !token || !artifacts) throw Error('Use Run-AdminHeaderReadOnlyTests.ps1.');
const browser = spawn(process.env.STI_CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
    ['--headless=new', '--disable-gpu', '--no-first-run', '--disable-background-networking', '--remote-debugging-port=0',
        '--user-data-dir=' + fs.mkdtempSync(path.join(artifacts, 'header-browser-')), 'about:blank'],
    { stdio: ['ignore', 'ignore', 'pipe'] });
let socket, session, nextId = 1, checks = 0;
const pending = new Map(), results = [], errors = [];
function check(value, label) {
    if (!value) throw Error('FAIL: ' + label);
    checks++; results.push(label); console.log('PASS: ' + label);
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
async function search(term) {
    await evaluate(`(() => {const s=document.querySelector('.position-search input');s.value=${JSON.stringify(term)};s.dispatchEvent(new Event('input'));})()`);
}
async function snapshot(name) {
    // Normalize ONLY the placeholder in the test browser to compare pixels; the
    // production markup retains each page's own meaningful placeholder.
    const placeholder = await evaluate(`(() => {const s=document.querySelector('.position-search input'),p=s.placeholder;s.placeholder='Quick search positions...';return p;})()`);
    await evaluate('new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))');
    const state = await evaluate(`(() => {
        const h=document.querySelector('.positions-topbar');
        const selectors=['.positions-topbar','.positions-year','.position-search','.position-search input','.position-search svg','.positions-tools','.position-tool','.position-tool svg'];
        const props=['display','position','width','height','minWidth','maxWidth','minHeight','boxSizing','paddingTop','paddingRight','paddingBottom','paddingLeft','marginTop','marginRight','marginBottom','marginLeft','gap','alignItems','justifyContent','flexGrow','flexShrink','flexBasis','order','fontFamily','fontSize','fontWeight','lineHeight','letterSpacing','color','borderTop','borderRight','borderBottom','borderLeft','borderRadius','boxShadow','fill','stroke','strokeWidth','strokeLinecap','strokeLinejoin','verticalAlign','overflow','whiteSpace','textOverflow'];
        const data=selectors.map(selector=>{
            const e=document.querySelector(selector),s=getComputedStyle(e),r=e.getBoundingClientRect();
            // The shared background's behind-content pseudo-element needs a
            // relative containing block; actual header/child rectangles must
            // still match the original static header exactly.
            return {selector,rect:{x:r.x,y:r.y,width:r.width,height:r.height},style:Object.fromEntries(props.filter(p=>selector!=='.positions-topbar'||p!=='position').map(p=>[p,s[p]]))};
        });
        const r=h.getBoundingClientRect();
        return {data,clip:{x:r.x,y:r.y,width:r.width,height:r.height,scale:1}};
    })()`);
    const image = await command('Page.captureScreenshot', { format: 'png', clip: state.clip, captureBeyondViewport: true });
    const buffer = Buffer.from(image.data, 'base64');
    fs.writeFileSync(path.join(artifacts, name + '.png'), buffer);
    await evaluate(`document.querySelector('.position-search input').placeholder=${JSON.stringify(placeholder)}`);
    return { data: state.data, hash: crypto.createHash('sha256').update(buffer).digest('hex'), file: name + '.png', clip: state.clip };
}
(async () => {
    try {
        const endpoint = await new Promise((resolve, reject) => {
            let output = '';
            const timeout = setTimeout(() => reject(Error('Chrome startup timeout')), 15000);
            browser.stderr.on('data', chunk => {
                output += chunk; const match = output.match(/DevTools listening on (ws:\/\/[^\s]+)/);
                if (match) { clearTimeout(timeout); resolve(match[1]); }
            });
            browser.on('error', reject);
        });
        socket = new WebSocket(endpoint);
        await new Promise(resolve => socket.addEventListener('open', resolve));
        socket.addEventListener('message', event => {
            const result = JSON.parse(event.data);
            if (result.method === 'Runtime.exceptionThrown') errors.push(result.params.exceptionDetails.text);
            const handler = pending.get(result.id);
            if (!handler) return;
            pending.delete(result.id);
            if (result.error) handler.reject(Error(result.error.message)); else handler.resolve(result.result);
        });
        const { targetId } = await command('Target.createTarget', { url: 'about:blank' });
        session = (await command('Target.attachToTarget', { targetId, flatten: true })).sessionId;
        await command('Page.enable'); await command('Runtime.enable');
        await navigate(base + '/HeaderTestSession.aspx?token=' + token);
        const expected = await evaluate('JSON.parse(document.body.textContent)');
        const pages = ['Dashboard', 'ManageElections', 'ManagePositions', 'ManageCandidates', 'ManageStudents', 'Results', 'ElectionArchives'];
        for (const width of [1300, 1280, 1024, 820, 767, 375, 320]) {
            await command('Emulation.setDeviceMetricsOverride', { width, height: 1000, deviceScaleFactor: 1, mobile: false });
            await navigate(base + '/Admin/OriginalManagePositions.aspx');
            const original = await snapshot('original-' + width);
            for (const page of pages) {
                await navigate(base + '/Admin/' + page + '.aspx');
                check(await evaluate(`document.querySelectorAll('.positions-topbar').length===1 && document.querySelectorAll('.position-search input').length===1
                    && document.querySelector('.positions-year').textContent===${JSON.stringify(expected.caption)}
                    && document.querySelector('.positions-year').title.includes(${JSON.stringify(expected.status)})`), width + 'px ' + page + ': one shared header, real current title/status');
                const actual = await snapshot(page + '-' + width);
                fs.writeFileSync(path.join(artifacts, page + '-' + width + '.json'), JSON.stringify({ original, actual }, null, 2));
                check(JSON.stringify(actual.data) === JSON.stringify(original.data), width + 'px ' + page + ': exact original geometry, fonts, spacing, borders and SVG styles');
                check(actual.hash === original.hash, width + 'px ' + page + ': exact screenshot match to untouched original (placeholder normalized only for comparison)');
                check(await evaluate('document.documentElement.scrollWidth <= innerWidth'), width + 'px ' + page + ': no horizontal page overflow');
            }
        }
        await command('Emulation.setDeviceMetricsOverride', { width: 1300, height: 1000, deviceScaleFactor: 1, mobile: false });
        for (const page of pages) {
            await navigate(base + '/Admin/' + page + '.aspx');
            check(await evaluate(`(() => {const s=document.querySelector('.position-search input'),e=new KeyboardEvent('keydown',{key:'Enter',cancelable:true});s.dispatchEvent(e);return e.defaultPrevented;})()`), page + ': Quick search Enter cannot submit a destructive/default action');
            const isPositions = page === 'ManagePositions';
            await search('__no_matching_admin_record_7ad21__');
            check(await evaluate(isPositions
                ? `!document.querySelector('.position-card:not([hidden])') && !document.getElementById('positionSearchEmpty').hidden`
                : `!document.querySelector('[data-header-feedback]').hidden && /No matching records|No records are displayed/.test(document.querySelector('[data-header-feedback]').textContent)`), page + ': search filters displayed records and gives honest empty feedback');
            await search('');
            check(await evaluate(isPositions ? `!document.querySelector('.position-card[hidden]')` : `!document.querySelector('[data-quick-search-hidden]') && document.querySelector('[data-header-feedback]').hidden`), page + ': clearing search restores content');
            await evaluate(`document.querySelector('.position-tool').click()`);
            check(await evaluate(isPositions ? `!document.getElementById('positionValidation').hidden` : `!document.querySelector('[data-header-help]').hidden && document.querySelector('.position-tool').getAttribute('aria-expanded')==='true'`), page + ': original help icon has working page-specific guidance');
            check(await evaluate(`document.querySelector('.app-logo').getAttribute('src').includes('sti-logo') && document.querySelectorAll('.admin-sidebar .pill-nav a').length===8`), page + ': original logo/sidebar retained');
            if (!isPositions) {
                const term = await evaluate(`(() => {
                    if (${JSON.stringify(page)}==='Dashboard') return document.querySelector('.stat-label').textContent.trim();
                    const row=[...document.querySelectorAll('table.grid tr')].find(r=>!r.querySelector('th')&&r.cells.length>1);
                    return row ? row.cells[0].textContent.trim() : '';
                })()`);
                if (term) {
                    await search(term);
                    check(await evaluate(`!document.querySelector('[data-header-feedback]').textContent.startsWith('No ')`), page + ': matching real record is found');
                    await search('');
                }
            }
        }
        // Open/cancel existing dialogs only: no saves, toggles, deletes or imports.
        for (const [page, trigger, modal, close] of [
            ['ManageElections', 'btnCreateElection', 'electionModal', 'btnCloseElectionModal'],
            ['ManagePositions', 'btnAddPosition', 'positionModal', 'btnClosePositionModal']
        ]) {
            await navigate(base + '/Admin/' + page + '.aspx');
            await evaluate(`document.getElementById(${JSON.stringify(trigger)}).click()`);
            check(await evaluate(`document.getElementById(${JSON.stringify(modal)}).open`), page + ': existing add dialog still opens');
            await evaluate(`document.getElementById(${JSON.stringify(close)}).click()`);
            check(await evaluate(`!document.getElementById(${JSON.stringify(modal)}).open`), page + ': existing close action dismisses without saving');
        }
        await navigate(base + '/Admin/ManageStudents.aspx');
        await evaluate('document.getElementById("btnRegisterStudent").click()');
        check(await evaluate('document.getElementById("registerModal").getAttribute("aria-hidden")==="false"'), 'Students: existing registration dialog still opens');
        await evaluate('window.closeRegisterModal()');
        await evaluate('document.getElementById("btnBulkImport").click()');
        check(await evaluate('document.getElementById("importModal").getAttribute("aria-hidden")==="false"'), 'Students: existing import dialog still opens');
        await evaluate('window.closeImportModal()');
        await command('Emulation.setDeviceMetricsOverride', { width: 375, height: 1000, deviceScaleFactor: 1, mobile: false });
        await navigate(base + '/Admin/Dashboard.aspx');
        await evaluate('document.getElementById("adminNavToggle").checked=true');
        check(await evaluate('getComputedStyle(document.querySelector(".admin-sidebar .pill-nav")).display==="flex"'), 'Original mobile sidebar menu still opens above the header');
        await command('Emulation.setDeviceMetricsOverride', { width: 1300, height: 1000, deviceScaleFactor: 1, mobile: false });
        // Exercise populated result filtering through its existing read-only postback.
        await navigate(base + '/Admin/Results.aspx');
        if (expected.electionId) {
            await evaluate(`document.getElementById('ddlElection').value=${JSON.stringify(String(expected.electionId))};document.getElementById('btnViewResults').click()`);
            await waitFor('document.readyState === "complete" && !!document.getElementById("pnlResults")');
            check(await evaluate(`document.querySelector('.positions-year').textContent===${JSON.stringify(expected.caption)}`), 'Results postback retains the shared current election header');
            const tables = await evaluate(`document.querySelectorAll('.position-block table').length`);
            if (tables) {
                await search('__no_matching_result__');
                check(await evaluate(`![...document.querySelectorAll('.position-block,.summary-group')].some(e=>getComputedStyle(e).display!=='none')`), 'Result tables and summary groups filter together without changing vote totals');
                await search('');
                check(await evaluate(`!document.querySelector('[data-quick-search-hidden]')`), 'Results clearing restores all original rows and summaries');
                const term = await evaluate(`document.querySelector('.position-block h3').textContent.trim()`);
                await search(term);
                check(await evaluate(`!!document.querySelector('.position-block:not([data-quick-search-hidden])')`), 'Position-name result search finds its candidate rows');
                await search('');
            }
        }
        // Archive details may be absent; do not fabricate or archive an election.
        await navigate(base + '/Admin/ElectionArchives.aspx');
        const archiveUrl = await evaluate(`document.querySelector('[id$="lnkViewDetails"]')?.href || ''`);
        if (archiveUrl) {
            await navigate(archiveUrl);
            await search('__no_matching_archive_detail__');
            check(await evaluate(`!document.querySelector('[data-header-feedback]').hidden && ![...document.querySelectorAll('table.grid tr')].some(r=>!r.querySelector('th')&&r.cells.length>1&&getComputedStyle(r).display!=='none')`), 'Archive details search filters voter and result records without altering history');
            await search('');
            check(await evaluate(`!document.querySelector('[data-quick-search-hidden]')`), 'Archive details clearing restores historical rows');
        }
        if (mode === 'typography') {
            await require('./AdminTypographyChecks.cjs')({ base, artifacts, pages, expected, command, evaluate, navigate, waitFor, check });
        }
        check(errors.length === 0, 'No JavaScript exceptions across seven pages, responsive views, searches, and read-only postback');
        fs.writeFileSync(path.join(artifacts, 'assertions.json'), JSON.stringify(results, null, 2));
        console.log('PASS: ' + checks + ' header browser assertions. Screenshots: ' + artifacts);
    } catch (error) {
        console.error(error);
        if (session) {
            const image = await command('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true });
            fs.writeFileSync(path.join(artifacts, 'failure.png'), Buffer.from(image.data, 'base64'));
        }
        process.exitCode = 1;
    } finally { if (socket) socket.close(); browser.kill(); }
})();
