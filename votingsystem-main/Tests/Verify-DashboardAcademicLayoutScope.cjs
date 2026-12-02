/* Narrow scope regression for the placement/course-label change only. */
const fs=require('fs'),path=require('path'),assert=require('assert');
const root=path.resolve(__dirname,'..'),backup=path.join(root,process.argv[2]||'Backups/DashboardAcademicLayout-20261126-222855');
const read=file=>fs.readFileSync(file,'utf8').replace(/\r/g,'');
const before=read(path.join(backup,'Admin/Dashboard.aspx')),after=read(path.join(root,'Admin/Dashboard.aspx'));
const section=/                <section class="meta-box admin-surface dashboard-academic-turnout"[\s\S]*?                <\/section>/g;
assert.equal((after.match(section)||[]).length,1,'Only one academic section');
assert.equal(before.match(section)[0],after.match(section)[0],'Academic section markup is moved verbatim');
assert.equal(before.replace(section,'').replace(/\s+/g,' ').trim(),after.replace(section,'').replace(/\s+/g,' ').trim(),'All markup outside the moved section is unchanged');
const originalService=read(path.join(backup,'Classes/AcademicUnitTurnoutService.cs')),service=read(path.join(root,'Classes/AcademicUnitTurnoutService.cs'));
assert.equal(originalService.split('    public sealed class AcademicUnitParticipation')[0],service.split('    public sealed class AcademicUnitParticipation')[0],'All service SQL, grouping, availability and reconciliation code is unchanged');
for(const name of ['Eligible','Voted','Percentage','PercentText','VotedText','EligibleText','IndicatorClass']){
    const line=source=>source.split('\n').find(text=>new RegExp('public (?:int|double|string) '+name+' \\{').test(text));
    assert.equal(line(originalService),line(service),name+' count/calculation/color unchanged');
}
const allowed=new Set(['Admin/Dashboard.aspx','Classes/AcademicUnitTurnoutService.cs','Tests/AcademicUnitTurnoutReadOnlyTests.cs','Tests/Verify-AcademicUnitTurnoutReadOnly.cjs']);
function verify(directory){for(const item of fs.readdirSync(directory,{withFileTypes:true})){const file=path.join(directory,item.name),relative=path.relative(backup,file).replace(/\\/g,'/');if(relative==='bin')continue;if(item.isDirectory())verify(file);else if(!allowed.has(relative))assert(fs.readFileSync(file).equals(fs.readFileSync(path.join(root,relative))),'Protected file changed: '+relative);}}
verify(backup);
console.log('PASS: Exact section move; CSS, fonts, Dashboard code-behind, SQL, participation calculations, other pages, logo/sidebar/header and configuration unchanged.');
