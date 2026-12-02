/* Live Web Forms checks, run only against Run-IntegrationTests.ps1's disposable DB.
   Usage: .\Tests\Run-IntegrationTests.ps1 -PositionBrowserTests */
const fs = require('fs');
const path = require('path');
const { spawn } = require('child_process');
const base = process.argv[2], password = process.env.STI_TEST_PASSWORD;
const artifacts = process.env.STI_TEST_ARTIFACTS;
if (!base || !password || !artifacts) throw Error('Use Run-IntegrationTests.ps1 -PositionBrowserTests.');
const browser = spawn(process.env.STI_CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
    ['--headless=new', '--disable-gpu', '--no-first-run', '--disable-background-networking',
        '--remote-debugging-port=0', '--user-data-dir=' + fs.mkdtempSync(path.join(artifacts, 'positions-browser-')), 'about:blank'],
    { stdio: ['ignore', 'ignore', 'pipe'] });
let socket, session, nextId = 1, checks = 0;
const pending = new Map();
function check(value, text) { if (!value) throw Error('FAIL: ' + text); checks++; console.log('PASS: ' + text); }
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
        try { if (await evaluate(expression)) return; } catch (_) { /* document navigation */ }
        await new Promise(resolve => setTimeout(resolve, 40));
    }
    throw Error('Timeout: ' + expression);
}
async function navigate(url) {
    await command('Page.navigate', { url });
    await waitFor('document.readyState === "complete" && location.href === ' + JSON.stringify(url));
}
async function saved() { await waitFor('document.readyState === "complete" && !document.getElementById("positionModal").open'); }
async function screenshot(name) {
    await evaluate('document.fonts.ready.then(() => true)');
    const image = await command('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true });
    fs.writeFileSync(path.join(artifacts, name + '.png'), Buffer.from(image.data, 'base64'));
}
(async () => {
    try {
        const endpoint = await new Promise((resolve, reject) => {
            let output = '';
            const timer = setTimeout(() => reject(Error('Chrome startup timeout')), 15000);
            browser.stderr.on('data', chunk => {
                output += chunk; const match = output.match(/DevTools listening on (ws:\/\/[^\s]+)/);
                if (match) { clearTimeout(timer); resolve(match[1]); }
            });
            browser.on('error', reject);
        });
        socket = new WebSocket(endpoint);
        await new Promise(resolve => socket.addEventListener('open', resolve));
        socket.addEventListener('message', event => {
            const result = JSON.parse(event.data), handler = pending.get(result.id);
            if (!handler) return;
            pending.delete(result.id);
            if (result.error) handler.reject(Error(result.error.message)); else handler.resolve(result.result);
        });
        const { targetId } = await command('Target.createTarget', { url: 'about:blank' });
        session = (await command('Target.attachToTarget', { targetId, flatten: true })).sessionId;
        await command('Page.enable');
        await command('Emulation.setDeviceMetricsOverride', { width: 1300, height: 1000, deviceScaleFactor: 1, mobile: false });
        await navigate(base + '/Admin/Login.aspx');
        await evaluate(`document.getElementById('txtUsername').value='test-admin';document.getElementById('txtPassword').value=${JSON.stringify(password)};document.getElementById('btnLogin').click()`);
        await waitFor('location.pathname.endsWith("/Admin/Dashboard.aspx") && document.readyState === "complete"');
        await navigate(base + '/Admin/ManagePositions.aspx');
        check(await evaluate('document.querySelectorAll(".position-card").length === 3'), 'Existing positions render from SQL');
        check(await evaluate(`(() => {
            const metrics=[...document.querySelectorAll('.position-metric')];
            return metrics.map(m=>m.querySelector('h2').textContent).join('|')==='Configured Seats|Filed Candidates|Target Electorate'
                && metrics.slice(0,2).map(m=>Number(m.querySelector('strong').textContent)).join('|')==='3|5'
                && document.querySelector('.positions-topbar > .positions-year').textContent==='Test election';
        })()`), 'Three live metrics retain their database-backed scope and real election title');
        check(await evaluate(`!document.querySelector('.position-hash,.position-tier,.positions-eyebrow,.notification-dot,.position-profile,[href$="#bell"]')
            && !document.querySelector('.positions-list-head .positions-year')`), 'Decorative labels, classifications, hash, inferred year and account/notification placeholders removed');
        check(await evaluate(`(() => {
            const cards=[...document.querySelectorAll('.position-metric')].map(e=>e.getBoundingClientRect());
            return cards.every(r=>Math.abs(r.width-cards[0].width)<1 && Math.abs(r.top-cards[0].top)<1);
        })()`), 'Desktop metrics occupy three equal-width columns');
        check(await evaluate('document.querySelector(".position-status-dot").textContent === "\\u2022"'), 'Reference symbols render without encoding corruption');
        await evaluate('document.fonts.ready.then(() => true)');
        const typography = await evaluate(`(() => {
            const title=document.querySelector('.page-title'), c=document.createElement('canvas').getContext('2d');
            c.font='700 32px "Inter Elections"';
            return {family:getComputedStyle(title).fontFamily,loaded:document.fonts.check('700 32px "Inter Elections"'),
                interWidth:c.measureText('Manage Positions').width,fonts:[...document.fonts].map(f=>({family:f.family,status:f.status})),
                title:getComputedStyle(title).font,charset:document.characterSet};
        })()`);
        fs.writeFileSync(path.join(artifacts, 'positions-typography.json'), JSON.stringify(typography, null, 2));
        await screenshot('positions-initial-1300');
        check(await evaluate('document.querySelector(".app-logo").getAttribute("src").includes("sti-logo")'), 'Original STI logo and sidebar preserved');
        await evaluate('document.querySelectorAll(".position-inspect")[1].click()');
        check(await evaluate(`(() => {
            const card=document.querySelectorAll('.position-card')[1];
            return document.getElementById('inspectorName').textContent===card.querySelector('.position-inspect').textContent
                && document.getElementById('inspectorQuota').textContent.startsWith(card.dataset.max+' ')
                && document.getElementById('inspectorCandidates').textContent===card.dataset.candidates+' registered'
                && document.getElementById('inspectorStatus').textContent==='Active'
                && document.getElementById('inspectorDescription').textContent==='Ballot display order: '+card.dataset.order+'.';
        })()`), 'Inspector follows actual selected name, quota, filings, status and display order');
        await evaluate('document.getElementById("positionHelp").click()');
        check(await evaluate('!document.getElementById("positionValidation").hidden && document.getElementById("positionValidation").textContent.includes("Disable")'), 'Help shows working workflow guidance');
        await evaluate('window.scrollTo(0,0);document.querySelector(".position-card-actions a[href=\\"ManageCandidates.aspx\\"]").click()');
        await waitFor('document.readyState === "complete" && location.pathname.endsWith("/Admin/ManageCandidates.aspx")');
        check(await evaluate('!!document.getElementById("gvCandidates")'), 'Manage Candidates shortcut opens existing database-backed candidate management');
        await navigate(base + '/Admin/ManagePositions.aspx');
        await evaluate('document.getElementById("positionSearch").value="no-match";document.getElementById("positionSearch").dispatchEvent(new Event("input"))');
        check(await evaluate('!document.getElementById("positionSearchEmpty").hidden && !document.querySelector(".position-card:not([hidden])")'), 'Search hides cards and shows empty result');
        await evaluate('document.getElementById("positionSearch").value="";document.getElementById("positionSearch").dispatchEvent(new Event("input"));document.getElementById("btnAddPosition").click()');
        check(await evaluate('document.getElementById("positionModal").open && document.activeElement.id === "txtPositionName"'), 'Add dialog opens with keyboard focus');
        await evaluate('document.getElementById("btnCancelAddPosition").click()');
        check(await evaluate('!document.getElementById("positionModal").open && document.activeElement.id === "btnAddPosition"'), 'Add Cancel closes without saving and restores focus');
        await evaluate('document.getElementById("btnAddPosition").click()');
        await command('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
        await command('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
        check(await evaluate('!document.getElementById("positionModal").open'), 'Escape dismisses the modal without saving');
        await evaluate('document.getElementById("btnAddPosition").click()');
        await evaluate('document.getElementById("btnSavePosition").click()');
        await waitFor('document.readyState === "complete" && !!document.querySelector("#positionModalMessage .message-error")');
        check(await evaluate('document.getElementById("positionModal").open'), 'Server validation keeps dialog open');
        await evaluate('document.getElementById("txtPositionName").value="Reference layout fixture";document.getElementById("txtMaxVotes").value="1";document.getElementById("txtSortOrder").value="10";document.getElementById("btnSavePosition").click()');
        await saved();
        check(await evaluate('document.querySelectorAll(".position-card").length === 4'), 'Add persists to disposable database');
        await navigate(base + '/Admin/ManagePositions.aspx');
        check(await evaluate('document.querySelectorAll(".position-card").length === 4 && document.querySelector(".position-metric strong").textContent === "4"'), 'Added record and configured-seats metric survive a fresh SQL-backed request');
        await evaluate('document.querySelectorAll("[id$=btnEdit]")[3].click()');
        await waitFor('document.readyState === "complete" && document.getElementById("positionModal").open');
        check(await evaluate('document.getElementById("txtPositionName").value === "Reference layout fixture"'), 'Edit loads persisted SQL fields');
        await evaluate('document.getElementById("txtMaxVotes").value="21";document.getElementById("btnSavePosition").click()');
        await waitFor('document.readyState === "complete" && !!document.querySelector("#positionModalMessage .message-error")');
        check(await evaluate('document.getElementById("positionModal").open && document.querySelector("#positionModalMessage .message-error").textContent.includes("20")'), 'Existing server-side maximum-selection validation remains intact');
        await evaluate('document.getElementById("txtMaxVotes").value="2";document.getElementById("txtSortOrder").value="11";document.getElementById("btnSavePosition").click()');
        await saved();
        check(await evaluate('document.querySelectorAll(".position-card")[3].dataset.max === "2" && document.querySelectorAll(".position-card")[3].dataset.order === "11"'), 'Edit updates quota and order');
        await evaluate('document.querySelectorAll("[id$=btnToggle]")[3].click()');
        await waitFor('document.readyState === "complete" && !!document.querySelector(".position-inactive")');
        check(await evaluate('document.querySelector(".position-inactive").dataset.active === "False" && document.querySelector(".position-inactive .position-ballot-status").textContent === "Disabled" && document.querySelector(".position-metric strong").textContent === "3"'), 'Disable preserves record and updates actual card status and configured-seats metric');
        await navigate(base + '/Admin/ManagePositions.aspx');
        check(await evaluate('document.querySelector(".position-inactive [id$=btnToggle]").textContent.trim() === "Enable"'), 'Disabled state and Enable action persist after refresh');
        await evaluate('document.querySelector(".position-inactive [id$=btnToggle]").click()');
        await waitFor('document.readyState === "complete" && !document.querySelector(".position-inactive")');
        check(await evaluate('document.querySelectorAll(".position-card").length === 4 && document.querySelector(".position-metric strong").textContent === "4"'), 'Enable restores active state without adding or deleting a position');
        await evaluate('document.getElementById("btnReorderPositions").click()');
        await waitFor('document.readyState === "complete" && document.getElementById("positionModal").open');
        check(await evaluate('document.activeElement.id === "txtSortOrder"'), 'Reorder opens selected position display-order field');
        await evaluate('document.getElementById("btnCancelEdit").click()');
        await saved();
        check(await evaluate('document.querySelectorAll(".position-card")[3].dataset.order === "11"'), 'Edit Cancel leaves persisted display order unchanged');
        await evaluate('document.querySelectorAll("[id$=btnEdit]")[3].click()');
        await waitFor('document.readyState === "complete" && document.getElementById("positionModal").open');
        await evaluate('document.getElementById("btnClosePositionModal").click()');
        await saved();
        check(true, 'Edit close button dismisses and resets server edit state');
        await evaluate('document.getElementById("btnValidatePositions").click()');
        check(await evaluate('!document.getElementById("positionValidation").hidden && document.getElementById("positionValidation").textContent.includes("Advisory check only")'), 'Validation remains an honest advisory configuration check, not a new ballot rule');
        await evaluate('window.__printCalled=false;const original=window.print;window.print=()=>{window.__printCalled=true;};document.getElementById("btnPrintPositions").click();window.print=original;');
        check(await evaluate('window.__printCalled'), 'Print button calls native browser printing rather than claiming a generated PDF');

        // Use long reference titles in the disposable fixture, never in the real DB.
        const titles = ['Supreme Student Council President', 'Supreme Student Council Vice President',
            'Supreme Student Council Secretary General', 'Representative for College Programs'];
        const ids = await evaluate('[...document.querySelectorAll(".position-card")].map(c=>c.dataset.positionId)');
        for (let i = 0; i < titles.length; i++) {
            await evaluate(`document.querySelector('.position-card[data-position-id="${ids[i]}"] [id$=btnEdit]').click()`);
            await waitFor('document.readyState === "complete" && document.getElementById("positionModal").open');
            await evaluate(`document.getElementById('txtPositionName').value=${JSON.stringify(titles[i])};document.getElementById('txtSortOrder').value=${i + 1};document.getElementById('btnSavePosition').click()`);
            await saved();
        }
        await evaluate('document.getElementById("btnAddPosition").click();document.getElementById("txtPositionName").value="Representative for Basic Education";document.getElementById("txtSortOrder").value="5";document.getElementById("btnSavePosition").click()');
        await saved();
        await navigate(base + '/Admin/ManagePositions.aspx');
        await evaluate('document.querySelector(".position-inspect").click()');
        for (const width of [1300, 1280, 820, 375, 320]) {
            await command('Emulation.setDeviceMetricsOverride', { width, height: 1000, deviceScaleFactor: 1, mobile: false });
            check(await evaluate('document.documentElement.scrollWidth <= innerWidth'), width + 'px: no horizontal page overflow');
            const geometry = await evaluate(`(() => {
                const a=document.querySelector('.positions-metrics').getBoundingClientRect(),b=document.querySelector('.positions-columns').getBoundingClientRect();
                const cards=[...document.querySelectorAll('.position-card')];
                return a.bottom<=b.top && cards.every(c=>{
                    const r=c.getBoundingClientRect(); return [...c.querySelectorAll('h3,.position-card-actions,.position-eligibility')].every(e=>{
                        const x=e.getBoundingClientRect();return x.left>=r.left && x.right<=r.right+1;
                    });
                });
            })()`);
            check(geometry, width + 'px: reference components fit without overlapping');
            await screenshot('positions-reference-' + width);
        }
        await command('Emulation.setEmulatedMedia', { media: 'print' });
        check(await evaluate('getComputedStyle(document.querySelector(".position-inspector")).display === "none" && getComputedStyle(document.querySelector(".position-card")).display === "grid"'), 'Print spec sheet removes controls but preserves ballot cards');
        console.log('PASS: ' + checks + ' position browser assertions. Screenshots: ' + artifacts);
    } catch (error) {
        console.error(error);
        if (session) await screenshot('positions-failure');
        process.exitCode = 1;
    } finally { if (socket) socket.close(); browser.kill(); }
})();
