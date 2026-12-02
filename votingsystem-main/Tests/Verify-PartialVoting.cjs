/* Real Chrome, disposable test voter only. Run through -BrowserTests. */
const fs = require('fs');
const path = require('path');

module.exports = async function verifyPartialVoting(api) {
    const { base, password, page, navigate, evaluate, waitFor, command, check, artifacts } = api;
    for (const width of [1280, 375, 320]) {
        const { session, context } = await page(width);
        const label = 'Partial voting ' + width + ': ';
        try {
            await navigate(session, base + '/Student/Login.aspx');
            await evaluate(session, `(() => {
                document.getElementById('txtStudentID').value='partial-browser';
                document.getElementById('txtPassword').value=${JSON.stringify(password)};
                document.getElementById('btnLogin').click();
            })()`);
            await waitFor(session, `document.readyState==='complete' && location.pathname.endsWith('/Student/Information.aspx')`, 'partial voter login');
            await evaluate(session, `document.getElementById('btnContinue').click()`);
            await waitFor(session, `document.readyState==='complete' && !!document.getElementById('btnReview')`, 'partial dashboard');
            check(await evaluate(session, `getComputedStyle(document.getElementById('ballotClientMessage')).display==='none'`), label + 'empty client message is actually hidden');
            await evaluate(session, `document.getElementById('btnReview').click()`);
            check(await evaluate(session, `location.pathname.endsWith('/Student/Dashboard.aspx') && !document.getElementById('ballotClientMessage').hidden && document.getElementById('ballotClientMessage').textContent.includes('Select at least one')`), label + 'client blocks empty ballot');
            await evaluate(session, `(() => {
                const radio=document.querySelector('input[type="radio"][name^="sel_"]');
                radio.click(); radio.closest('[data-ballot-position]').querySelector('[data-clear-position]').click();
            })()`);
            check(await evaluate(session, `!document.querySelector('input[name^="sel_"]:checked') && document.getElementById('ballotClientMessage').hidden`), label + 'Skip/Clear can deselect a radio');
            await evaluate(session, `(() => {
                const group=Array.from(document.querySelectorAll('[data-ballot-position]')).find(p=>Number(p.dataset.maxVotes)>1);
                group.querySelectorAll('input[name^="sel_"]').forEach(i=>i.checked=true);
                document.getElementById('btnReview').click();
            })()`);
            check(await evaluate(session, `location.pathname.endsWith('/Student/Dashboard.aspx') && document.getElementById('ballotClientMessage').textContent.includes('Max allowed: 2')`), label + 'client blocks multi-seat overvote');
            await evaluate(session, `(() => {
                document.querySelectorAll('[data-clear-position]').forEach(b=>b.click());
                document.querySelector('input[type="radio"][name^="sel_"]').click();
                document.getElementById('btnReview').click();
            })()`);
            await waitFor(session, `document.readyState==='complete' && location.pathname.endsWith('/Student/Review.aspx')`, 'partial review');
            check(await evaluate(session, `document.querySelector('.card-title').textContent==='Review your selected candidates' && !document.getElementById('pnlSkippedPositions') && !document.body.textContent.includes('Skipped Positions') && !document.body.textContent.includes('Representative') && document.querySelectorAll('.grid tr').length===2 && Array.from(document.querySelectorAll('.grid th')).map(th=>th.textContent).join('|')==='Position|Selected Candidate|Party'`), label + 'only selected candidate shown; skipped section absent');
            await evaluate(session, `document.getElementById('btnConfirmVote').click()`);
            await waitFor(session, `document.readyState==='complete' && !!document.getElementById('btnConfirmPartialVote')`, 'partial question');
            check(await evaluate(session, `document.getElementById('pnlPartialConfirmation').textContent.includes('You have skipped some positions. Your selected votes will still be counted. Do you want to continue?')`), label + 'exact warning before submission');
            check(await evaluate(session, `document.documentElement.scrollWidth<=innerWidth+1 && Array.from(document.querySelectorAll('.form-actions input')).every(b=>b.getBoundingClientRect().right<=innerWidth+1)`), label + 'review and confirmation fit viewport');
            const screenshot = await command('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true }, session);
            fs.writeFileSync(path.join(artifacts, 'partial-confirmation-' + width + '.png'), Buffer.from(screenshot.data, 'base64'));
            await evaluate(session, `document.getElementById('btnCancelPartialVote').click()`);
            await waitFor(session, `document.readyState==='complete' && !!document.getElementById('btnConfirmVote')`, 'cancel partial submission');
            check(await evaluate(session, `!document.getElementById('btnConfirmPartialVote') && location.pathname.endsWith('/Student/Review.aspx')`), label + 'No returns to review without voting');
        } finally {
            await command('Target.disposeBrowserContext', { browserContextId: context });
        }
    }
};
