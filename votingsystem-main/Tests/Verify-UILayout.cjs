/* Uses the existing disposable integration-test accounts and Chrome session.
   No production credentials, database setup or application logic lives here. */
const fs = require('fs');
const path = require('path');

module.exports = async function verifyUILayout(api) {
    const { base, password, page, navigate, evaluate, waitFor, command, check, artifacts } = api;
    const widths = [1280, 820, 375, 320];
    const start = Date.now();
    const geometry = `(() => {
        const shown=e=>e.getClientRects().length && getComputedStyle(e).visibility!=='hidden';
        const problems=[];
        if (document.documentElement.scrollWidth>innerWidth+1) problems.push('page horizontal overflow');
        for (const message of document.querySelectorAll('.message, .validation-message')) {
            if (!shown(message)) continue;
            const s=getComputedStyle(message), r=message.getBoundingClientRect();
            if (s.display!=='block' || s.position!=='static' || parseFloat(s.marginTop)<0 || parseFloat(s.marginBottom)<0)
                problems.push('message not in normal block flow: '+message.id);
            let next=message.nextElementSibling;
            while(next && !shown(next)) next=next.nextElementSibling;
            if(next && r.bottom>next.getBoundingClientRect().top+1) problems.push('message overlaps following content: '+message.id);
            if(message.scrollWidth>message.clientWidth+1) problems.push('message text overflow: '+message.id);
        }
        for (const label of document.querySelectorAll('label[for]')) {
            const field=document.getElementById(label.htmlFor);
            if (!field || !shown(label) || !shown(field) || ['checkbox','radio'].includes(field.type)) continue;
            if (label.getBoundingClientRect().bottom>field.getBoundingClientRect().top+1)
                problems.push('label overlaps field: '+field.id);
        }
        for (const field of document.querySelectorAll('.form-control, input[type="datetime-local"]')) {
            if (!shown(field)) continue;
            const r=field.getBoundingClientRect(), p=field.parentElement.getBoundingClientRect();
            if(r.left<p.left-1 || r.right>p.right+1) problems.push('field outside container: '+field.id);
        }
        for (const actions of document.querySelectorAll('.form-actions, .student-modal-foot, .page-actions')) {
            const rects=Array.from(actions.querySelectorAll('.btn')).filter(shown).map(e=>e.getBoundingClientRect());
            for(let i=0;i<rects.length;i++) for(let j=i+1;j<rects.length;j++) {
                const a=rects[i], b=rects[j];
                if(a.left<b.right-1 && a.right>b.left+1 && a.top<b.bottom-1 && a.bottom>b.top+1)
                    problems.push('overlapping action buttons');
            }
        }
        return problems;
    })()`;

    async function layout(session, label) {
        const problems = await evaluate(session, geometry);
        check(problems.length === 0, label + ': normal-flow messages, aligned fields/buttons, no page overflow' +
            (problems.length ? ' (' + problems.join(', ') + ')' : ''));
    }

    async function screenshot(session, name, width) {
        if (width !== 375 && width !== 1280) return;
        const image = await command('Page.captureScreenshot', { format: 'png', captureBeyondViewport: false }, session);
        fs.writeFileSync(path.join(artifacts, 'ui-' + name + '-' + width + '.png'), Buffer.from(image.data, 'base64'));
    }

    async function longMessage(session, label) {
        await evaluate(session, `(() => {
            const parent=document.querySelector('.student-modal-overlay.open .student-modal-body')
                || document.querySelector('.login-fields') || document.querySelector('.card');
            const message=document.createElement('span');
            message.className='message message-warning'; message.id='layoutStressMessage';
            message.textContent='Please review the information below. '.repeat(14)+'Reference: '+'X'.repeat(200);
            let anchor=parent.querySelector('.admin-form-grid, .info-grid, .stat-grid, .meta-box, .table-wrap, label, .form-actions');
            while(anchor && anchor.parentElement!==parent) anchor=anchor.parentElement;
            parent.insertBefore(message, anchor || parent.firstChild);
        })()`);
        await layout(session, label + ' with long multiline/unbroken warning');
        await evaluate(session, `(() => {
            const message=document.getElementById('layoutStressMessage');
            message.hidden=true;
            if(message.getClientRects().length) throw Error('Hidden warning is visible');
            message.remove();
        })()`);
        check(true, label + ': hidden warnings reserve no visible space');
    }

    async function login(session, role) {
        await navigate(session, base + '/' + (role === 'admin' ? 'Admin' : 'Student') + '/Login.aspx');
        await evaluate(session, `(() => {
            document.getElementById(${JSON.stringify(role === 'admin' ? 'txtUsername' : 'txtStudentID')}).value=${JSON.stringify(role === 'admin' ? 'test-admin' : 'session')};
            document.getElementById('txtPassword').value=${JSON.stringify(password)};
            document.getElementById('btnLogin').click();
        })()`);
        await waitFor(session, `document.readyState==='complete' && location.pathname.endsWith(${JSON.stringify(role === 'admin' ? '/Admin/Dashboard.aspx' : '/Student/Information.aspx')})`, role + ' login');
    }

    const adminPages = [
        ['Dashboard', null], ['ManageElections', 'btnSaveElection'],
        ['ManagePositions', 'btnSavePosition'], ['ManageCandidates', 'btnSaveCandidate'],
        ['ManageStudents', null], ['Results', 'btnViewResults']
    ];

    for (const width of widths) {
        const { session, context } = await page(width);
        try {
            await navigate(session, base + '/Default.aspx');
            await layout(session, 'Home ' + width);
            await longMessage(session, 'Home ' + width);
            await navigate(session, base + '/ErrorPage.htm');
            await layout(session, 'Error page ' + width);
            for (const role of ['student', 'admin']) {
                await navigate(session, base + '/' + (role === 'admin' ? 'Admin' : 'Student') + '/Login.aspx');
                await evaluate(session, `document.getElementById('btnLogin').click()`);
                await waitFor(session, `document.readyState==='complete' && !!document.getElementById('lblMessage')`, 'empty login validation');
                await layout(session, role + ' direct login validation ' + width);
                await longMessage(session, role + ' direct login ' + width);
                await screenshot(session, role + '-login-error', width);
            }

            await login(session, 'admin');
            for (const [name, submit] of adminPages) {
                await navigate(session, base + '/Admin/' + name + '.aspx');
                await layout(session, 'Admin/' + name + ' ' + width);
                if (submit) {
                    await evaluate(session, 'document.getElementById(' + JSON.stringify(submit) + ').click()');
                    await waitFor(session, `document.readyState==='complete' && !!document.getElementById('lblMessage')`, name + ' server validation');
                    await layout(session, 'Admin/' + name + ' server validation ' + width);
                }
                await longMessage(session, 'Admin/' + name + ' ' + width);
                await screenshot(session, 'admin-' + name.toLowerCase(), width);
                if (name === 'Results') {
                    await evaluate(session, `(() => {
                        const select=document.getElementById('ddlElection');
                        const options=Array.from(select.options).filter(o=>Number(o.value)>0);
                        const option=options.find(o=>o.text.includes('Test election')) || options[0];
                        if(!option) throw Error('Disposable election fixture is missing');
                        select.value=option.value; document.getElementById('btnViewResults').click();
                    })()`);
                    await waitFor(session, `document.readyState==='complete' && !!document.getElementById('pnlResults')`, 'populated results');
                    await layout(session, 'Populated results/summary ' + width);
                    await screenshot(session, 'results-populated', width);
                }
                if (name === 'ManageStudents') {
                    if (width === 375) {
                        await command('Emulation.setDeviceMetricsOverride', {
                            width, height: 420, deviceScaleFactor: 1, mobile: false
                        }, session);
                    }
                    for (const modal of ['register', 'import']) {
                        await evaluate(session, modal === 'register'
                            ? `openRegisterModal(true); document.getElementById('btnSaveStudent').click()`
                            : `openImportModal(true); document.getElementById('btnImport').click()`);
                        await layout(session, modal + ' modal client validation ' + width);
                        await longMessage(session, modal + ' modal ' + width);
                        const bounds = await evaluate(session, `(() => {
                            const m=document.querySelector('.student-modal-overlay.open .student-modal'),
                                b=m.querySelector('.student-modal-body'), r=m.getBoundingClientRect();
                            return r.top>=0 && r.bottom<=innerHeight+1 && b.clientHeight>0 && getComputedStyle(b).overflowY==='auto';
                        })()`);
                        check(bounds, modal + ' modal ' + width + ': header/footer fit, body can scroll');
                        await screenshot(session, modal + '-validation', width);
                        await evaluate(session, modal === 'register' ? 'closeRegisterModal()' : 'closeImportModal()');
                    }
                    if (width === 375) {
                        await command('Emulation.setDeviceMetricsOverride', {
                            width, height: 900, deviceScaleFactor: 1, mobile: false
                        }, session);
                    }
                }
            }

            await login(session, 'student');
            await layout(session, 'Student Information ' + width);
            await longMessage(session, 'Student Information ' + width);
            await screenshot(session, 'student-information', width);
            await evaluate(session, `document.getElementById('btnContinue').click()`);
            await waitFor(session, `document.readyState==='complete' && location.pathname.endsWith('/Student/Dashboard.aspx')`, 'student ballot');
            await evaluate(session, `document.getElementById('btnReview').click()`);
            await waitFor(session, `document.readyState==='complete' && !document.getElementById('ballotClientMessage').hidden`, 'empty ballot validation');
            await layout(session, 'Student Dashboard validation ' + width);
            await longMessage(session, 'Student Dashboard ' + width);
            await screenshot(session, 'student-dashboard-error', width);
            await evaluate(session, `(() => {
                const groups=new Set();
                for(const input of document.querySelectorAll('.candidate-option input')) {
                    if(!groups.has(input.name)) { input.checked=true; groups.add(input.name); }
                }
                document.getElementById('btnReview').click();
            })()`);
            await waitFor(session, `document.readyState==='complete' && location.pathname.endsWith('/Student/Review.aspx')`, 'review selected ballot');
            await layout(session, 'Student Review ' + width);
            await longMessage(session, 'Student Review ' + width);
            await screenshot(session, 'student-review', width);
            if (width === widths[widths.length - 1]) {
                await evaluate(session, `document.getElementById('btnConfirmVote').click()`);
                await waitFor(session, `document.readyState==='complete' && location.pathname.endsWith('/Student/Success.aspx')`, 'vote confirmation');
                await layout(session, 'Student Success ' + width);
            }
        } catch (error) {
            const image = await command('Page.captureScreenshot', { format: 'png' }, session);
            fs.writeFileSync(path.join(artifacts, 'ui-failure-' + width + '.png'), Buffer.from(image.data, 'base64'));
            throw error;
        } finally {
            await command('Target.disposeBrowserContext', { browserContextId: context });
        }
    }
    console.log('PASS: Project-wide UI geometry checks completed in ' + Math.round((Date.now() - start) / 1000) + 's.');
};
