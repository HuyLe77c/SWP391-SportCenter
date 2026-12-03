"""Bounded mutation experiments on an isolated copy; never edits working source."""
from pathlib import Path
import json,shutil,subprocess,tempfile,xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'reports/spec-audit/executions/mutation'
OUT.mkdir(parents=True,exist_ok=True)
scratch=Path(tempfile.mkdtemp(prefix='sports-mutation-'))
for name in ['src','tests','database']:
    shutil.copytree(ROOT/name,scratch/name,ignore=shutil.ignore_patterns('bin','obj'))
for p in ROOT.iterdir():
    if p.is_file() and (p.suffix in {'.sln','.props','.targets'} or p.name in {'global.json','NuGet.Config','.editorconfig'}):shutil.copy2(p,scratch/p.name)

def run(name,args):
    with (OUT/f'{name}.log').open('w',encoding='utf-8') as f:
        return subprocess.run(args,cwd=scratch,stdout=f,stderr=subprocess.STDOUT,timeout=180,check=False).returncode

filter='FullyQualifiedName~PeopleSpecificationTests|FullyQualifiedName~FinanceReadinessTests|FullyQualifiedName~FinanceSpecificationTests|FullyQualifiedName~SchedulingSpecificationTests'
base=['dotnet','test','SportsCenterManagement.sln','--filter',filter,'--logger','trx;LogFileName=result.trx']
baseline=run('baseline',base+['--results-directory',str(OUT/'baseline')])
if baseline!=0:raise SystemExit('Mutation baseline must pass; inspect baseline.log')
mutants=[
 ('JWT-issued-at','Identity/JwtTokenIssuer.cs','new(JwtRegisteredClaimNames.Iat,','new("mutation_iat",','FullyQualifiedName~LoginTokenContainsRequiredIssuedAtClaim'),
 ('Free-plan-boundary','Payments/OrderService.cs','if (plan.Price < 0)','if (plan.Price <= 0)','FullyQualifiedName~FreePlanRequiresStaffConfirmation'),
 ('Coach-assignment','Workout/WorkoutPlanService.cs','if (!await HasMemberAssignmentAsync(coachId, request.MemberId, cancellationToken))','if (request.MemberId == Guid.Empty && !await HasMemberAssignmentAsync(coachId, request.MemberId, cancellationToken))','FullyQualifiedName~CoachCannotCreatePlanForUnassignedMember'),
 ('Idempotency-payload','Payments/IdempotencyStore.cs','if (!string.Equals(record.RequestHash, requestHash, StringComparison.OrdinalIgnoreCase))','if (record.RequestId == Guid.Empty && !string.Equals(record.RequestHash, requestHash, StringComparison.OrdinalIgnoreCase))','FullyQualifiedName~FinanceSpecificationTests'),
]
results=[]
ns={'t':'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'}
for name,rel,old,new,target in mutants:
    p=scratch/'src/SportsCenterManagement.Infrastructure'/rel;original=p.read_bytes();text=original.decode('utf-8-sig')
    assert text.count(old)==1,(name,text.count(old))
    try:
        p.write_text(text.replace(old,new),encoding='utf-8')
        code=run(name,['dotnet','test','SportsCenterManagement.sln','--no-restore','--filter',target,'--logger','trx;LogFileName=result.trx','--results-directory',str(OUT/name)])
        trx=OUT/name/'result.trx'
        failed=[] if not trx.exists() else [n.get('testName') for n in ET.parse(trx).findall('.//t:UnitTestResult',ns) if n.get('outcome')=='Failed']
        status='KILLED' if failed else 'SURVIVED' if code==0 else 'INVALID_OR_BLOCKED'
        results.append(dict(name=name,file=rel,status=status,exitCode=code,failedTests=failed))
    finally:p.write_bytes(original)
restored=run('restored',base+['--no-restore','--results-directory',str(OUT/'restored')])
(OUT/'summary.json').write_text(json.dumps(dict(scope='Four selected critical behavioral mutations; not exhaustive Stryker score',baselineExit=baseline,restoredExit=restored,mutants=results),indent=2),encoding='utf-8')
print(json.dumps(dict(restoredExit=restored,mutants=results)))
