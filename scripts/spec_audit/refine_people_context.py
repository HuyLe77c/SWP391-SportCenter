"""Refine source context without promoting unexecuted scenarios or removing requirements."""
import json
from pathlib import Path

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'reports/spec-audit'
blocks=json.loads((OUT/'source/blocks.json').read_text(encoding='utf-8'))
byid={b['id']:b for b in blocks}
bysection={}
for b in blocks: bysection.setdefault(b['section'],[]).append(b)
catalog=json.loads((OUT/'people-catalog.json').read_text(encoding='utf-8'))
actors={
    '5.3':'Member, Coach, Receptionist, CenterManager (public login)',
    '5.4':'Authenticated account owner', '5.5':'Refresh-token holder; backend checks linked active account',
    '5.6':'Authenticated account owner', '5.7':'Public requester and reset-token holder',
    '5.8':'Identity service; account administrator', '5.9':'Backend/operations',
    '6.3':'CenterManager, Receptionist; member registration workflow',
    '6.4':'CenterManager, Receptionist; owner Member; assigned Coach if permission granted',
    '6.5':'Owner Member; Receptionist permitted fields; CenterManager',
    '6.6':'CenterManager', '6.7':'Owner Member and authorized staff',
    '7.4':'CenterManager', '7.5':'CenterManager', '7.6':'CenterManager', '7.7':'CenterManager',
    '8.2':'CenterManager', '8.3':'CenterManager', '8.4':'Backend purchase/renewal service',
    '8.5':'Backend', '8.6':'Member or authorized staff; payment confirmation by authorized receiver',
    '8.7':'Trusted payment confirmation service', '8.8':'Member/authorized staff',
    '8.9':'Requester and authorized approver', '8.10':'Idempotent expiration background job',
    '8.11':'Member/authorized staff requester and authorized approver', '8.12':'Booking/PT entitlement service',
}
for r in catalog:
    sid=r['sourceIds'][0];b=byid[sid];sec=b['section']
    group=bysection.get(sec,[])
    if r['actor'].startswith('Theo actor'):r['actor']=actors.get(sec, f'Backend and actors defined in DOCX §{sec}')
    conditions=[];collect=False
    for x in group:
        if x['kind']=='heading':
            collect=any(w in x['text'] for w in ['Điều kiện trước','Điều kiện'])
        elif collect and x['text']:conditions.append(f'{x["id"]}: {x["text"]}')
    r['preconditions']='; '.join(conditions) if conditions else f'Áp dụng trong ngữ cảnh §{sec}: {group[0]["text"] if group else sec}; quyền actor và trạng thái quy định riêng trong catalog.'
    if b['kind']=='table_row':
        r['input']={'sourceCells':b.get('cells',[]),'scope':sec,'syntheticDataOnly':True}
    else:
        r['input']={'sourceStatement':b['text'],'contextSourceIds':[x['id'] for x in group if x['kind']=='table_row'], 'syntheticDataOnly':True}
    for s in r['scenarios']:
        if '-OBS-' not in s['id']:
            s['given']=f'Actor: {r["actor"]}. Preconditions: {r["preconditions"]}'
    if sid in ['S00727','S00728','S00729','S00730'] and r['actor']=='Member':
        r['implementationStatus']='PARTIALLY IMPLEMENTED'
        r['codeEvidence'].append(dict(path='src/SportsCenterManagement.Infrastructure/Members/MemberService.cs',line=445,symbol='UpdateAsync',
                                     note='Owner can only edit address; all FullName/DOB/Email/Phone modifications denied, no verification-change workflow in MemberController.'))
        r['notes']+=' Verified-change workflow missing; allowing direct changes would violate the spec requirement for verification.'
    if sec=='2.2' and sid not in ['S00180','S00190']:
        r['notes']+=' Explicitly excluded from mandatory core by §2.2; retained in denominator/source accounting.'
        for s in r['scenarios']:
            s['executionStatus']='NOT APPLICABLE'
            s['evidence']=['DOCX §2.2 explicitly excludes this feature from core MVP; no supplier/provider chosen.']
(OUT/'people-catalog.json').write_text(json.dumps(catalog,ensure_ascii=False,indent=2),encoding='utf-8')
print('Refined actor/precondition/input source context; recorded verified-change gap; out-of-core requirements retained with N/A evidence.')
