"""Source-preserving catalog curation; execution links require reviewed assertion mappings.
Run from repository root. Does not execute tests or modify product source.
"""
import json, re, copy, xml.etree.ElementTree as ET
from pathlib import Path
P=Path('reports/spec-audit')
blocks=json.loads((P/'source/blocks.json').read_text(encoding='utf-8-sig'))
by={b['id']:b for b in blocks}
old={}
for part in ['scheduling','finance']:
    for r in json.loads((P/f'{part}-catalog.json').read_text(encoding='utf-8-sig')):
        for s in r['sourceIds']: old[s]=r

# Equivalent requirements explicitly reviewed together; preserve every locator.
groups=[
 [1082], [1086,1134,1141], [1103], [1104], [1124,1797,1969],
 [1127,1803,1811], [1176,1187,1801,1961], [1178,1800], [1181,1193,1798],
 [1180], [1188,1802], [1217,1246,1809], [1219,1250] if False else [1219,1307,1812],
 [1218,1224], [1221,1249], [1223,1253], [1225,1306], [1309,1848],
 [1295,1311,1813], [1350,1356,1361,1391], [1392,1820], [1393,1821],
 [1397,1823], [1444,1484], [1512,1539], [1540,1609,1827,1967],
 [1542], [1576,1611,1830,1849], [1580,1613], [1607,1616,1645,1646,1695,1833],
 [1614,1831,1894], [1734], [1774,1885], [1781,1886], [1782,1890],
 [1859,1875], [1873,1874], [1799,1671],
]
# Remove a mistaken contextual merge: cancelled/waitlisted occupancy is the full §15.6 rule.
groups=[g for g in groups if g != [1799,1671]]
root_for={f'S{n:05}':f'S{g[0]:05}' for g in groups for n in g}
custom={
 'S02051':'Response thành công có success=true, message, data, meta và errors=null; response danh sách có data là mảng và meta phân trang.',
 'S02236':'Frontend không được quyết định price, status hoặc endDate của Membership qua payload mua gói.',
 'S01854':'Membership khởi tạo Pending; thanh toán thành công chuyển Active; quá hạn thanh toán chuyển Expired; hủy hợp lệ chuyển Cancelled.',
 'S01861':'Booking Confirmed chuyển Cancelled khi hủy hợp lệ; kết quả Attended/NoShow được lưu độc lập trong Attendance.',
 'S01868':'Payment Pending chỉ chuyển Succeeded, Failed, Expired hoặc Cancelled theo sự kiện tương ứng; bốn trạng thái này là kết thúc.',
 'S01871':'ClassSession Scheduled công bố thành Open; Open/Full chuyển qua lại theo sức chứa, bắt đầu chuyển InProgress rồi Completed; hủy trước buổi chuyển Cancelled.',
 'S01934':'Quan hệ entity trong ERD phải giữ ownership, assignment, snapshot, attendance và lịch sử giao dịch; cardinality chi tiết tại §19.4.',
}
bundles={ 'S02051':range(2051,2074), 'S02236':range(2236,2243) }
bundle_root={f'S{n:05}':s for s,ns in bundles.items() for n in ns}
intro={1064,1065,1066,1067,1068,1138,1150,1157,1165,1166,1170,1173,1196,1228,1229,1230,1232,1242,1255,1256,1258,1285,1297,1317,1318,1319,1320,1345,1348,1349,1354,1363,1368,1377,1383,1400,1445,1446,1447,1448,1449,1466,1467,1468,1476,1493,1495,1496,1497,1498,1499,1529,1537,1548,1550,1562,1566,1586,1587,1588,1592,1601,1622,1649,1659,1676,1703,1740,1771,1855,1862,1884,1987,1992,2017,2020,2021,2076,2213,2245,2248,2253,2261}
examples=set(range(1144,1148))|set(range(2077,2086))|set(range(2204,2212))|set(range(2214,2226))|set(range(2227,2235))|{2246}|set(range(2011,2016))
headings={1870,1933}
results={}
ns={'t':'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'}
for path in (P/'executions').rglob('*.trx'):
    if 'mutation' in path.parts: continue
    tree=ET.parse(path); times=tree.find('t:Times',ns)
    finish=times.attrib.get('finish','') if times is not None else ''
    for e in tree.findall('.//t:UnitTestResult',ns):
        name=e.attrib['testName']; results.setdefault(name,[]).append((finish,str(path).replace('\\','/'),e.attrib))

