/* Real Chrome/Web Forms checks against a temporary copied site and SELECT-only
   real data. Never invoke a valid Save or Toggle against existing records. */
const fs = require('fs'), path = require('path'), crypto = require('crypto');
const { spawn } = require('child_process');
const [base, token, artifacts] = process.argv.slice(2);
if (!base || !token || !artifacts) throw Error('Use Run-ManageCandidatesReadOnlyTests.ps1.');
const browser = spawn(process.env.STI_CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
    ['--headless=new', '--disable-gpu', '--no-first-run', '--disable-background-networking', '--remote-debugging-port=0',
        '--user-data-dir=' + fs.mkdtempSync(path.join(artifacts, 'candidates-browser-')), 'about:blank'], { stdio: ['ignore', 'ignore', 'pipe'] });
let socket, session, nextId = 1, checks = 0;
const pending = new Map(), assertions = [], errors = [], measurements = [];
function check(value, label) { if (!value) throw Error('FAIL: ' + label); checks++; assertions.push(label); console.log('PASS: ' + label); }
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
async function screenshot(name, headerOnly = false) {
    await evaluate(`(() => {void document.body.offsetHeight;return Promise.all(document.getAnimations().filter(a=>a.effect.getComputedTiming().iterations!==Infinity).map(a=>a.finished.catch(()=>{}))).then(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r))));})()`);
    const params = { format: 'png', captureBeyondViewport: true };
    if (headerOnly) params.clip = await evaluate(`(() => {const r=document.querySelector('.positions-topbar').getBoundingClientRect();return {x:r.x,y:r.y,width:r.width,height:r.height,scale:1};})()`);
    const image = await command('Page.captureScreenshot', params), buffer = Buffer.from(image.data, 'base64');
    fs.writeFileSync(path.join(artifacts, name + '.png'), buffer);
    return crypto.createHash('sha256').update(buffer).digest('hex');
}
async function typography(selector) {
    return evaluate(`(() => {const props=['fontFamily','fontSize','fontWeight','fontStyle','lineHeight','letterSpacing'];return [...document.querySelectorAll(${JSON.stringify(selector)})].map(e=>{const s=getComputedStyle(e);return Object.fromEntries(props.map(p=>[p,s[p]]));});})()`);
}
async function sameType(selector, reference, label) {
    const actual = await typography(selector);
    measurements.push({ label, selector, reference, actual });
    fs.writeFileSync(path.join(artifacts, 'candidate-typography.json'), JSON.stringify(measurements, null, 2));
    check(actual.length > 0 && actual.every(style => JSON.stringify(style) === JSON.stringify(reference)), label);
}
async function sidebar() {
    return evaluate(`(() => {
        const props=['fontFamily','fontSize','fontWeight','lineHeight','letterSpacing','color','backgroundColor','padding','borderRadius','boxShadow'];
        return [...document.querySelectorAll('.admin-sidebar,.admin-sidebar .pill-nav a,.admin-sidebar .app-logo')].map(e=>{
            const s=getComputedStyle(e),r=e.getBoundingClientRect();return {tag:e.tagName,text:e.tagName==='A'?e.textContent.trim():'',href:e.getAttribute('href'),src:e.tagName==='IMG'?new URL(e.getAttribute('src'),location.href).pathname:null,rect:{x:r.x,y:r.y,width:r.width,height:r.height},style:Object.fromEntries(props.map(p=>[p,s[p]]))};
        });
    })()`);
}
async function search(term) {
    await evaluate(`document.getElementById('adminQuickSearch').value=${JSON.stringify(term)};document.getElementById('adminQuickSearch').dispatchEvent(new Event('input'))`);
}
(async () => {
    try {
        const endpoint = await new Promise((resolve, reject) => {
            let output = ''; const timeout = setTimeout(() => reject(Error('Chrome startup timeout')), 15000);
            browser.stderr.on('data', chunk => { output += chunk; const match = output.match(/DevTools listening on (ws:\/\/[^\s]+)/); if (match) { clearTimeout(timeout); resolve(match[1]); } });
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
        await navigate(base + '/CandidateTestSession.aspx?token=' + token);
        const expected = await evaluate('JSON.parse(document.body.textContent)');
        const metrics = [expected.records.length, new Set(expected.records.map(r => r.PositionID)).size,
            new Set(expected.records.map(r => r.PartyName.trim().toLowerCase()).filter(Boolean)).size,
            expected.records.filter(r => r.Status === 'Active').length];
        for (const width of [1300, 1280, 1024, 820, 767, 375, 320]) {
            await command('Emulation.setDeviceMetricsOverride', { width, height: 1000, deviceScaleFactor: 1, mobile: false });
            await navigate(base + '/Admin/ManagePositions.aspx');
            const metricValue = (await typography('.position-metric strong'))[0];
            const metricLabel = (await typography('.position-metric h2'))[0];
            const nameType = (await typography('.positions-list-head h2'))[0];
            await navigate(base + '/CandidateBaseline/Admin/ManageCandidates.aspx');
            const originalHeader = await screenshot('candidates-original-header-' + width, true);
            const originalSidebar = await sidebar();
            const originalTitle = (await typography('.page-title'))[0];
            const originalInput = (await typography('#txtName'))[0];
            const originalSelect = (await typography('#ddlElection'))[0];
            const originalLabel = (await typography('.field > label'))[0];
            const originalTable = (await typography('#gvCandidates td'))[0];
            const originalTableHead = (await typography('#gvCandidates th'))[0];
            await navigate(base + '/Admin/ManageCandidates.aspx');
            check(await screenshot('candidates-header-' + width, true) === originalHeader, width + 'px: shared header screenshot identical to pre-redesign header');
            const currentSidebar = await sidebar();
            fs.writeFileSync(path.join(artifacts, 'candidates-sidebar-' + width + '.json'), JSON.stringify({ original: originalSidebar, actual: currentSidebar }, null, 2));
            check(JSON.stringify(currentSidebar) === JSON.stringify(originalSidebar), width + 'px: sidebar geometry, typography, labels, links, icons/logo styling unchanged');
            check(await evaluate(`document.querySelector('.positions-year').textContent===${JSON.stringify(expected.caption)} && document.querySelector('.positions-year').title.includes(${JSON.stringify(expected.status)})`), width + 'px: real current election and accurate effective status retained');
            await sameType('.page-title', originalTitle, width + 'px: page-title typography unchanged');
            await sameType('#txtName,#txtProgram,#txtParty,#txtYearLevel,#txtPlatform', originalInput, width + 'px: original text field typography retained in modal');
            await sameType('#ddlElection,#ddlPosition,#ddlStudent', originalSelect, width + 'px: native selection control typography retained');
            await sameType('.field > label', originalLabel, width + 'px: original form labels retained');
            await sameType('.candidate-metric strong', metricValue, width + 'px: metrics use shared Positions numerical typography');
            await sameType('.candidate-metric h2', metricLabel, width + 'px: metrics use shared Positions label typography');
            if (expected.records.length) {
                await sameType('.candidate-name', nameType, width + 'px: candidate names use existing shared section typography');
                await sameType('#gvCandidates td', originalTable, width + 'px: table-content typography unchanged');
                check(await evaluate(`[...document.querySelectorAll('.candidate-photo')].every(e=>{const r=e.getBoundingClientRect();return r.width===40&&r.height===40;})`), width + 'px: 40px square portrait tiles match the reference');
            }
            await sameType('#gvCandidates th', originalTableHead, width + 'px: table-header typography unchanged');
            check(await evaluate(`JSON.stringify([...document.querySelectorAll('.candidate-metric strong')].map(e=>Number(e.textContent)))===${JSON.stringify(JSON.stringify(metrics))}`), width + 'px: all four metrics match actual visible SQL-backed records, not reference numbers');
            check(await evaluate(`document.querySelectorAll('.candidate-identity').length===${expected.records.length} && Number(document.getElementById('candidateVisibleCount').textContent)===${expected.records.length}`), width + 'px: every original candidate remains represented');
            check(await evaluate('document.documentElement.scrollWidth <= innerWidth'), width + 'px: no horizontal page overflow; wide registry scroll stays local');
            check(await evaluate(`!document.querySelector('[href*="export"],.candidate-filters,.candidate-view-toggle') && !/GPA|Accredited|Accreditation|Checksum|cryptographic/.test(document.querySelector('.candidates-workspace').textContent)`), width + 'px: unsupported grades, accreditation/auditing, export and placeholder filters omitted');
            await screenshot('candidates-' + width);
        }
        await command('Emulation.setDeviceMetricsOverride', { width: 1300, height: 1000, deviceScaleFactor: 1, mobile: false });
        await navigate(base + '/Admin/ManageCandidates.aspx');
        const actual = await evaluate(`([...document.querySelectorAll('.candidate-identity')].map(e=>{
            const row=e.closest('tr'),t=s=>row.querySelector(s)?.textContent.trim()||'';
            return {id:Number(e.dataset.candidateId),name:t('.candidate-name'),student:row.querySelector('.candidate-student').firstChild.textContent.trim(),
                election:t('.candidate-election'),position:t('.candidate-position > span'),party:t('.candidate-party'),program:t('.candidate-academic > span:first-child'),
                year:t('.candidate-year'),status:t('.candidate-status'),platform:row.querySelector('.candidate-platform').textContent,
                photo:row.querySelector('.candidate-photo img')?.getAttribute('src')||'',edit:!!row.querySelector('[id$="btnEdit"]'),toggle:row.querySelector('[id$="btnToggle"]')?.value||''};
        }))`);
        for (const record of expected.records) {
            const row = actual.find(r => r.id === record.CandidateID), fallback = (value, missing) => value.trim() ? value.trim() : missing;
            check(row && row.name === record.CandidateName.trim() && row.student === fallback(record.StudentID, 'No linked student')
                && row.election === record.ElectionTitle.trim() && row.position === record.PositionName.trim()
                && row.party === fallback(record.PartyName, 'Not specified') && row.program === fallback(record.Program, 'Program not specified')
                && row.year === fallback(record.YearLevel, 'Year not specified') && row.status === record.Status
                && row.platform === (record.Platform.trim() ? record.Platform : 'No platform provided.'), 'Candidate #' + record.CandidateID + ': name, student, election, position, affiliation, academic details, status and full platform agree with database');
            check(row.edit === record.CanEdit && row.toggle === (record.CanEdit ? record.Status === 'Active' ? 'Deactivate' : 'Enable' : ''), 'Candidate #' + record.CandidateID + ': original Edit/Enable/Deactivate visibility and labels retained');
            check(record.PhotoPath ? !!row.photo : !row.photo, 'Candidate #' + record.CandidateID + ': real photo path or honest silhouette (no stock/fake portrait)');
        }
        fs.writeFileSync(path.join(artifacts, 'candidate-data-comparison.json'), JSON.stringify({ metrics, expected: expected.records, actual }, null, 2));
        await search('__no_matching_candidate_record__');
        check(await evaluate(`Number(document.getElementById('candidateVisibleCount').textContent)===0 && !document.querySelector('[data-header-feedback]').hidden && [...document.querySelectorAll('.candidate-identity')].every(e=>getComputedStyle(e.closest('tr')).display==='none')`), 'Existing shared Quick Search filters the redesigned rows and updates visible count');
        await search('');
        check(await evaluate(`Number(document.getElementById('candidateVisibleCount').textContent)===${expected.records.length}`), 'Clearing shared search restores all records and count');
        if (expected.records.length) {
            for (const field of ['CandidateName','ElectionTitle','PositionName','PartyName','Program','StudentID','Status']) {
                const value = expected.records.find(r => r[field].trim())?.[field]; if (!value) continue;
                await search(value);
                check(await evaluate('Number(document.getElementById("candidateVisibleCount").textContent)>0'), 'Shared search still finds actual ' + field);
                await search('');
            }
            await evaluate('document.querySelector(".candidate-record-details summary").click()');
            check(await evaluate('document.querySelector(".candidate-record-details").open'), 'Book/details disclosure displays existing platform and candidate ID');
            await evaluate('document.querySelector(".candidate-record-details summary").click()');
        }
        await evaluate('document.getElementById("adminHeaderHelp").click()');
        check(await evaluate('!document.querySelector("[data-header-help]").hidden'), 'Original shared header Help remains functional');
        await navigate(base + '/Admin/ManagePositions.aspx');
        const modalTitle = (await typography('#positionModal .modal-title'))[0], modalButtons = (await typography('#positionModal .student-modal-foot .btn'))[0];
        await navigate(base + '/Admin/ManageCandidates.aspx');
        await evaluate('document.getElementById("btnAddCandidate").click()');
        check(await evaluate('document.getElementById("candidateModal").open && document.activeElement.id==="txtName"'), 'Register New Candidate opens the shared-style native modal with focus');
        check(await evaluate(`(async () => {
            const form=document.getElementById('form1'),cell=document.querySelector('#gvCandidates td');
            if(!cell)return true;
            const button=document.createElement('button');button.type='submit';button.id='candidateImplicitRowAction';cell.appendChild(button);
            let submitted='';const trap=e=>{if(!e.defaultPrevented)submitted=e.submitter.id;e.preventDefault();};
            form.addEventListener('submit',trap);form.requestSubmit(button);
            await new Promise(resolve=>setTimeout(resolve,0));
            form.removeEventListener('submit',trap);button.remove();
            return submitted==='btnSaveCandidate';
        })()`), 'Open-dialog implicit submission routes to original Save, never a registry row action (test submits canceled before any request)');
        await sameType('#candidateModal .modal-title', modalTitle, 'Candidate modal heading matches existing Positions modal typography');
        await sameType('#candidateModal .student-modal-foot .btn', modalButtons, 'Candidate modal buttons match existing Positions modal typography');
        for (const width of [1300, 820, 375, 320]) {
            await command('Emulation.setDeviceMetricsOverride', { width, height: 650, deviceScaleFactor: 1, mobile: false });
            check(await evaluate(`(() => {const m=document.getElementById('candidateModal'),r=m.getBoundingClientRect(),b=m.querySelector('.student-modal-body');return r.left>=0&&r.right<=innerWidth&&r.top>=0&&r.bottom<=innerHeight&&b.scrollHeight>b.clientHeight&&getComputedStyle(b).overflowY==='auto';})()`), width + 'px: long candidate form fits viewport with shared scrolling modal body');
            await screenshot('candidates-modal-' + width);
        }
        await evaluate('document.getElementById("btnCancelAddCandidate").click()');
        check(await evaluate('!document.getElementById("candidateModal").open && document.activeElement.id==="btnAddCandidate"'), 'Add Cancel closes without postback/write and restores focus');
        await evaluate('document.getElementById("btnAddCandidate").click()');
        await command('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
        await command('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
        check(await evaluate('!document.getElementById("candidateModal").open'), 'Escape closes Add without saving');
        await command('Emulation.setDeviceMetricsOverride', { width: 1300, height: 1000, deviceScaleFactor: 1, mobile: false });
        await evaluate('document.getElementById("btnAddCandidate").click();document.getElementById("btnSaveCandidate").click()');
        await waitFor('document.readyState === "complete" && !!document.querySelector("#candidateModalMessage .message-error")');
        check(await evaluate('document.getElementById("candidateModal").open && /Please select|candidate name/.test(document.getElementById("lblMessage").textContent)'), 'Existing server-side required-field validation preserves/reopens modal with its error; no valid save submitted');
        await evaluate('document.getElementById("btnCloseCandidateModal").click()');
        if (expected.records.length) {
            const record = expected.records[0];
            await navigate(base + '/Admin/CandidateEditPreview.aspx?token=' + token + '&id=' + record.CandidateID);
            check(await evaluate(`document.getElementById('candidateModal').open && document.getElementById('hdnCandidateID').value===${JSON.stringify(String(record.CandidateID))}
                && document.getElementById('txtName').value===${JSON.stringify(record.CandidateName)} && document.getElementById('txtPlatform').value===${JSON.stringify(record.Platform)}
                && document.getElementById('ddlElection').value===${JSON.stringify(String(record.ElectionID))} && document.getElementById('ddlPosition').value===${JSON.stringify(String(record.PositionID))}`), 'Original read-only Edit handler loads real candidate fields, selections and complete platform into the modal (test-only preview if archived)');
            await screenshot('candidates-edit-modal');
            if (!record.CanEdit) {
                await evaluate('document.getElementById("btnSaveCandidate").click()');
                await waitFor('document.readyState === "complete" && !!document.querySelector("#candidateModalMessage .message-error")');
                check(await evaluate('document.getElementById("lblMessage").textContent.includes("Archived candidates are read-only") && document.getElementById("candidateModal").open'), 'Existing archive guard rejects Save before any upload or database mutation');
            }
            await evaluate('document.getElementById("btnCancelEdit").click()');
            await waitFor('document.readyState === "complete" && !document.getElementById("candidateModal").open');
            check(await evaluate('document.getElementById("hdnCandidateID").value==="0" && document.getElementById("txtName").value===""'), 'Original Edit Cancel postback resets form state without changing the candidate');
        }
        check(errors.length === 0, 'No JavaScript exceptions during rendering, search, Add/Edit/Cancel, validation and responsive modal checks');
        fs.writeFileSync(path.join(artifacts, 'candidate-assertions.json'), JSON.stringify(assertions, null, 2));
        console.log('PASS: ' + checks + ' candidate browser assertions; no valid writes/toggles were submitted against actual records.');
    } catch (error) {
        console.error(error);
        if (session) await screenshot('candidates-failure');
        process.exitCode = 1;
    } finally { if (socket) socket.close(); browser.kill(); }
})();
