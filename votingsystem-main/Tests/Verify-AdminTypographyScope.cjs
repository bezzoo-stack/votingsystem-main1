/* Static preservation guard; no web requests or database access. Node 22+. */
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const root = path.resolve(__dirname, '..');
const baseline = path.resolve(root, process.argv[2] || 'Backups/AdminTypography-20261126-134816');
const styles = ['Content/AdminTheme.css', 'Content/ManagePositions.css', 'Content/ManageElections.css', 'Content/ElectionArchives.css'];
const pages = ['Dashboard', 'ManageElections', 'ManagePositions', 'ManageCandidates', 'ManageStudents', 'Results', 'ElectionArchives'].map(p => 'Admin/' + p + '.aspx');
const allowed = new Set([...styles, ...pages]);
function check(value, label) { if (!value) throw Error('FAIL: ' + label); console.log('PASS: ' + label); }
function nonTypography(css) {
    css = css.replace(/\/\*[\s\S]*?\*\//g, '');
    return [...css.matchAll(/([^{}]+)\{([^{}]*)\}/g)].flatMap(match => {
        const declarations = match[2].split(';').map(s => s.trim()).filter(Boolean).filter(s => {
            const property = s.split(':')[0].trim();
            return !/^(font(?:-.+)?|line-height|letter-spacing|color|text-transform|text-align|text-decoration(?:-.+)?|--admin-type-.+)$/.test(property);
        });
        return declarations.length ? [[match[1].trim().replace(/\s+/g, ' '), declarations.map(s => s.replace(/\s+/g, ' '))]] : [];
    });
}
for (const file of styles) {
    const before = nonTypography(fs.readFileSync(path.join(baseline, file), 'utf8'));
    const after = nonTypography(fs.readFileSync(path.join(root, file), 'utf8'));
    check(JSON.stringify(before) === JSON.stringify(after), file + ': all non-typographic CSS declarations/rule ordering preserved');
}
for (const file of pages) {
    const stripVersion = text => text.replace(/\?v=[^"\s]+/g, '');
    check(stripVersion(fs.readFileSync(path.join(baseline, file), 'utf8')) === stripVersion(fs.readFileSync(path.join(root, file), 'utf8')),
        file + ': original markup, IDs, scripts, handlers and navigation preserved (only stylesheet versions updated)');
}
function hash(file) { return crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex'); }
function protectedFiles(directory) {
    for (const entry of fs.readdirSync(path.join(baseline, directory), { withFileTypes: true })) {
        const relative = directory + '/' + entry.name;
        if (entry.isDirectory()) protectedFiles(relative);
        else if (!allowed.has(relative)) check(hash(path.join(baseline, relative)) === hash(path.join(root, relative)), relative + ': byte-for-byte unchanged');
    }
}
for (const directory of ['Admin', 'Student', 'Content', 'Controls']) protectedFiles(directory);
for (const file of ['Web.config', 'STIVotingSystem.csproj']) check(hash(path.join(baseline, file)) === hash(path.join(root, file)), file + ': unchanged');