# Mapping is deliberately narrow: each tuple states assertions read from the test body.
maps=[]
def m(ids,cls,name,given,when,oracle,code): maps.append((ids,cls,name,given,when,oracle,code))
m([1309,1848],'SqlServerSpecificationTests','TwoMembersCannotBookTheSameCoachSlotConcurrentlyOnSql','Hai Member hợp lệ cùng Coach và slot SQL.','Gửi hai CreateAsync đồng thời qua gate.','Chính xác một kết quả thành công và một PT Confirmed tại slot.','PT/PtSessionService.cs')
m([1127,1803,1811],'SqlServerSpecificationTests','CoachClassAssignmentAndPtBookingShareOneSqlCalendar','Một Coach; ClassSession và PT cùng khung giờ SQL.','Race AssignCoachAsync với PT CreateAsync.','Đúng một thao tác thành công; tổng assignment active và PT Confirmed bằng 1.','Scheduling/SchedulingMutationLock.cs')
m([1219,1307,1812],'SqlServerSpecificationTests','ClassBookingRejectsAnExistingOverlappingPtSessionOnSql','Member đã có PT Confirmed trùng giờ ClassSession.','Create Booking trên SQL.','TIME_CONFLICT; không có Booking của Member được lưu.','Bookings/BookingService.cs')
m([1392,1820],'SqlServerSpecificationTests','InvalidAttendanceBatchRollsBackAndConcurrentRetryWritesOneMarkOnSql','Booking Confirmed, Session đã kết thúc; batch gồm một Booking giả.','Gửi batch lỗi rồi race hai lần ghi cùng mark.','Batch lỗi không lưu mark; race đúng một thành công và đúng một Attendance.','Attendances/AttendanceService.cs')
m([1221,1249],'SqlServerSpecificationTests','ConcurrentPtBookingsCannotSpendTheSameLastCreditOnSql','Membership còn một PT credit; hai Coach/slot không trùng.','Gửi hai PT CreateAsync đồng thời SQL.','Đúng một kết quả thành công và một PT Confirmed cho Membership.','PT/PtSessionService.cs')
m([1444,1484],'SchedulingSpecificationTests','CoachCannotCreatePlanForUnassignedMember','Coach không có assignment với Member.','Tạo WorkoutPlan với Exercise hợp lệ.','Forbidden; không lưu WorkoutPlan hoặc ChangeHistory.','Workout/WorkoutPlanService.cs')
m([1452,1453],'SchedulingSpecificationTests','PlanRejectsInvalidExerciseItemsWithoutPersistence','Coach được giao Member; Exercise thiếu/inactive hoặc items scalar/sets âm.','Tạo kế hoạch với từng dữ liệu xấu.','ValidationError; WorkoutPlans vẫn rỗng trong cả bốn case.','Workout/WorkoutPlanService.cs')
m([1469,1482],'SchedulingSpecificationTests','ResultCannotReferenceAnotherCoachsPtSession','PTSession của Coach khác với Coach của WorkoutPlan.','Ghi WorkoutResult tham chiếu PT đó.','Forbidden; WorkoutResults rỗng. Chỉ chứng minh scope PT, không chứng minh mọi quy tắc y tế.','Workout/WorkoutResultService.cs')
m([1512,1539,1554,1557,1558,1615,1641,1694],'FinanceSpecificationTests','CashPurchaseEnforcesServerPriceOwnershipAndSingleRevenueRecognition','Plan 250000; Member, outsider và Manager; Order/Payment chưa có.','Mua với amount=1/status giả; cash sai quyền/sai tiền; confirm hai lần.','Backend giữ giá250000/Pending; outsider403; sai tiền409; một Membership Active/một Payment Succeeded/Order Paid; receipt liên kết Order và report250000, count1.','Payments/PaymentService.cs')
m([1540,1609,1827,1967],'FinanceReadinessTests','FreePlanRequiresStaffConfirmationActivatesOnceAndCollectsZero','Plan giá0; cashier và Member.','Tạo Order/Payment; Member confirm rồi cashier confirm hai lần.','Zero hợp lệ/Pending; Member Forbidden; đúng một Membership Active, một Payment, receipt0 và revenue0/count1. Oracle chỉ kiểm tra biên0, chưa chứng minh từ chối số âm.','Payments/PaymentService.cs')
m([1769],'FinanceSpecificationTests','PaymentSupportRejectsMissingOrWrongBusinessLink','Member gửi support Category Payment với relatedId null, relatedType null/Order/Payment.','POST support-requests.','400 RELATED_RESOURCE_INVALID; không lưu support và NOTI-012.','Support/SupportRequestService.cs')
m([1766],'FinanceSpecificationTests','UnassignedReceptionistCannotReadRequestByRepeatingItsCurrentStatus','Support InProgress giao người khác.','Receptionist gửi cùng trạng thái InProgress.','403; response không chứa private details.','Support/SupportRequestService.cs')
m([1734],'FinanceSqlSpecificationTests','ConcurrentNotificationProducersPersistOneEventAndDoNotHideForeignKeyErrors','Hai producer đồng thời cùng recipient/type/entity trên SQL.','Cho hai reads vượt barrier rồi cùng publish; publish event mới và recipient giả.','Một true/một false, một row; context thua còn dùng được; FK547 không bị nuốt.','Notifications/NotificationPublisher.cs')
m([2247,2249,2251],'FinanceSpecificationTests','IdempotencyReplayIsScopedToActorEndpointAndPayload','Cùng key đã Complete201 với body lưu; actor/path/hash kiểm soát.','Replay cùng payload; đổi payload, actor, endpoint.','Replay201/body cũ; hash khác Conflict; actor/path khác New; đúng3 row.','Payments/IdempotencyStore.cs')
m([2250],'FinanceReadinessTests','ExpiredProcessingKeyDoesNotAuthorizeASecondFinancialOperation','Key Processing đã quá ExpiresAt.','Claim lại cùng actor/path/hash.','InProgress; đúng một RequestKey, không cấp quyền thực hiện lần hai.','Payments/IdempotencyStore.cs')
m([2051],'ApiContractReadinessTests','CanonicalSuccessEnvelopeContainsDataAndPaginationMetadata','LegacyResponses=false, Manager và danh sách Member rỗng.','Login rồi GET members?pageSize=2.','success=true/errors=null, token trong data; data danh sách là array; meta.pageSize2/totalCount0. Chưa assert toàn bộ message/meta/error schema.','../SportsCenterManagement.Api/Filters/SuccessEnvelopeFilter.cs')

