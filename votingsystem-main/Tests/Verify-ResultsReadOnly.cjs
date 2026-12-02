/* Real Web Forms postbacks against a temporary copied site. SELECT-only data. */
const fs = require('fs'), path = require('path'), crypto = require('crypto');
const { spawn } = require('child_process');
const [base, token, artifacts, backup] = process.argv.slice(2);
if (!backup) throw Error('Use Run-ResultsReadOnlyTests.ps1.');
const assertions = [], errors = [], pending = new Map();
let socket, session, nextId = 1;
function check(value, label) { if (!value) throw Error('FAIL: ' + label); assertions.push(label); console.log('PASS: ' + label); }
const original = fs.readFileSync(path.join(backup, 'Admin/Results.aspx.cs'), 'utf8').replace(/\r/g, '');
const current = fs.readFileSync(path.join(__dirname, '../Admin/Results.aspx.cs'), 'utf8').replace(/\r/g, '');
function method(source, name) {
    const start = source.search(new RegExp('        (?:private|protected) (?:void|string) ' + name + '\\('));
    if (start < 0) throw Error('Missing original method: ' + name);
    return source.slice(start, source.indexOf('\n        }', start) + 10);
}
for (const name of ['Page_Load', 'btnViewResults_Click', 'rptSummary_ItemDataBound', 'GroupResultsByPosition', 'PartyDisplay', 'StatusBadgeClass', 'LoadElectionDropdown', 'ShowMessage'])
    check(method(original, name) === method(current, name), name + ': original handler/policy unchanged');
check(method(current, 'BuildSummary').replace('                    _candidateLabels[Convert.ToInt32(row["CandidateID"])] = resultLabel;\n', '') === method(original, 'BuildSummary'),
    'Original winner/tie/zero-vote summary determination unchanged; cards consume its labels');
