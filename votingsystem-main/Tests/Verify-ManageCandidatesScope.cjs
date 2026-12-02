/* Static scope and business-handler preservation. No requests or DB access. */
const fs = require('fs'), path = require('path'), crypto = require('crypto');
const root = path.resolve(__dirname, '..');
const backup = path.resolve(root, process.argv[2] || 'Backups/ManageCandidates-20261126-141854');
let checks = 0;
function check(value, label) { if (!value) throw Error('FAIL: ' + label); checks++; console.log('PASS: ' + label); }
function text(file, base = root) { return fs.readFileSync(path.join(base, file), 'utf8'); }
function hash(file) { return crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex'); }
function protectedFiles(directory) {
    for (const entry of fs.readdirSync(path.join(backup, directory), { withFileTypes: true })) {
        const relative = directory + '/' + entry.name;
        if (entry.isDirectory()) protectedFiles(relative);
        else if (!['Admin/ManageCandidates.aspx', 'Admin/ManageCandidates.aspx.cs'].includes(relative)) {
            check(hash(path.join(backup, relative)) === hash(path.join(root, relative)), relative + ': unchanged');
        }
    }
}
for (const directory of ['Admin', 'Student', 'Classes', 'Content', 'Controls']) protectedFiles(directory);
for (const file of ['Web.config', 'Global.asax', 'Global.asax.cs']) check(hash(path.join(backup, file)) === hash(path.join(root, file)), file + ': unchanged');
function method(source, name) {
    const start = source.indexOf(' ' + name + '('); if (start < 0) throw Error('Missing method ' + name);
    const open = source.indexOf('{', start); let depth = 1, end = open + 1;
    for (; depth && end < source.length; end++) { if (source[end] === '{') depth++; else if (source[end] === '}') depth--; }
    return source.slice(open, end).replace(/^\s*IsCandidateModalOpen = (true|false);\s*$/gm, '').replace(/\s+/g, ' ').trim();
}
for (const name of ['Page_Load', 'btnSaveCandidate_Click', 'gvCandidates_RowCommand', 'btnCancelEdit_Click', 'LoadDropdowns', 'GetDropDownValue', 'SetDropDownSelection', 'GetSelectedStudentId', 'SavePhoto', 'ResetForm', 'ShowError', 'ShowSuccess']) {
    check(method(text('Admin/ManageCandidates.aspx.cs'), name) === method(text('Admin/ManageCandidates.aspx.cs', backup), name), name + ': original logic retained (only modal visibility flags allowed)');
}
const original = text('Admin/ManageCandidates.aspx', backup), current = text('Admin/ManageCandidates.aspx');
for (const id of [...original.matchAll(/\bID="([^"]+)"\s+runat="server"/g)].map(m => m[1])) {
    check(new RegExp('\\bID="' + id + '"\\s+runat="server"').test(current), id + ': original server control retained');
}
const css = text('Content/ManageCandidates.css').replace(/\/\*[\s\S]*?\*\//g, '');
check(!/(?:^|[;{])\s*(?:font(?:-[\w-]+)?|line-height|letter-spacing)\s*:/m.test(css), 'Page-specific CSS introduces no font/size/weight/line-height/tracking overrides');
check(!/positions-topbar|positions-year|position-search|admin-sidebar|pill-nav/.test(css), 'Page-specific CSS does not override shared header or sidebar');
check(current.includes('OnRowCommand="gvCandidates_RowCommand"') && current.includes('CommandName="EditRow"') && current.includes('CommandName="Toggle"'), 'Original GridView command routing preserved');
check(text('Classes/CandidateService.cs') === text('Classes/CandidateService.cs', backup), 'Candidate CRUD, archive guards, duplicate checks, queries and ordering are unchanged');
const project = text('STIVotingSystem.csproj').replace(/^\s*<Content Include="Content\\(?:ManageCandidates\.css|ManageCandidates\.js|CandidateIcons\.svg)" \/>\r?\n/gm, '').replace(/\r/g, '');
check(project === text('STIVotingSystem.csproj', backup).replace(/\r/g, ''), 'Project changes only register three candidate assets; framework/build/port settings unchanged');
console.log('PASS: ' + checks + ' candidate scope/preservation assertions.');
