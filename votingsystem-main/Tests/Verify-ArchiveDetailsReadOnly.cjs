/* Real archive UI; never confirm deletion or write database fixtures. */
const fs = require('fs'), path = require('path'), crypto = require('crypto');
const { spawn } = require('child_process');
const [base, token, artifacts, backup] = process.argv.slice(2);
if (!backup) throw Error('Use Run-ArchiveDetailsReadOnlyTests.ps1.');
const assertions = [], errors = [], pending = new Map();
let socket, session, nextId = 1;
function check(value, label) { if (!value) throw Error('FAIL: ' + label); assertions.push(label); console.log('PASS: ' + label); }
const read = file => fs.readFileSync(file, 'utf8').replace(/\r/g, '');
const oldCode = read(path.join(backup, 'Admin/ElectionArchives.aspx.cs')), code = read(path.join(__dirname, '../Admin/ElectionArchives.aspx.cs'));
function method(source, name) {
    const start = source.search(new RegExp('        (?:private|protected) (?:(?:override|static) )?(?:void|string) ' + name + '\\('));
    if (start < 0) throw Error('Missing original method: ' + name);
    return source.slice(start, source.indexOf('\n        }', start) + 10);
}
for (const name of ['OnInit','Page_Load','BindArchives','gvArchives_RowCommand','btnCancelDelete_Click','btnConfirmDelete_Click','ShowActionMessage','rptResults_ItemDataBound','DateText','CountText','ShowMessage'])
    check(method(code, name) === method(oldCode, name), name + ': original authorization, archive/list/delete/privacy/binding policy unchanged');
const oldMarkup = read(path.join(backup, 'Admin/ElectionArchives.aspx')), markup = read(path.join(__dirname, '../Admin/ElectionArchives.aspx'));
const ids = source => [...source.matchAll(/<asp:\w+\b[^>]*\bID="([^"]+)"/g)].map(m => m[1]);
check(ids(oldMarkup).every(id=>ids(markup).includes(id)), 'Every original ASP.NET control ID preserved, including candidate GridViews');
check(oldMarkup.match(/<asp:Panel ID="pnlList"[\s\S]*?<\/asp:Panel>/)[0] === markup.match(/<asp:Panel ID="pnlList"[\s\S]*?<\/asp:Panel>/)[0], 'Entire original archive list markup/actions unchanged');
check(oldMarkup.match(/<dialog[\s\S]*?<\/dialog>/)[0] === markup.match(/<dialog[\s\S]*?<\/dialog>/)[0], 'Original delete confirmation and privacy/audit warning markup unchanged');
check(read(path.join(__dirname, '../Content/ElectionArchives.css')).startsWith(read(path.join(backup, 'Content/ElectionArchives.css')).trimEnd()), 'Original list/delete styles unchanged; new rules scoped to details');
check(!/font(?:-family|-size|-weight)?\s*:/.test(read(path.join(__dirname, '../Content/ElectionArchives.css'))), 'No archive-local font family/size/weight overrides');
const browser = spawn(process.env.STI_CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
    ['--headless=new','--disable-gpu','--no-first-run','--disable-background-networking','--remote-debugging-port=0','--user-data-dir='+fs.mkdtempSync(path.join(artifacts,'archive-browser-')),'about:blank'], {stdio:['ignore','ignore','pipe']});