for part,chapters in [('scheduling',range(9,14)),('finance',range(14,21))]:
    selected=[b for b in blocks if b['chapter'] in chapters]
    rows={}; ledger=[]; context={}; subsection=''
    for b in selected:
        sid=b['id']; n=int(sid[1:]); t=b['text'].replace('\uec03','').replace('\uec02','').strip(); sec=b['section']
        if b['kind']=='heading' or n in headings:
            if re.match(r'^\d+\.',t): context[sec]=t
            subsection=t
            ledger.append(dict(sourceId=sid,classification='heading',requirementIds=[],reason='Tiêu đề xác định ngữ cảnh; không phải một assertion độc lập.'));continue
        classification='requirement'; reason='Quy tắc/trường/hợp đồng có thể đối chiếu độc lập; giữ nguyên locator nguồn.'
        if n in examples: classification='example';reason='Ví dụ minh họa, không biến giá trị mẫu thành ràng buộc bắt buộc.'
        elif n in intro or t.endswith(':') or not t: classification='supporting';reason='Mô tả/nhãn mở đầu; các ràng buộc được giữ ở dòng nghiệp vụ con.'
        elif b['kind']=='table_row' and re.match(r'^(Trường|Mã \||Method \||Status \| Ý nghĩa|Nhóm \||Quan hệ \||Loại dữ liệu \||Nội dung \||Trạng thái \| Ý nghĩa)',t): classification='heading';reason='Header bảng; các dòng dữ liệu bên dưới giữ yêu cầu.'
        if n==1143: classification='supporting';reason='Nguồn bị cắt: Capacity B.Start không đủ điều kiện/biểu thức để khẳng định requirement. Source gap được giữ trong notes, dùng17/20/23 theo quyết định người dùng.'
        if sid in custom or sid in bundle_root: classification='requirement'
        if classification!='requirement':
            ledger.append(dict(sourceId=sid,classification=classification,requirementIds=[],reason=reason));continue
        root=bundle_root.get(sid,root_for.get(sid,sid)); base=by[root]
        if root not in rows:
            existing=old.get(root) or old.get(sid)
            r=copy.deepcopy(existing) if existing else dict(id=f'SPEC-{base["chapter"]:02}-SRC-{root}',modules=['State machine' if b['images'] else 'Contract'])
            r.update(sourceIds=[],section=base['section'],requirement=custom.get(root,base['text'].replace('\uec03','').replace('\uec02','').strip()),implementationStatus='NOT VERIFIED',codeEvidence=[],scenarios=[],designStatus='DRAFT',obligation='conditional' if ('Nếu ' in t or 'nếu ' in t or 'có thể' in t) else 'recommendation' if ('nên ' in t or base['section']=='19.6') else 'explicit')
            title=context.get(sec,f'§{sec}')
            if b['kind']=='table_row':
                cells=[x.strip() for x in t.split('|')]
                if cells[0] in ('GET','POST','PUT','PATCH','DELETE'):
                    r['requirement']=f'{cells[0]} {cells[1]}: {"; ".join(cells[2:])}.'
                    r['actor']=cells[3] if len(cells)>3 else 'Theo role/ownership trong phân hệ tương ứng; không suy quyền từ bảng thiếu cột quyền.'
                else: r['requirement']=f'{title}: {t}'
            elif len(t)<95 and root not in custom: r['requirement']=f'{title} — {subsection}: {t}'
            r['input']=r['requirement'];r['expected']=r['requirement']
            r['actor']=r.get('actor','Service/Database hoặc actor đã xác thực theo hợp đồng phân hệ')
            r['preconditions']=f'Đối tượng thuộc {title}; áp dụng đúng điều kiện nguồn, bao gồm nhánh tùy chọn nếu được bật.'
            r['businessRules']=[f'§{base["section"]}']
            r['categoryAssessment']={}
            r['notes']='Đã đọc nguồn để phân loại; chưa có oracle thực thi chính xác cho yêu cầu này. NOT VERIFIED không đồng nghĩa thiếu implementation. Không dùng tên test để suy PASS.'
            rows[root]=r
        rows[root]['sourceIds'].append(sid)
        ledger.append(dict(sourceId=sid,classification='requirement',requirementIds=[rows[root]['id']],reason='Yêu cầu được chuẩn hóa; gộp các locator chỉ khi cùng một invariant.' if root!=sid else reason))
    for ids,cls,name,given,when,oracle,code in maps:
        for n in ids:
            sid=f'S{n:05}';root=bundle_root.get(sid,root_for.get(sid,sid))
            if root not in rows:continue
            r=rows[root]; hits=[(k,v) for k,v in results.items() if k.startswith(f'SportsCenterManagement.Tests.{cls}.{name}')]
            evidence=[];statuses=[]
            for key,versions in hits:
                latest=max(versions,key=lambda v:v[0]); _,path,attrs=latest
                evidence.append({'path':path,'executionId':attrs['executionId'],'testName':key,'outcome':attrs['outcome']})
                statuses.append(attrs['outcome'])
            status='PASS' if statuses and all(s=='Passed' for s in statuses) else 'FAIL' if 'Failed' in statuses else 'NOT TESTED'
            r['scenarios'].append(dict(id=f'{r["id"]}-TC{len(r["scenarios"])+1:02}',category='Concurrency' if cls.startswith('Sql') or cls=='FinanceSqlSpecificationTests' else 'Cross-module',given=given,when=when,expected=oracle,oracle=f'tests/SportsCenterManagement.Tests/{"SqlSchedulingSpecificationTests" if cls=="SqlServerSpecificationTests" else cls}.cs::{name}: {oracle}',executionStatus=status,evidence=evidence))
            # A passing narrow case never proves the entire requirement/schema.
            r['implementationStatus']='PARTIAL';r['designStatus']='REVIEWED'
            c='src/SportsCenterManagement.Infrastructure/'+code
            if Path(c).exists() and c not in r['codeEvidence']:r['codeEvidence'].append(c)
            r['notes']='Đã đọc assertion cụ thể; PASS áp dụng cho scenario này. Implementation PARTIAL vì chưa chứng minh đầy đủ mọi nhánh/biên của requirement. Latest TRX theo finish; red lịch sử vẫn giữ trong executions.'
    for r in rows.values():
        for category in ['Happy Path','Negative Path','Boundary','Validation','Authorization','State Transition','Database','Exception','Cross-module','Concurrency']:
            applicable=any(s['category']==category for s in r['scenarios'])
            r['categoryAssessment'][category]={'applicable':True if applicable else None,'reason':'Có oracle cụ thể bên dưới.' if applicable else 'Chưa thiết kế/đối chiếu category này; không được hiểu là không áp dụng.','assessmentStatus':'REVIEWED' if applicable else 'NOT ASSESSED'}
    (P/f'{part}-catalog.json').write_text(json.dumps(list(rows.values()),ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    (P/f'{part}-source-review.json').write_text(json.dumps(ledger,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    print(part,len(selected),'blocks',len(rows),'requirements',sum(len(r['scenarios']) for r in rows.values()),'reviewed scenarios')

# Cross-chapter duplicates have one canonical requirement, even across catalog files.
combined={}
for part in ['scheduling','finance']:
    for row in json.loads((P/f'{part}-catalog.json').read_text(encoding='utf-8')):
        rid=row['id']
        if rid not in combined: combined[rid]=row; continue
        target=combined[rid]
        target['sourceIds']=sorted(set(target['sourceIds']+row['sourceIds']))
        for scenario in row['scenarios']:
            if not any(s['oracle']==scenario['oracle'] for s in target['scenarios']): target['scenarios'].append(scenario)
        target['codeEvidence']=sorted(set(target['codeEvidence']+row['codeEvidence']))
        if row['scenarios']: target.update(designStatus='REVIEWED',implementationStatus='PARTIAL',notes=row['notes'])
for part in ['scheduling','finance']:
    rows=[r for r in combined.values() if (int(r['section'].split('.')[0])<14)==(part=='scheduling')]
    for r in rows:
        seen=set();unique=[]
        for s in r['scenarios']:
            if s['oracle'] not in seen: seen.add(s['oracle']);unique.append(s)
        for i,s in enumerate(unique,1):s['id']=f'{r["id"]}-TC{i:02}'
        r['scenarios']=unique
    (P/f'{part}-catalog.json').write_text(json.dumps(rows,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
