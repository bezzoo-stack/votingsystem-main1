// Real Chrome/Web Forms checks, exclusively against the runner's disposable site.
const fs=require('fs'),path=require('path'),{spawn}=require('child_process');
const base=process.argv[2],artifacts=process.argv[3],password=process.env.STI_DELETE_TEST_PASSWORD;
if(!/^http:\/\/localhost:\d+$/.test(base)||!password||!artifacts)throw Error('Use Run-ArchiveSoftDeletionTests.ps1.');
const browser=spawn(process.env.STI_CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe',[
    '--headless=new','--disable-gpu','--no-first-run','--no-default-browser-check','--disable-background-networking',
    '--remote-debugging-port=0','--user-data-dir='+fs.mkdtempSync(path.join(artifacts,'archive-browser-')),'about:blank'],{stdio:['ignore','ignore','pipe']});
let socket,next=0,checks=0;const pending=new Map();
function check(ok,label){if(!ok)throw Error(label);checks++;console.log('PASS: '+label);}
function command(method,params={},sessionId){return new Promise((resolve,reject)=>{const id=++next;pending.set(id,{resolve,reject});socket.send(JSON.stringify({id,method,params,...(sessionId?{sessionId}:{})}));});}
async function run(endpoint){
    socket=new WebSocket(endpoint);await new Promise(r=>socket.addEventListener('open',r,{once:true}));
    socket.addEventListener('message',event=>{const m=JSON.parse(event.data);if(!m.id)return;const p=pending.get(m.id);pending.delete(m.id);m.error?p.reject(Error(m.error.message)):p.resolve(m.result);});
    const {targetId}=await command('Target.createTarget',{url:'about:blank'}),{sessionId}=await command('Target.attachToTarget',{targetId,flatten:true});
    const call=(m,p)=>command(m,p,sessionId);await call('Page.enable');
    async function evaluate(expression){const r=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value;}
    async function navigation(action){
        let listener;
        const loaded=new Promise((resolve,reject)=>{const timeout=setTimeout(()=>{socket.removeEventListener('message',listener);reject(Error('Navigation timed out'));},30000);
            listener=event=>{const m=JSON.parse(event.data);if(m.method==='Page.loadEventFired'&&m.sessionId===sessionId){clearTimeout(timeout);socket.removeEventListener('message',listener);resolve();}};socket.addEventListener('message',listener);});
        await action();await loaded;await evaluate('document.fonts.ready.then(()=>true)');
    }
    const navigate=url=>navigation(()=>call('Page.navigate',{url}));
    const post=expression=>navigation(()=>evaluate(expression));
    const requestDelete=`(() => {const link=Array.from(document.querySelectorAll('a[id$="lnkViewDetails"]')).find(a=>a.getAttribute('href')==='ElectionArchives.aspx?electionId=100');if(!link)throw Error('Fixture missing');link.closest('tr').querySelector('a.archive-delete-button').click();})()`;
    await navigate(base+'/Admin/Login.aspx');
    await post(`txtUsername.value='delete-admin';txtPassword.value=${JSON.stringify(password)};btnLogin.click()`);
    check(await evaluate('location.pathname.endsWith("/Admin/Dashboard.aspx")'),'Real administrator login retains existing redirect');
    for(const [width,height] of [[1280,900],[820,900],[375,900],[320,568],[375,420]]){
        await call('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:1,mobile:false});
        await navigate(base+'/Admin/ElectionArchives.aspx');
        check(await evaluate('!archiveDeleteModal.open&&document.documentElement.scrollWidth<=innerWidth'),'Archive modal hidden initially; no page overflow at '+width+'x'+height);
        check(await evaluate(`(() => {const a=document.querySelector('a.archive-delete-button'),s=getComputedStyle(a),icon=getComputedStyle(a,'::before');return s.backgroundColor==='rgb(252, 232, 232)'&&s.color==='rgb(185, 28, 28)'&&icon.maskImage!=='none';})()`),'Soft-red Delete button has dark-red text and trash icon');
        await post(requestDelete);
        check(await evaluate('archiveDeleteModal.open&&document.activeElement.id==="btnCancelDelete"'),'Request Delete opens modal with safe Cancel focus');
        check(await evaluate(`lblDeleteElectionTitle.textContent === 'Archive <Review> "2026" & Council' && !lblDeleteElectionTitle.querySelector('*')`),'Actual election title is displayed safely, including quotes and markup characters');
        check(await evaluate('(() => {const r=archiveDeleteModal.getBoundingClientRect(),b=archiveDeleteModal.querySelector(".student-modal-body");return r.top>=0&&r.bottom<=innerHeight&&r.left>=0&&r.right<=innerWidth&&b.clientHeight>0&&getComputedStyle(b).overflowY==="auto";})()'),'Confirmation fits viewport with scrollable content');
        check(await evaluate('getComputedStyle(archiveDeleteModal).backgroundColor==="rgb(255, 255, 255)"&&getComputedStyle(archiveDeleteModal).borderRadius==="10px"&&getComputedStyle(document.body).fontFamily.includes("Inter Elections")'),'Confirmation matches admin font, white surface and rounded corners');
        for(let i=0;i<7;i++)await call('Input.dispatchKeyEvent',{type:'keyDown',key:'Tab',code:'Tab',windowsVirtualKeyCode:9});
        check(await evaluate('archiveDeleteModal.contains(document.activeElement)'),'Keyboard focus stays inside confirmation');
        if(width===1280||width===320){const image=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(artifacts,'archive-delete-'+width+'x'+height+'.png'),Buffer.from(image.data,'base64'));}
        await post('btnCloseArchiveDelete.click()');
        check(await evaluate('!archiveDeleteModal.open&&!!document.querySelector(\'a[href="ElectionArchives.aspx?electionId=100"]\')'),'Close X cancels without deleting fixture');
        await post(requestDelete);
        await navigation(async()=>{await call('Input.dispatchKeyEvent',{type:'keyDown',key:'Escape',code:'Escape',windowsVirtualKeyCode:27});await call('Input.dispatchKeyEvent',{type:'keyUp',key:'Escape',code:'Escape',windowsVirtualKeyCode:27});});
        check(await evaluate('!archiveDeleteModal.open&&!!document.querySelector(\'a[href="ElectionArchives.aspx?electionId=100"]\')'),'Escape cancels without deleting fixture');
        await post(requestDelete);await post('btnCancelDelete.click()');
        check(await evaluate('!archiveDeleteModal.open&&!!document.querySelector(\'a[href="ElectionArchives.aspx?electionId=100"]\')'),'Cancel button clears confirmation without deletion');
    }
    await post(requestDelete);await post('btnConfirmDelete.click()');
    check(await evaluate('!archiveDeleteModal.open&&lblMessage.classList.contains("message-success")&&!document.querySelector(\'a[href="ElectionArchives.aspx?electionId=100"]\')'),'Delete Election confirms disposable fixture, refreshes list and shows success');
    fs.writeFileSync(path.join(artifacts,'archive-browser-results.json'),JSON.stringify({checks,site:base,disposableFixturesOnly:true},null,2));
    console.log('PASS: '+checks+' real-browser assertions. No actual application records were deleted.');
}
let output='',started=false;
browser.stderr.on('data',chunk=>{output+=chunk;const m=/DevTools listening on (ws:\/\/[^\s]+)/.exec(output);if(m&&!started){started=true;run(m[1]).catch(e=>{console.error(e);process.exitCode=1;}).finally(()=>{if(socket)socket.close();browser.kill();});}});
browser.on('exit',code=>{if(!started){console.error('Chrome failed',code,output);process.exitCode=1;}});