function command(method, params = {}, sessionId = session) {
    return new Promise((resolve,reject)=>{const id=nextId++;pending.set(id,{resolve,reject});socket.send(JSON.stringify({id,method,params,...(sessionId?{sessionId}:{})}));});
}
async function evaluate(expression) {
    const result=await command('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});
    if(result.exceptionDetails) throw Error(JSON.stringify(result.exceptionDetails));return result.result.value;
}
async function waitFor(expression) {
    for(let n=0;n<400;n++){try{if(await evaluate(expression))return;}catch(_){}await new Promise(r=>setTimeout(r,50));}throw Error('Timeout: '+expression);
}
async function navigate(url) {await command('Page.navigate',{url});await waitFor('document.readyState==="complete" && location.href==='+JSON.stringify(url));await evaluate('document.fonts.ready.then(()=>true)');}
async function postback(expression, condition) {await evaluate('window.__archiveTestPending=true;'+expression);await waitFor('!window.__archiveTestPending && document.readyState==="complete" && ('+condition+')');await evaluate('document.fonts.ready.then(()=>true)');}
async function screenshot(name, selector) {
    await evaluate('new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))');
    const options={format:'png',captureBeyondViewport:true};
    if(selector)options.clip=await evaluate(`(()=>{const r=document.querySelector(${JSON.stringify(selector)}).getBoundingClientRect();return {x:r.x,y:r.y,width:r.width,height:r.height,scale:1};})()`);
    const image=await command('Page.captureScreenshot',options),buffer=Buffer.from(image.data,'base64');fs.writeFileSync(path.join(artifacts,name+'.png'),buffer);return crypto.createHash('sha256').update(buffer).digest('hex');
}
async function appearance(selector) {
    return evaluate(`(()=>{const props=['fontFamily','fontSize','fontWeight','lineHeight','letterSpacing','color','backgroundColor','padding','borderRadius','boxShadow','gap','stroke','strokeWidth'];return [...document.querySelectorAll(${JSON.stringify(selector)})].map(e=>{const s=getComputedStyle(e);return Object.fromEntries(props.map(p=>[p,s[p]]));});})()`);
}
async function verifyArchive(archive) {
    const actual=await evaluate(`(()=>{const text=id=>document.getElementById(id)?.textContent;return {title:text('lblTitle'),id:text('lblElectionID'),period:text('lblPeriod'),start:text('lblStart'),end:text('lblEnd'),statuses:[...document.querySelectorAll('#lblStatus .badge')].map(e=>e.textContent),rule:text('lblRule'),closed:text('lblClosed'),closedBy:text('lblClosedBy'),reason:text('lblCloseReason'),archived:text('lblArchived'),cutoff:text('lblCutoff'),history:text('lblHistoryNote'),stats:['lblEligible','lblVoted','lblNotVoted','lblParticipation'].map(text),bar:parseFloat(document.querySelector('.result-turnout-track span').style.width),positions:[...document.querySelectorAll('.result-position')].map(p=>({id:Number(p.dataset.positionId),name:p.querySelector('h3').textContent,total:Number(p.querySelector('.result-position-total b').textContent.replace(/,/g,'')),candidates:[...p.querySelectorAll('.result-candidate')].map(c=>({id:Number(c.dataset.candidateId),name:c.querySelector('h4').textContent,party:c.querySelector('.result-party').textContent,votes:Number(c.dataset.votes),percent:parseFloat(c.querySelector('.result-vote-metrics strong').textContent),bar:parseFloat(c.querySelector('.result-vote-track span').style.width),outcome:c.querySelector('.result-outcome').textContent,highlight:c.classList.contains('result-candidate-leading')}))})),voters:[...document.querySelectorAll('#gvVoters tr')].filter(r=>!r.querySelector('th')&&r.cells.length===4).map(r=>[...r.cells].map(c=>c.textContent.trim())),nonVoters:[...document.querySelectorAll('#gvNonVoters tr')].filter(r=>!r.querySelector('th')&&r.cells.length===4).map(r=>[...r.cells].map(c=>c.textContent.trim()))};})()`);
    check(actual.title===archive.title&&actual.id===String(archive.id), 'Archive #'+archive.id+': selected historical title/ID accurate');
    check(actual.period===archive.start+' to '+archive.end&&actual.start===archive.start&&actual.end===archive.end, 'Archive #'+archive.id+': voting-period timestamps preserved to the second');
    check(JSON.stringify(actual.statuses)===JSON.stringify([archive.original,archive.final])&&actual.rule===archive.rule, 'Archive #'+archive.id+': original/final statuses and release rule preserved');
    check(actual.closed===archive.closed&&actual.closedBy===archive.closedBy&&actual.reason===archive.reason&&actual.archived===archive.archived&&actual.cutoff===archive.cutoff&&actual.history===archive.history, 'Archive #'+archive.id+': closure/admin/reason, UTC archive time, cutoff and history note match SQL exactly');
    check(JSON.stringify(actual.stats)===JSON.stringify([archive.eligible,archive.voted,archive.notVoted,archive.participation]), 'Archive #'+archive.id+': all four stat cards match saved archive values');
    check(actual.bar===(archive.participation==='Unavailable'?0:Math.max(0,Math.min(100,parseFloat(archive.participation)))), 'Archive #'+archive.id+': gold participation bar matches historical turnout');
    const records = rows=>rows.map(r=>[r.id,r.name,r.program,r.year]);
    check(JSON.stringify(actual.voters)===JSON.stringify(records(archive.voters)), 'Archive #'+archive.id+': original voted-student participation records preserved');
    check(JSON.stringify(actual.nonVoters)===JSON.stringify(archive.eligible==='Unavailable'?[]:records(archive.nonVoters)), 'Archive #'+archive.id+': historical non-voter privacy/availability preserved');
    check(actual.positions.flatMap(p=>p.candidates).length===archive.results.length, 'Archive #'+archive.id+': every saved candidate result retained');
    for(const position of actual.positions){
        const rows=archive.results.filter(r=>r.positionId===position.id),total=rows.reduce((s,r)=>s+r.votes,0),highest=Math.max(0,...rows.map(r=>r.votes));
        check(position.name===rows[0].positionName&&position.total===total,'Archive #'+archive.id+', position '+position.id+': historical name and total votes accurate');
        for(const candidate of position.candidates){const expected=rows.find(r=>r.candidateId===candidate.id),percent=Number((total?expected.votes/total*100:0).toFixed(1));
            check(candidate.name===expected.name&&candidate.party===(expected.party.trim()?expected.party:'—')&&candidate.votes===expected.votes&&candidate.percent===percent&&candidate.bar===percent&&candidate.outcome===(expected.votes>0&&['Winner','Tie'].includes(expected.outcome)?expected.outcome:'')&&candidate.highlight===(highest>0&&expected.votes===highest), 'Archive #'+archive.id+', candidate '+candidate.id+': archived identity/party/count/outcome and correct share preserved');
        }
    }
    fs.writeFileSync(path.join(artifacts,'archive-'+archive.id+'-actual.json'),JSON.stringify(actual,null,2));
}
(async()=>{
    try{
        const endpoint=await new Promise((resolve,reject)=>{let output='';const timeout=setTimeout(()=>reject(Error('Chrome startup timeout')),15000);browser.stderr.on('data',c=>{output+=c;const m=output.match(/DevTools listening on (ws:\/\/[^\s]+)/);if(m){clearTimeout(timeout);resolve(m[1]);}});browser.on('error',reject);});
        socket=new WebSocket(endpoint);await new Promise(resolve=>socket.addEventListener('open',resolve));
        socket.addEventListener('message',event=>{const result=JSON.parse(event.data);if(result.method==='Runtime.exceptionThrown')errors.push(result.params.exceptionDetails);const handler=pending.get(result.id);if(!handler)return;pending.delete(result.id);if(result.error)handler.reject(Error(result.error.message));else handler.resolve(result.result);});
        const {targetId}=await command('Target.createTarget',{url:'about:blank'});session=(await command('Target.attachToTarget',{targetId,flatten:true})).sessionId;
        await command('Page.enable');await command('Runtime.enable');
        await navigate(base+'/ArchiveDetailsTestSession.aspx?token='+token);const expected=await evaluate('JSON.parse(document.body.textContent)');
        check(expected.edgeCasesPassed,'In-memory tied/zero-vote/multiple-selection shares and sealed outcome checks passed');
        fs.writeFileSync(path.join(artifacts,'independent-archive-sql.json'),JSON.stringify(expected,null,2));
        check(expected.archives.length>0,'Existing visible archives available without creating records');
        for(const archive of expected.archives){await navigate(base+'/Admin/ElectionArchives.aspx');await evaluate(`document.querySelector('a[href$="electionId=${archive.id}"]').click()`);await waitFor(`document.readyState==='complete'&&!!document.getElementById('pnlDetails')`);await verifyArchive(archive);}
        const archive=expected.archives[0];
        const selectors=['.results-election-summary','.result-stat','.result-stat-head h2','.result-stat>strong','.result-stat .result-icon','.result-position','.result-candidate','.result-candidate-main','.result-photo','.result-name-line h4','.result-party','.result-vote-metrics strong','.result-vote-track'];
        const comparisons=[];
        for(const width of [1300,1240,1024,820,767,375,320]){
            await command('Emulation.setDeviceMetricsOverride',{width,height:1000,deviceScaleFactor:1,mobile:false});
            await navigate(base+'/ArchiveBaseline/Admin/ElectionArchives.aspx');const originalHeader=await screenshot('archive-original-header-'+width,'.positions-topbar'),originalList=await screenshot('archive-original-list-'+width);const originalSidebar=await appearance('.admin-sidebar,.app-logo,.admin-sidebar .pill-nav a');
            await navigate(base+'/Admin/ElectionArchives.aspx');
            check(await screenshot('archive-list-'+width)===originalList,width+'px: entire original archive list screenshot unchanged');
            await navigate(base+'/Admin/Results.aspx');await postback(`document.getElementById('ddlElection').value=${JSON.stringify(String(archive.id))};document.getElementById('btnViewResults').click()`,`!!document.getElementById('pnlResults')`);
            const reference={};for(const selector of selectors)reference[selector]=await appearance(selector);await screenshot('archive-results-reference-'+width);
            await navigate(base+'/Admin/ElectionArchives.aspx?electionId='+archive.id);
            check(await screenshot('archive-details-header-'+width,'.positions-topbar')===originalHeader,width+'px: shared top-header screenshot unchanged');
            check(JSON.stringify(await appearance('.admin-sidebar,.app-logo,.admin-sidebar .pill-nav a'))===JSON.stringify(originalSidebar),width+'px: STI logo/sidebar fonts, colors and styles unchanged');
            for(const selector of selectors){const actual=await appearance(selector),ref=reference[selector];comparisons.push({width,selector,actual,reference:ref});check(actual.length>0&&actual.every(a=>ref.some(r=>JSON.stringify(a)===JSON.stringify(r))),width+'px: '+selector+' exactly matches Results typography/colors/spacing/icons');}
            check(await evaluate(`document.querySelectorAll('.result-stat').length===4&&document.querySelectorAll('.archive-info-item').length===8&&document.documentElement.scrollWidth<=innerWidth`),width+'px: four statistics, eight information cells, no page overflow');
            check(await evaluate(`Array.from(document.querySelectorAll('.result-stat')).every(card=>{const r=card.getBoundingClientRect(),value=card.querySelector('strong').getBoundingClientRect(),head=card.querySelector('.result-stat-head').getBoundingClientRect(),bar=card.querySelector('.result-turnout-track');return head.bottom<=value.top+1&&(!bar||value.bottom<=bar.getBoundingClientRect().top+1)&&Array.from(card.querySelectorAll('.result-icon,.result-turnout-track')).every(e=>e.getBoundingClientRect().right<=r.right);})`),width+'px: full-precision turnout and longer archive labels do not overlap or escape their cards');
            if(width>=900)check(await evaluate(`new Set([...document.querySelectorAll('.result-stat')].map(e=>e.getBoundingClientRect().top)).size===1`),width+'px: all four archived metrics in one equal-width desktop row');
            else check(await evaluate(`new Set([...document.querySelectorAll('.result-stat')].map(e=>e.getBoundingClientRect().top)).size===2`),width+'px: tablet/mobile uses two compact readable statistics columns');
            check(await evaluate(`Array.from(document.querySelectorAll('.result-photo')).every(e=>{const r=e.getBoundingClientRect();return r.width===40&&r.height===40;})&&Array.from(document.querySelectorAll('.result-vote-track')).every(e=>e.getBoundingClientRect().height===8)`),width+'px: compact 40px initials and 8px progress bars retained');
            check(await evaluate(`document.getElementById('lblAutomaticArchiving').textContent.includes('automatic archiving is paused')&&document.querySelector('.archive-readonly').textContent.includes('Read-only')&&document.getElementById('lblArchived').closest('dd').textContent.includes('UTC')`),width+'px: development warning/read-only indicator/timezone distinctions preserved');
            await screenshot('archive-details-'+width);
        }
        fs.writeFileSync(path.join(artifacts,'results-reference-style-comparison.json'),JSON.stringify(comparisons,null,2));
        await command('Emulation.setDeviceMetricsOverride',{width:1300,height:1000,deviceScaleFactor:1,mobile:false});
        for(const mode of ['unavailable','zero']){
            await navigate(base+'/Admin/ArchiveDetailsPreview.aspx?token='+token+'&mode='+mode);
            check(await evaluate(`JSON.stringify(['lblEligible','lblVoted','lblNotVoted','lblParticipation'].map(id=>document.getElementById(id).textContent))===${JSON.stringify(JSON.stringify(mode==='unavailable'?['Unavailable','0','Unavailable','Unavailable']:['0','0','0','0.00%']))}`),'Test-only '+mode+' archive: historical unknowns are not replaced with current students, captured zeros stay zero');
            check(await evaluate(`document.querySelector('.result-turnout-track span').style.width==='0%'&&!document.getElementById('gvVoters').textContent.includes(${JSON.stringify(archive.voters[0]?.name||'__no_student__')})`),'Test-only '+mode+' archive: switching clears real participation records and retains zero progress');
            if(mode==='unavailable')check(await evaluate(`!!document.getElementById('lblNonVotersUnavailable')&&!document.getElementById('gvNonVoters')`),'Unavailable historical roster keeps non-voter table hidden and original warning visible');
            await screenshot('archive-fixture-'+mode);
        }
        await navigate(base+'/Admin/ElectionArchives.aspx?electionId='+archive.id);await verifyArchive(archive);
        await evaluate(`(()=>{const s=document.getElementById('adminQuickSearch');s.value='__no_archive_matches__';s.dispatchEvent(new Event('input'));})()`);
        check(await evaluate(`![...document.querySelectorAll('#pnlDetails table.grid tr')].some(r=>!r.querySelector('th')&&r.cells.length>1&&getComputedStyle(r).display!=='none')&&![...document.querySelectorAll('.result-position')].some(e=>getComputedStyle(e).display!=='none')&&!document.querySelector('[data-header-feedback]').hidden`),'Quick Search filters private participation rows and aggregate candidate cards together');
        await evaluate(`(()=>{const s=document.getElementById('adminQuickSearch');s.value='';s.dispatchEvent(new Event('input'));})()`);
        check(await evaluate(`!document.querySelector('[data-quick-search-hidden]')&&![...document.querySelectorAll('.result-position,.archive-result-cards tr')].some(e=>e.hidden)`),'Clearing Quick Search restores every participation/result record');
        await evaluate(`(()=>{const s=document.getElementById('adminQuickSearch');s.value=${JSON.stringify(archive.results[0]?.positionName||'')};s.dispatchEvent(new Event('input'));})()`);
        check(await evaluate(`!!document.querySelector('.result-position:not([hidden])')`),'Position-name search still finds archived candidate cards');
        await evaluate(`document.querySelector('.position-tool').click()`);check(await evaluate(`!document.querySelector('[data-header-help]').hidden`),'Existing shared archive Help remains functional');
        await evaluate(`document.querySelector('a[href="ElectionArchives.aspx"]').click()`);await waitFor(`document.readyState==='complete'&&!!document.getElementById('pnlList')`);
        check(await evaluate(`!document.body.classList.contains('admin-results')&&!document.getElementById('pnlDetails')`),'All Archives navigation restores the unchanged list without details-only styling');
        if(await evaluate(`!!document.querySelector('[id$="btnRequestDelete"]')`)){
            await postback(`document.querySelector('[id$="btnRequestDelete"]').click()`,`document.getElementById('archiveDeleteModal').open`);
            check(await evaluate(`document.getElementById('archiveDeleteModal').open&&document.getElementById('lblDeleteElectionTitle').textContent.length>0`),'Existing delete confirmation opens with the selected archive title (no deletion submitted)');
            await postback(`document.getElementById('btnCancelDelete').click()`,`!document.getElementById('archiveDeleteModal').open`);
            check(await evaluate(`!!document.querySelector('[id$="lnkViewDetails"]')`),'Delete cancel preserves the archive and list actions');
        }
        for(const id of expected.deleted){await navigate(base+'/Admin/ElectionArchives.aspx?electionId='+id);check(await evaluate(`!document.getElementById('pnlDetails')&&document.getElementById('lblMessage').textContent==='Election archive not found.'`),'Soft-deleted archive #'+id+' remains inaccessible');}
        await navigate(base+'/Admin/ElectionArchives.aspx?electionId=invalid');check(await evaluate(`!document.getElementById('pnlDetails')&&document.getElementById('lblMessage').textContent==='Invalid election archive ID.'`),'Invalid archive selection retains original validation');
        check(errors.length===0,'No JavaScript exceptions in archive list, responsive details, search, navigation and delete-cancel checks');
        fs.writeFileSync(path.join(artifacts,'assertions.json'),JSON.stringify(assertions,null,2));console.log('PASS: '+assertions.length+' assertions. Artifacts: '+artifacts);
    }catch(error){console.error(error);process.exitCode=1;if(session)await screenshot('failure');}finally{if(socket)socket.close();browser.kill();}
})();
