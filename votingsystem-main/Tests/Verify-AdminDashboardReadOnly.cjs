/* Offline Chrome layout checks for a preview rendered by the SELECT-only C# tests.
   No login, HTTP application requests, test accounts or database writes. Node 22+. */
const fs = require('fs');
const path = require('path');
const { pathToFileURL } = require('url');
const { spawn } = require('child_process');
const preview = process.argv[2];
const artifacts = process.argv[3];
const profile = fs.mkdtempSync(path.join(artifacts, 'dashboard-browser-'));
const chrome = process.env.STI_CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const browser = spawn(chrome, ['--headless=new', '--disable-gpu', '--no-first-run', '--no-default-browser-check',
    '--disable-background-networking', '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'],
    { stdio: ['ignore', 'ignore', 'pipe'] });
let socket, nextId = 1, checks = 0;
const pending = new Map();
const results = [];
function check(condition, label) {
    if (!condition) throw new Error('FAIL: ' + label);
    checks++; results.push(label); console.log('PASS: ' + label);
}
function command(method, params = {}, sessionId) {
    return new Promise((resolve, reject) => {
        const id = nextId++;
        pending.set(id, { resolve, reject });
        socket.send(JSON.stringify({ id, method, params, ...(sessionId ? { sessionId } : {}) }));
    });
}
async function evaluate(session, expression) {
    const result = await command('Runtime.evaluate', { expression, returnByValue: true }, session);
    if (result.exceptionDetails) throw new Error(result.exceptionDetails.text);
    return result.result.value;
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
        });
        socket = new WebSocket(endpoint);
        await new Promise((resolve, reject) => { socket.addEventListener('open', resolve); socket.addEventListener('error', reject); });
        socket.addEventListener('message', event => {
            const data = JSON.parse(event.data);
            if (!data.id || !pending.has(data.id)) return;
            const handler = pending.get(data.id); pending.delete(data.id);
            if (data.error) handler.reject(new Error(data.error.message)); else handler.resolve(data.result);
        });
        const { targetId } = await command('Target.createTarget', { url: 'about:blank' });
        const { sessionId: session } = await command('Target.attachToTarget', { targetId, flatten: true });
        await command('Page.enable', {}, session);
        await command('Runtime.enable', {}, session);
        const loaded = new Promise(resolve => {
            socket.addEventListener('message', function listener(event) {
                const data = JSON.parse(event.data);
                if (data.method === 'Page.loadEventFired' && data.sessionId === session) {
                    socket.removeEventListener('message', listener); resolve();
                }
            });
        });
        await command('Page.navigate', { url: pathToFileURL(preview).href }, session);
        await loaded;
        for (const width of [1280, 820, 375, 320]) {
            await command('Emulation.setDeviceMetricsOverride', { width, height: 1000, deviceScaleFactor: 1, mobile: false }, session);
            const state = await evaluate(session, `(() => {
                const labels=Array.from(document.querySelectorAll('.stat-label'));
                const normalized=labels.map(e=>e.textContent.replace(/\\s+/g,' ').replace('Students(Current','Students (Current').replace('Voted(Current','Voted (Current').trim());
                const fit=labels.every(e=>{const r=e.getBoundingClientRect(),p=e.closest('.stat-box').getBoundingClientRect();
                    return r.left>=p.left && r.right<=p.right+1 && r.bottom<=p.bottom+1 && e.scrollWidth<=e.clientWidth+1;});
                const n=id=>Number(document.getElementById(id).textContent);
                const total=n('lblProgTotal'),voted=n('lblProgVoted'),notVoted=n('lblProgNotVoted');
                const progress=parseFloat(document.getElementById('lblVotingPercentage').textContent);
                return {normalized,fit,overflow:document.documentElement.scrollWidth>innerWidth+1,
                    consistent:voted===n('lblVotedCount') && notVoted===n('lblNotVotedCount') && voted+notVoted===total
                        && Math.abs(progress-(total===0?0:voted/total*100))<=0.051
                        && document.getElementById('progressVoting').style.width===progress+'%'};
            })()`);
            check(state.normalized.includes('Voted Students (Current Election)') && state.normalized.includes('Not Yet Voted (Current Election)'), width + 'px: election-specific card labels');
            check(state.fit && !state.overflow, width + 'px: labels fit cards without page overflow');
            check(state.consistent, width + 'px: cards, eligible total and progress remain consistent');
            const screenshot = await command('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true }, session);
            fs.writeFileSync(path.join(artifacts, 'admin-dashboard-' + width + '.png'), Buffer.from(screenshot.data, 'base64'));
        }
        fs.writeFileSync(path.join(artifacts, 'browser-assertions.json'), JSON.stringify(results, null, 2));
        console.log('PASS: ' + checks + ' offline Chrome assertions; no real application request was made.');
    } catch (error) {
        console.error(error.message); process.exitCode = 1;
    } finally {
        if (socket) socket.close();
        browser.kill();
    }
})();
