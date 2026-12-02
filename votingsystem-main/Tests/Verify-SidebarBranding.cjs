/* Offline Chrome checks using the real shared sidebar/header markup and CSS.
   Optional argument: path to the pre-change Admin.css for appearance comparison.
   No server, credentials, database or npm packages. */
const fs = require('fs'), path = require('path'), { spawn } = require('child_process');
const root = path.join(__dirname, '..');
const read = file => fs.readFileSync(path.join(root, file), 'utf8');
const baseline = process.argv[2] ? fs.readFileSync(process.argv[2], 'utf8') : null;
const artifacts = fs.mkdtempSync(path.join(process.env.LOCALAPPDATA, 'Temp/opencode/sti-sidebar-'));
const logo = 'data:image/png;base64,' + fs.readFileSync(path.join(root, 'Content/Images/sti-logo.png')).toString('base64');
const header = read('Controls/SiteHeader.ascx').replace(/<%@[^]*?%>/g, '')
    .replace(/<asp:Image[^]*?\/>/, `<img class="app-logo" src="${logo}" alt="STI Logo" />`);
const sidebar = read('Controls/AdminSidebar.ascx').replace(/<%@[^]*?%>/g, '')
    .replace(/<script runat="server">[^]*?<\/script>/, '')
    .replace(/<uc:SiteHeader[^]*?\/>/, header)
    .replace(/<%= NavClass\("([^"]+)"\) %>/g, (_, page) => page === 'Dashboard.aspx' ? 'pill active' : 'pill');
const shared = read('Content/shared-theme.css') + read('Content/Style.css');
const theme = read('Content/AdminTheme.css');
const properties = ['fontFamily', 'fontSize', 'fontWeight', 'lineHeight', 'color', 'backgroundColor',
    'borderRadius', 'boxShadow', 'padding', 'gap', 'transition', 'backgroundImage'];
const pending = new Map(); let socket, session, nextId = 1, checks = 0;
const browser = spawn(process.env.STI_CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe', [
    '--headless=new', '--disable-gpu', '--no-first-run', '--disable-background-networking',
    '--remote-debugging-port=0', '--user-data-dir=' + path.join(artifacts, 'chrome'), 'about:blank'
], { stdio: ['ignore', 'ignore', 'pipe'] });
function check(value, label) { if (!value) throw Error('FAIL: ' + label); checks++; console.log('PASS: ' + label); }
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
async function render(css, bodyClass) {
    const html = `<!doctype html><html><head><style>${shared}${css}${theme}</style></head>
        <body class="admin-portal ${bodyClass}"><form><div class="admin-layout">${sidebar}
        <main class="admin-main"><div id="outside">${header}</div></main></div></form></body></html>`;
    await evaluate(`document.open();document.write(${JSON.stringify(html)});document.close()`);
    await evaluate(`Promise.all(Array.from(document.images, i=>i.decode())).then(()=>true)`);
    if (await evaluate(`innerWidth<=767`)) await evaluate(`document.querySelector('.admin-nav-toggle-label').click()`);
    return evaluate(`(()=>{
        const props=${JSON.stringify(properties)}, styles=e=>props.map(p=>getComputedStyle(e)[p]);
        const side=document.querySelector('.admin-sidebar'),logo=side.querySelector('.app-logo');
        const sr=side.getBoundingClientRect(),r=logo.getBoundingClientRect();
        return {center:Math.abs(r.x+r.width/2-(sr.x+sr.width/2)),
            logo:[r.width,r.height,...styles(logo)],
            nav:[...side.querySelectorAll('.pill')].map(e=>({html:e.innerHTML,href:e.getAttribute('href'),
                styles:styles(e),icon:getComputedStyle(e,'::before').backgroundImage,
                size:[e.getBoundingClientRect().width,e.getBoundingClientRect().height]})),
            firstNav:side.querySelector('.pill').getBoundingClientRect().top,
            titleHidden:getComputedStyle(side.querySelector('.app-header-title')).display==='none',
            dividerHidden:getComputedStyle(side.querySelector('.app-divider')).display==='none',
            outside:styles(document.querySelector('#outside .app-header-title')),
            outsideVisible:document.querySelector('#outside .app-header-title').getClientRects().length>0,
            toggle:document.getElementById('adminNavToggle').checked,
            overflow:document.documentElement.scrollWidth>innerWidth};
    })()`);
}
(async () => {
    try {
        const endpoint = await new Promise((resolve, reject) => {
            let output = ''; const timer = setTimeout(() => reject(Error('Chrome startup timed out')), 15000);
            browser.stderr.on('data', chunk => { output += chunk; const match = output.match(/DevTools listening on (ws:\/\/[^\s]+)/);
                if (match) { clearTimeout(timer); resolve(match[1]); } }); browser.on('error', reject);
        });
        socket = new WebSocket(endpoint); await new Promise(resolve => socket.addEventListener('open', resolve));
        socket.addEventListener('message', event => {
            const result = JSON.parse(event.data), handler = pending.get(result.id); if (!handler) return;
            pending.delete(result.id); if (result.error) handler.reject(Error(result.error.message)); else handler.resolve(result.result);
        });
        const { targetId } = await command('Target.createTarget', { url: 'about:blank' });
        session = (await command('Target.attachToTarget', { targetId, flatten: true })).sessionId;
        await command('Runtime.enable'); await command('Page.enable');
        const pages = fs.readdirSync(path.join(root, 'Admin')).filter(name => name.endsWith('.aspx') && read('Admin/' + name).includes('<uc:AdminSidebar'));
        for (const file of pages) check(read('Admin/' + file).includes('Admin.css?v=20261201-sidebar-1'), file + ': shared updated sidebar stylesheet');
        for (const width of [1280, 1024, 820, 767, 375, 320]) {
            await command('Emulation.setDeviceMetricsOverride', { width, height: 1000, deviceScaleFactor: 1, mobile: false });
            const original = baseline ? await render(baseline, '') : null;
            const actual = await render(read('Content/Admin.css'), '');
            check(actual.titleHidden && actual.dividerHidden && actual.center < 1, width + 'px: logo-only sidebar, horizontally centered');
            check(actual.outsideVisible && !actual.overflow && (width > 767 || actual.toggle), width + 'px: non-sidebar title, responsive layout and Menu toggle preserved');
            if (original) {
                check(JSON.stringify(actual.logo) === JSON.stringify(original.logo), width + 'px: original logo size and appearance unchanged');
                check(JSON.stringify(actual.nav) === JSON.stringify(original.nav), width + 'px: every navigation item/icon/font/color/active indicator/transition unchanged');
                check(JSON.stringify(actual.outside) === JSON.stringify(original.outside), width + 'px: shared non-sidebar header typography/colors unchanged');
                check(width <= 767 || actual.firstNav < original.firstNav, width + 'px: no leftover subtitle space');
            }
            const image = await command('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true });
            fs.writeFileSync(path.join(artifacts, 'sidebar-' + width + '.png'), Buffer.from(image.data, 'base64'));
        }
        console.log('PASS: ' + checks + ' sidebar checks. Screenshots: ' + artifacts);
    } catch (error) { console.error(error); process.exitCode = 1; }
    finally { if (socket) socket.close(); browser.kill(); }
})();
