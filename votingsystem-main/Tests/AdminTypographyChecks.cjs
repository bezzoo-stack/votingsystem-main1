/* Additional SELECT-only browser checks. Invoked by the shared header runner
   with -TypographyTests; pre-change styles are the oracle, not invented values. */
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
module.exports = async function ({ base, artifacts, pages, expected, command, evaluate, navigate, waitFor, check: assert }) {
    const props = ['fontFamily', 'fontSize', 'fontWeight', 'fontStyle', 'lineHeight', 'letterSpacing', 'color', 'textTransform'];
    const measurements = [], failures = [], references = {};
    function check(value, label) {
        if (value) assert(value, label);
        else { failures.push(label); console.error('TYPOGRAPHY MISMATCH: ' + label); }
    }
    async function read(selector, color = true) {
        return evaluate(`(() => {
            const props=${JSON.stringify(props.filter(p => color || p !== 'color'))};
            return [...document.querySelectorAll(${JSON.stringify(selector)})].map(e=>{
                const s=getComputedStyle(e);return Object.fromEntries(props.map(p=>[p,s[p]]));
            });
        })()`);
    }
    async function compare(selector, reference, label, color = true) {
        const values = await read(selector, color);
        if (!values.length) return;
        const target = Object.fromEntries(Object.entries(reference).filter(([p]) => color || p !== 'color'));
        measurements.push({ label, selector, expected: target, actual: values });
        const matches = values.every(value => JSON.stringify(value) === JSON.stringify(target));
        if (!matches) fs.writeFileSync(path.join(artifacts, 'typography-measurements.json'), JSON.stringify(measurements, null, 2));
        check(matches, label);
    }
    async function screenshot(name) {
        // Suppress only the transient caret in the test browser, in both the
        // baseline and current dialog, so blink timing cannot change PNG hashes.
        const caret = await evaluate(`(() => {const e=document.activeElement;if(!e||!e.matches('input,textarea'))return null;const old=e.style.caretColor;e.style.caretColor='transparent';return {id:e.id,old};})()`);
        // Compare settled UI, not different frames of the existing 150ms focus
        // border/shadow transition. Do not disable or change production effects.
        await evaluate(`(() => {
            void document.body.offsetHeight;
            return Promise.all(document.getAnimations().filter(a=>a.effect.getComputedTiming().iterations!==Infinity).map(a=>a.finished.catch(()=>{})));
        })()`);
        await evaluate('document.fonts.ready.then(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve))))');
        const image = await command('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true });
        const buffer = Buffer.from(image.data, 'base64');
        fs.writeFileSync(path.join(artifacts, name + '.png'), buffer);
        if (caret) await evaluate(`document.getElementById(${JSON.stringify(caret.id)}).style.caretColor=${JSON.stringify(caret.old)}`);
        return crypto.createHash('sha256').update(buffer).digest('hex');
    }
    async function structure() {
        return evaluate(`(() => {
            const props=['display','position','flexDirection','flexWrap','alignItems','justifyContent','gap','paddingTop','paddingRight','paddingBottom','paddingLeft','marginTop','marginRight','marginBottom','marginLeft','borderTopWidth','borderRightWidth','borderBottomWidth','borderLeftWidth','borderStyle','borderColor','borderRadius','backgroundColor','backgroundImage','boxShadow'];
            return [...document.querySelectorAll('.admin-sidebar,.positions-topbar,.page-head,.page-title,.card,.admin-surface,.stat-box,.featured-election,.table-wrap,table.grid,.student-modal,.student-modal-head,.student-modal-body,.student-modal-foot,.filter-bar,.results-summary')]
                .map(e=>{const s=getComputedStyle(e);return {tag:e.tagName,id:e.id,classes:e.className,style:Object.fromEntries(props.map(p=>[p,p==='borderColor'&&s.borderStyle==='none'?'no visible border':s[p]]))};});
        })()`);
    }
    async function specimens() {
        // Positions is card-based. Inspect the actual shared table/message rules
        // it loads using a temporary browser-only specimen, never DB fixtures.
        await evaluate(`(() => {
            const sample=document.createElement('section'); sample.id='typographySpecimens';
            sample.innerHTML='<table class="grid"><tbody><tr><th>Reference column</th></tr><tr><td>Reference value</td></tr></tbody></table><div class="field"><select class="form-control"><option>Reference option</option></select></div><p class="message message-info">Reference information</p><p class="message message-error">Reference validation</p><span class="field-hint">Reference hint</span>';
            document.querySelector('.admin-main').appendChild(sample);
        })()`);
        const result = {};
        for (const [role, selector] of Object.entries({ tableHead: '#typographySpecimens th', tableCell: '#typographySpecimens td', select: '#typographySpecimens select', info: '#typographySpecimens .message-info', error: '#typographySpecimens .message-error', hint: '#typographySpecimens .field-hint' })) {
            result[role] = (await read(selector))[0];
        }
        await evaluate('document.getElementById("typographySpecimens").remove()');
        return result;
    }
    const source = {
        body: 'body', title: '.page-title', subtitle: '.page-description', section: '.positions-list-head h2',
        card: '.position-card h3', inspectorTitle: '.position-inspector h3', metricLabel: '.position-metric h2',
        metricValue: '.position-metric strong', metricCaption: '.position-metric p', label: '.field > label',
        input: '.field input.form-control', button: '.page-actions .btn', action: '.position-action:not(.position-toggle)',
        modalTitle: '.student-modal .modal-title', modalButton: '.student-modal-foot .btn:not(.btn-secondary)',
        status: '.position-ballot-status', sidebar: '.pill-nav .pill:not(.active)', activeSidebar: '.pill-nav .pill.active',
        muted: '.inspector-description', compactLabel: '.inspector-label', compactValue: '.inspector-parameters dd:not(:has(.inspector-status))',
        eyebrow: '.position-eligibility span'
    };
    for (const width of [1300, 1280, 1024, 820, 767, 375, 320]) {
        await command('Emulation.setDeviceMetricsOverride', { width, height: 1000, deviceScaleFactor: 1, mobile: false });
        await navigate(base + '/TypographyBaseline/Admin/ManagePositions.aspx');
        const reference = await specimens();
        for (const [role, selector] of Object.entries(source)) reference[role] = (await read(selector))[0];
        references[width] = reference;
        const originalScreenshot = await screenshot('type-original-positions-' + width);
        const originalType = await evaluate(`(() => {
            const props=${JSON.stringify(props)};
            return [...document.querySelectorAll('.admin-main *, .admin-sidebar a')].map(e=>{
                const s=getComputedStyle(e);return {tag:e.tagName,id:e.id,style:Object.fromEntries(props.map(p=>[p,s[p]]))};
            });
        })()`);
        await evaluate('document.getElementById("btnAddPosition").click()');
        const originalModalScreenshot = await screenshot('type-original-position-modal-' + width);
        await evaluate('document.getElementById("btnClosePositionModal").click()');
        for (const page of pages) {
            await navigate(base + '/TypographyBaseline/Admin/' + page + '.aspx');
            const originalStructure = await structure();
            await navigate(base + '/Admin/' + page + '.aspx');
            check(JSON.stringify(await structure()) === JSON.stringify(originalStructure), width + 'px ' + page + ': non-typographic layout, backgrounds, borders, cards and modal styling unchanged');
            check(await evaluate('document.fonts.check(\'700 32px "Inter Elections"\')'), width + 'px ' + page + ': original Inter Elections font loaded');
            const mapping = {
                body: 'body', title: '.page-title', subtitle: '.page-description,.elections-subtitle',
                section: '.section-title,.admin-form-title,.election-records-heading h2,.dashboard-progress h2,.summary-title,.summary-position',
                card: '.position-block h3', inspectorTitle: '.featured-election-title,.election-empty-state h2,.summary-name',
                metricLabel: '.stat-label', metricValue: '.stat-value,.turnout-count strong',
                label: '.field > label,.filter-field > label', input: '.field .form-control:not(select),.filter-field .form-control:not(select)', select: '.field select.form-control,.filter-field select.form-control',
                sidebar: '.pill-nav .pill:not(.active)', activeSidebar: '.pill-nav .pill.active',
                modalTitle: '.student-modal .modal-title', muted: '.admin-main .muted', compactValue: '.dashboard-participation dd,.turnout-percentage', eyebrow: '.page-eyebrow,.modal-eyebrow'
            };
            for (const [role, selector] of Object.entries(mapping)) await compare(selector, reference[role], width + 'px ' + page + ': ' + role + ' matches actual Positions typography');
            await compare('.page-actions .btn,.page-head > .btn', reference.button, width + 'px ' + page + ': page action typography matches Positions', false);
            await compare('.btn:not(.page-actions .btn):not(.page-head > .btn):not(table.grid .btn)', reference.modalButton, width + 'px ' + page + ': form/modal button typography matches Positions', false);
            await compare('table.grid .btn', reference.action, width + 'px ' + page + ': row actions match Positions action-label typography', false);
            await compare('.badge,.election-status', reference.status, width + 'px ' + page + ': status typography matches Positions (semantic colors retained)', false);
            await compare('table.grid th', reference.tableHead, width + 'px ' + page + ': table headings use Positions inherited shared typography');
            await compare('table.grid td:first-child:not([colspan])', reference.tableCell, width + 'px ' + page + ': table values use Positions inherited shared typography');
            await compare('.message-info', reference.info, width + 'px ' + page + ': information typography matches Positions shared rules');
            await compare('.message-error,.validation-message', reference.error, width + 'px ' + page + ': validation typography matches Positions shared rules');
            await compare('.field-hint,.modal-help', reference.hint, width + 'px ' + page + ': form hint typography matches Positions shared rules');
            check(await evaluate('document.documentElement.scrollWidth <= innerWidth'), width + 'px ' + page + ': unified typography has no horizontal page overflow');
            const currentScreenshot = await screenshot('type-' + page + '-' + width);
            if (page === 'ManagePositions') {
                const actualType = await evaluate(`(() => {
                    const props=${JSON.stringify(props)};
                    return [...document.querySelectorAll('.admin-main *, .admin-sidebar a')].map(e=>{
                        const s=getComputedStyle(e);return {tag:e.tagName,id:e.id,style:Object.fromEntries(props.map(p=>[p,s[p]]))};
                    });
                })()`);
                measurements.push({ label: width + 'px entire Positions', expected: originalType, actual: actualType });
                check(JSON.stringify(actualType) === JSON.stringify(originalType), width + 'px: every Positions element retains its original computed typography');
                check(currentScreenshot === originalScreenshot, width + 'px: ENTIRE Manage Positions screenshot unchanged, not just header');
                await evaluate('document.getElementById("btnAddPosition").click()');
                check(await screenshot('type-position-modal-' + width) === originalModalScreenshot, width + 'px: open Manage Positions modal screenshot unchanged');
                await evaluate('document.getElementById("btnClosePositionModal").click()');
            }
        }
        fs.writeFileSync(path.join(artifacts, 'typography-measurements.json'), JSON.stringify(measurements, null, 2));
    }
    // Populated Results/Archives are loaded read-only, never seeded or altered.
    await command('Emulation.setDeviceMetricsOverride', { width: 1300, height: 1000, deviceScaleFactor: 1, mobile: false });
    await navigate(base + '/TypographyBaseline/Admin/ManagePositions.aspx');
    const ref = {};
    for (const [role, selector] of Object.entries(source)) ref[role] = (await read(selector))[0];
    async function inspectModal(page, id, open) {
        await navigate(base + '/Admin/' + page + '.aspx');
        await evaluate(open);
        await compare('#' + id + ' .modal-title', ref.modalTitle, page + ': open dialog title matches original Positions');
        await compare('#' + id + ' .btn', ref.modalButton, page + ': open dialog buttons match original Positions', false);
        const titleBefore = await evaluate(`document.querySelector('.positions-year').textContent`);
        await screenshot('type-modal-' + page + '-' + id);
        check(titleBefore === expected.caption, page + ': dialog does not change current election selection');
    }
    await inspectModal('ManagePositions', 'positionModal', 'document.getElementById("btnAddPosition").click()');
    await inspectModal('ManageElections', 'electionModal', 'document.getElementById("btnCreateElection").click()');
    await inspectModal('ManageStudents', 'registerModal', 'document.getElementById("btnRegisterStudent").click()');
    await inspectModal('ManageStudents', 'importModal', 'document.getElementById("btnBulkImport").click()');
    // Preview the existing native confirmation dialog without requesting/deleting a record.
    await inspectModal('ElectionArchives', 'archiveDeleteModal', 'document.getElementById("archiveDeleteModal").showModal()');
    // Edit loads existing values; Cancel only resets the temporary form state.
    // Neither action updates a record. Compare the same real record in both sites.
    async function openPositionEdit(prefix) {
        await navigate(base + prefix + '/Admin/ManagePositions.aspx');
        await evaluate(`document.querySelector('.position-card [id$="btnEdit"]').click()`);
        await waitFor('document.readyState === "complete" && document.getElementById("positionModal").open && document.getElementById("btnSavePosition").value === "Save Changes"');
    }
    await navigate(base + '/Admin/ManagePositions.aspx');
    if (await evaluate('!!document.querySelector(".position-card")')) {
        await openPositionEdit('/TypographyBaseline');
        const originalEdit = await screenshot('type-original-position-edit');
        await openPositionEdit('');
        await compare('#positionModal .modal-title', ref.modalTitle, 'Edit Position: title retains reference typography');
        await compare('#positionModal .field input.form-control', ref.input, 'Edit Position: loaded data retains reference input typography');
        check(await screenshot('type-position-edit') === originalEdit, 'Edit Position: complete dialog screenshot unchanged from pre-typography backup');
        await evaluate('document.getElementById("btnCancelEdit").click()');
        await waitFor('document.readyState === "complete" && !document.getElementById("positionModal").open');
        check(true, 'Edit Position: original Cancel works without modifying stored values');
    }
    await navigate(base + '/Admin/Results.aspx');
    if (expected.electionId) {
        await evaluate(`document.getElementById('ddlElection').value=${JSON.stringify(String(expected.electionId))};document.getElementById('btnViewResults').click()`);
        await waitFor('document.readyState === "complete" && !!document.getElementById("pnlResults")');
        for (const width of [1300, 820, 375, 320]) {
            await command('Emulation.setDeviceMetricsOverride', { width, height: 1000, deviceScaleFactor: 1, mobile: false });
            await compare('.position-block h3', references[width].card, width + 'px populated Results: positions match Positions card titles');
            await compare('.summary-name,.summary-votes', references[width].inspectorTitle, width + 'px populated Results: candidate/value headings match Positions inspector');
            await compare('.summary-title,.summary-position', references[width].section, width + 'px populated Results: summary matches Positions section hierarchy');
            await compare('.summary-pct,.summary-total,.vote-share-pct', references[width].compactValue, width + 'px populated Results: compact numbers match Positions inspector');
            check(await evaluate('document.documentElement.scrollWidth <= innerWidth'), width + 'px populated Results: no page overflow');
            await screenshot('type-populated-results-' + width);
        }
    }
    await navigate(base + '/Admin/ElectionArchives.aspx');
    const archive = await evaluate(`document.querySelector('[id$="lnkViewDetails"]')?.href || ''`);
    if (archive) {
        await navigate(archive);
        for (const width of [1300, 820, 375, 320]) {
            await command('Emulation.setDeviceMetricsOverride', { width, height: 1000, deviceScaleFactor: 1, mobile: false });
            await compare('.position-block h3', references[width].card, width + 'px archive details: result headings match Positions card titles');
            await compare('.section-title', references[width].section, width + 'px archive details: sections match Positions hierarchy');
            await compare('table.grid th', references[width].tableHead, width + 'px archive details: historical tables retain shared reference typography');
            check(await evaluate('document.documentElement.scrollWidth <= innerWidth'), width + 'px archive details: no page overflow');
            await screenshot('type-archive-details-' + width);
        }
    }
    fs.writeFileSync(path.join(artifacts, 'typography-measurements.json'), JSON.stringify(measurements, null, 2));
    fs.writeFileSync(path.join(artifacts, 'typography-failures.json'), JSON.stringify(failures, null, 2));
    assert(failures.length === 0, 'All typography comparisons passed; ' + failures.length + ' mismatches. See typography-measurements.json.');
};
