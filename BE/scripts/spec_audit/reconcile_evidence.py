"""Merge reviewed catalogs and exact test executions without inventing requirement PASS."""
from pathlib import Path
import json,csv,xml.etree.ElementTree as E
from collections import Counter
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'reports/spec-audit'
rows=[]
for name in ['people','scheduling','finance','governance']:
    rows+=json.loads((OUT/f'{name}-catalog.json').read_text(encoding='utf-8-sig'))
assert len(rows)==len({r['id'] for r in rows})
ns={'t':'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'};observations={}
for path in sorted((OUT/'executions').rglob('*.trx'),key=lambda p:p.stat().st_mtime):
    if 'mutation' in path.parts:continue
    try:tree=E.parse(path)
    except E.ParseError:continue
    for test in tree.findall('.//t:UnitTestResult',ns):
        observations[test.get('testName')]=(path,test.attrib)
for req in rows:
    for case in req.get('scenarios',[]):
        method=case.get('testMethod'); matches=[]
        if method:matches=[v for k,v in observations.items() if k==method or k.startswith(method+'(')]
        if matches:
            status='PASS' if all(v[1].get('outcome')=='Passed' for v in matches) else 'FAIL'
            case['executionStatus']=status
            case['evidence']=list(dict.fromkeys([str(v) for v in case.get('evidence',[])]+[f'{p.relative_to(ROOT).as_posix()} executionId={a["executionId"]}' for p,a in matches]))
            case['actualResult']=f'{len(matches)} exact method/theory executions: {status}; only this scenario, not entire requirement.'
    req['finalExecutionStatus']='PASS' if req.get('scenarios') and all(s.get('executionStatus')=='PASS' for s in req['scenarios']) else 'FAIL' if any(s.get('executionStatus')=='FAIL' for s in req.get('scenarios',[])) else 'NOT TESTED'
(OUT/'requirement-catalog.json').write_text(json.dumps(rows,ensure_ascii=False,indent=2),encoding='utf-8')
with (OUT/'traceability.csv').open('w',encoding='utf-8-sig',newline='') as file:
    writer=csv.writer(file);writer.writerow(['RequirementID','DOCXSection','SourceBlocks','Requirement','ImplementationStatus','CodeEvidence','TestCaseID','Expected','Actual','ExecutionStatus','Evidence','DefectID','DesignStatus'])
    for r in rows:
        for s in r.get('scenarios') or [{}]:
            writer.writerow([r['id'],r['section'],','.join(r['sourceIds']),r['requirement'],r['implementationStatus'],json.dumps(r.get('codeEvidence',[]),ensure_ascii=False),s.get('id','NO-CASE'),s.get('expected',r.get('expected','')),s.get('actualResult','Not executed for this atomic oracle'),s.get('executionStatus','NOT TESTED'),json.dumps(s.get('evidence',[]),ensure_ascii=False),s.get('defectId',''),r.get('testDesignStatus','DRAFT')])
statuses=Counter(r['finalExecutionStatus'] for r in rows);scenarios=Counter(s.get('executionStatus','NOT TESTED') for r in rows for s in r.get('scenarios',[]))
summary={'readiness':'NOT READY / INCOMPLETE REQUIREMENT VERIFICATION','gate':'INCOMPLETE','reviewedInventoryRows':len(rows),'requirementExecutionStatuses':dict(statuses),'scenarioExecutionStatuses':dict(scenarios),'missingCases':sum(not r.get('scenarios') for r in rows),'codeTraceabilityRows':sum(bool(r.get('codeEvidence')) for r in rows),'extractionCoverage':None,'testDesignCoverage':None,'testExecutionCoverage':None,'passedRequirementCoverage':None,'reason':'Source accounting complete is not semantic extraction certification; unreviewed/partially designed obligations remain in denominator. Never infer global readiness from tests.'}
(OUT/'coverage-gate.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(summary))