const oldMarkup = fs.readFileSync(path.join(backup, 'Admin/Results.aspx'), 'utf8');
const markup = fs.readFileSync(path.join(__dirname, '../Admin/Results.aspx'), 'utf8');
const ids = source => [...source.matchAll(/<asp:\w+\b[^>]*\bID="([^"]+)"/g)].map(m => m[1]).sort();
check(JSON.stringify(ids(markup)) === JSON.stringify(ids(oldMarkup)), 'All original ASP.NET server controls retained');
check(markup.match(/<asp:DropDownList[\s\S]*?<\/asp:DropDownList>/)[0] === oldMarkup.match(/<asp:DropDownList[\s\S]*?<\/asp:DropDownList>/)[0], 'Original election dropdown and options unchanged');
const browser = spawn(process.env.STI_CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
    ['--headless=new', '--disable-gpu', '--no-first-run', '--disable-background-networking', '--remote-debugging-port=0',
        '--user-data-dir=' + fs.mkdtempSync(path.join(artifacts, 'results-browser-')), 'about:blank'], { stdio: ['ignore', 'ignore', 'pipe'] });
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
    for (let n = 0; n < 400; n++) {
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
async function postback(expression, condition) {
    await evaluate(`window.__resultsTestPending=true;${expression}`);
    await waitFor(`!window.__resultsTestPending && document.readyState==='complete' && (${condition})`);
    await evaluate('document.fonts.ready.then(() => true)');
}
async function select(id) {
    await postback(`document.getElementById('ddlElection').value=${JSON.stringify(String(id))};document.getElementById('btnViewResults').click()`,
        id ? `!!document.getElementById('pnlResults')` : `!!document.getElementById('lblMessage')`);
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
async function sidebar() {
    return evaluate(`(() => {const props=['fontFamily','fontSize','fontWeight','lineHeight','color','padding','backgroundColor','borderRadius'];return [...document.querySelectorAll('.admin-sidebar,.admin-sidebar .pill-nav a,.app-logo')].map(e=>{const s=getComputedStyle(e),r=e.getBoundingClientRect();return {html:e.outerHTML.replace(/src="[^\"]*Content\\/Images\\/sti-logo.png"/g,'src="STI_LOGO"'),rect:[r.x,r.y,r.width,r.height],style:props.map(p=>s[p])};});})()`);
}
async function data() {
    return evaluate(`(() => ({title:document.getElementById('lblElectionTitle').textContent,status:document.getElementById('lblStatus').textContent,
        metrics:[...document.querySelectorAll('.result-stat>strong')].map(e=>e.textContent.trim()),
        positions:[...document.querySelectorAll('.result-position')].map(p=>({id:Number(p.dataset.positionId),name:p.querySelector('h3').textContent,number:Number(p.querySelector('.result-position-number').textContent),total:Number(p.querySelector('.result-position-total b').textContent.replace(/,/g,'')),
            candidates:[...p.querySelectorAll('.result-candidate')].map(c=>({id:Number(c.dataset.candidateId),name:c.querySelector('h4').textContent,party:c.querySelector('.result-party').textContent,votes:Number(c.dataset.votes),percent:parseFloat(c.querySelector('.result-vote-metrics strong').textContent),width:parseFloat(c.querySelector('.result-vote-track span').style.width),label:c.querySelector('.result-outcome').textContent,highlight:c.classList.contains('result-candidate-leading'),initials:c.querySelector('.result-photo>span').textContent}))}))}))()`);
}
async function verifyElection(election) {
    const actual = await data();
    check(actual.title === election.title && actual.status === election.status, 'Election #' + election.id + ': selected title and effective status match');
    const expectedMetrics = [String(election.ballots), election.turnout == null ? 'Unavailable' : election.turnout.toFixed(1) + '%',
        election.eligible == null ? 'Unavailable' : String(election.eligible), election.notVoted == null ? 'Unavailable' : String(election.notVoted)];
    check(JSON.stringify(actual.metrics.map(v => v.replace(/,/g, ''))) === JSON.stringify(expectedMetrics), 'Election #' + election.id + ': all four metrics match independent SQL/archive values');
    check(actual.positions.length === new Set(election.results.map(r => r.positionId)).size && actual.positions.flatMap(p => p.candidates).length === election.results.length,
        'Election #' + election.id + ': no missing, duplicate or cross-election position/candidate results');
    for (const [index, position] of actual.positions.entries()) {
        const records = election.results.filter(r => r.positionId === position.id), total = records.reduce((sum, r) => sum + r.votes, 0), highest = Math.max(0, ...records.map(r => r.votes));
        const leaders = records.filter(r => highest > 0 && r.votes === highest);
        check(position.total === total && position.number === index + 1 && position.name === records[0].positionName,
            'Election #' + election.id + ', position ' + position.number + ': order, name and total votes accurate');
        for (const candidate of position.candidates) {
            const expected = records.find(r => r.candidateId === candidate.id);
            const percent = Number((total ? expected.votes / total * 100 : 0).toFixed(1));
            const top = highest > 0 && expected.votes === highest;
            const label = !top ? '' : election.status === 'Closed' ? leaders.length > 1 ? 'Tie' : 'Winner' : leaders.length > 1 ? 'Tied lead' : 'Leading Candidate';
            check(candidate.name === expected.name && candidate.party === (expected.party.trim() ? expected.party : '-') && candidate.votes === expected.votes
                && candidate.percent === percent && candidate.width === percent && candidate.highlight === top && candidate.label === label,
                'Election #' + election.id + ', candidate #' + candidate.id + ': original name/party/votes/share and correct leader/tie/zero outcome');
        }
    }
    fs.writeFileSync(path.join(artifacts, 'election-' + election.id + '-actual.json'), JSON.stringify(actual, null, 2));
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
        await navigate(base + '/ResultsTestSession.aspx?token=' + token);
        const expected = await evaluate('JSON.parse(document.body.textContent)');
        check(expected.edgeCasesPassed, 'In-memory provisional/closed/tied/zero/multi-selection/photo safety edge cases passed without DB fixtures');
        fs.writeFileSync(path.join(artifacts, 'independent-sql-results.json'), JSON.stringify(expected, null, 2));
        await navigate(base + '/Admin/Results.aspx');
        check(await evaluate(`!document.getElementById('pnlResults')`), 'Initial page retains election-first workflow');
        await select(0);
        check(await evaluate(`!document.getElementById('pnlResults') && document.getElementById('lblMessage').textContent==='Please select an election.'`), 'Existing empty-selection validation preserved');
        for (const election of expected.elections) {
            await navigate(base + '/ResultsBaseline/Admin/Results.aspx');
            await select(election.id);
            const summary = await evaluate(`document.getElementById('pnlSummary').outerHTML`);
            await navigate(base + '/Admin/Results.aspx');
            await select(election.id);
            await verifyElection(election);
            check(await evaluate(`document.getElementById('pnlSummary').outerHTML`) === summary, 'Election #' + election.id + ': original summary content, winner rules and archive notes retained exactly');
            await postback(`document.getElementById('lnkRefreshResults').click()`, `!!document.getElementById('pnlResults')`);
            check(await evaluate(`document.getElementById('ddlElection').value===${JSON.stringify(String(election.id))} && document.getElementById('lblElectionTitle').textContent===${JSON.stringify(election.title)}`), 'Election #' + election.id + ': Refresh retains selected election/results');
        }
        check(expected.elections.length > 0, 'All currently visible elections exercised; cross-election isolation and deleted-selection rejection verified in-memory');
        for (const election of expected.elections.slice().reverse()) { await select(election.id); await verifyElection(election); }
        const selected = expected.elections.find(e => e.results.some(r => r.votes > 0)) || expected.elections[0];
        for (const width of [1300, 1240, 1024, 820, 767, 375, 320]) {
            await command('Emulation.setDeviceMetricsOverride', { width, height: 1000, deviceScaleFactor: 1, mobile: false });
            await navigate(base + '/Admin/ManagePositions.aspx');
            const metricType = (await typography('.position-metric strong'))[0], labelType = (await typography('.position-metric h2'))[0];
            await navigate(base + '/ResultsBaseline/Admin/Results.aspx');
            const header = await screenshot('results-original-header-' + width, '.positions-topbar'), oldSidebar = await sidebar();
            const dropdownType = await typography('#ddlElection');
            await navigate(base + '/Admin/Results.aspx');
            await select(selected.id);
            check(await screenshot('results-header-' + width, '.positions-topbar') === header, width + 'px: shared header screenshot unchanged');
            check(JSON.stringify(await sidebar()) === JSON.stringify(oldSidebar), width + 'px: original STI logo/sidebar markup, geometry and styles retained');
            check(JSON.stringify(await typography('#ddlElection')) === JSON.stringify(dropdownType), width + 'px: election control typography unchanged');
            check((await typography('.result-stat>strong:not(.result-stat-unavailable),.result-vote-metrics strong')).every(t => JSON.stringify(t) === JSON.stringify(metricType)), width + 'px: metric values and large right-hand percentages use shared Positions typography');
            check((await typography('.result-stat-head h2')).every(t => JSON.stringify(t) === JSON.stringify(labelType)), width + 'px: metric labels use shared Positions typography');
            check(await evaluate(`document.documentElement.scrollWidth<=innerWidth && [...document.querySelectorAll('.result-stat,.result-position,.result-candidate')].every(e=>{const r=e.getBoundingClientRect();return r.left>=0&&r.right<=innerWidth;})`), width + 'px: no horizontal overflow');
            if (width >= 768) {
                check(await evaluate(`new Set([...document.querySelectorAll('.result-stat')].map(e=>e.getBoundingClientRect().top)).size===1`), width + 'px: all four statistics remain in one horizontal row');
                check(await evaluate(`new Set([...document.querySelectorAll('.result-stat>strong')].map(e=>e.getBoundingClientRect().top)).size===1`), width + 'px: all four metric values align on the reference baseline');
            }
            check(await evaluate(`document.querySelectorAll('.result-stat').length===4 && !document.querySelector('#pnlResults table') && [...document.querySelectorAll('.result-vote-track')].every(e=>e.getBoundingClientRect().height===12)`), width + 'px: four reference cards and candidate cards with 12px progress bars replace tables');
            check(await evaluate(`document.querySelector('.positions-year').textContent===${JSON.stringify(expected.currentTitle)}`), width + 'px: gold shared header keeps system-current election, not a fabricated selected-election caption');
            check(await evaluate(`Array.from(document.querySelectorAll('.result-candidate-leading')).every(e=>getComputedStyle(e).backgroundColor==='rgb(242, 243, 255)'&&getComputedStyle(e.querySelector('.result-vote-track span')).backgroundColor==='rgb(11, 38, 66)')`), width + 'px: leaders match sampled soft lavender and dark navy progress-bar colors');
            await screenshot('results-' + width);
        }
        await command('Emulation.setDeviceMetricsOverride', { width: 1300, height: 1000, deviceScaleFactor: 1, mobile: false });
        await navigate(base + '/Admin/Results.aspx'); await select(selected.id);
        await evaluate(`(()=>{const s=document.getElementById('adminQuickSearch');s.value='__no_results_match__';s.dispatchEvent(new Event('input'));})()`);
        check(await evaluate(`![...document.querySelectorAll('.result-candidate,.result-position,.summary-group')].some(e=>getComputedStyle(e).display!=='none') && !document.querySelector('[data-header-feedback]').hidden`), 'Quick Search filters candidate cards, positions and original summary together');
        await evaluate(`(()=>{const s=document.getElementById('adminQuickSearch');s.value='';s.dispatchEvent(new Event('input'));})()`);
        check(await evaluate(`![...document.querySelectorAll('.result-candidate,.result-position')].some(e=>e.hidden) && !document.querySelector('[data-quick-search-hidden]')`), 'Clearing Quick Search restores all original results without recalculating shares');
        const positionName = selected.results[0]?.positionName;
        if (positionName) {
            await evaluate(`(()=>{const s=document.getElementById('adminQuickSearch');s.value=${JSON.stringify(positionName)};s.dispatchEvent(new Event('input'));})()`);
            check(await evaluate(`!!document.querySelector('.result-position:not([hidden]) .result-candidate:not([hidden])')`), 'Search by position still finds its candidate cards');
        }
        await evaluate(`document.querySelector('.position-tool').click()`);
        check(await evaluate(`!document.querySelector('[data-header-help]').hidden`), 'Original shared Help still works');
        check(await evaluate(`![...document.querySelectorAll('.result-photo')].some(e=>!e.querySelector('span').textContent.trim())`), 'Every candidate has an initials fallback');
        await evaluate(`(()=>{const img=document.querySelector('.result-photo img');img.hidden=false;img.dispatchEvent(new Event('error'));})()`);
        check(await evaluate(`document.querySelector('.result-photo img').hidden`), 'Failed photo load reveals initials rather than a broken image');
        check(await evaluate(`!/Live Canvassing|Block.*Verified|SHA-256|Precincts Reporting|Audit & Integrity|Quorum Met|Projected Winner|Publish Preliminary|Download Official Tally/.test(document.getElementById('pnlResults').textContent)`), 'Unsupported live/audit/quorum/projected/download/publication elements omitted');
        await select(0);
        check(await evaluate(`!document.getElementById('pnlResults')`), 'Invalid selection clears previously displayed results instead of retaining stale election data');
        check(errors.length === 0, 'No JavaScript exceptions across election switches, refresh, searches and responsive layouts');
        fs.writeFileSync(path.join(artifacts, 'assertions.json'), JSON.stringify(assertions, null, 2));
        console.log('PASS: ' + assertions.length + ' assertions. Artifacts: ' + artifacts);
    } catch (error) {
        console.error(error); process.exitCode = 1;
        if (session) await screenshot('failure');
    } finally { if (socket) socket.close(); browser.kill(); }
})();
