"""Conservative, source-preserving draft catalog; no execution claims from text matching."""
from pathlib import Path
import json
import re
from collections import Counter

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT/'reports/spec-audit'
blocks = [b for b in json.loads((OUT/'source/blocks.json').read_text(encoding='utf-8')) if b['chapter'] <= 8]
catalog, ledger, counts = [], [], Counter()
categories = ['Happy Path','Negative Path','Boundary','Validation','Authorization','State Transition','Database','Exception','Cross-module','Concurrency']

def context(b):
    ch = b['chapter']
    return {0:'System',1:'System',2:'System',3:'Authorization',4:'CrossModule',5:'Authentication',6:'Member',7:'Employee',8:'Membership'}[ch]

def add(b, requirement, actor='Theo actor và phạm vi ở mục nguồn', extra=''):
    counts[b['chapter']] += 1
    rid = f'SPEC-{b["chapter"]:02}-{counts[b["chapter"]]:04}'
    state = any(w in requirement.lower() for w in ['trạng thái','active','locked','expired','hủy','kích hoạt','suspended'])
    numeric = b['kind']=='table_row' or any(w in requirement.lower() for w in ['giá','thời','số','ngày','lớn','nhỏ','capacity','token'])
    assessment = {}
    for cat in categories:
        applies = not ((cat=='State Transition' and not state) or (cat=='Boundary' and not numeric))
        reason = (f'Cần xác minh {cat} cho yêu cầu {rid}; chưa có bằng chứng thực thi riêng.' if applies else
                  'Yêu cầu không tự định nghĩa chuyển trạng thái.' if cat=='State Transition' else 'Không có miền số/thời gian/độ dài riêng trong phát biểu này.')
        assessment[cat] = dict(applicable=applies, reason=reason)
    applicable = [c for c in categories if assessment[c]['applicable']]
    scenarios = [dict(id=f'{rid}-TC-{i:02}',category=cat,given=f'Tài nguyên/danh tính phù hợp mục §{b["section"]}, dữ liệu giả riêng cho test.',
                     when=f'Kiểm chứng {cat}: {requirement}',expected=requirement,
                     oracle=f'Đối chiếu kết quả API và dữ liệu lưu với phát biểu nguồn {b["id"]}: {requirement}; trường hợp từ chối không tạo side effect.',
                     executionStatus='NOT TESTED', evidence=[]) for i,cat in enumerate(applicable,1)]
    catalog.append(dict(id=rid,sourceIds=[b['id']],section=b['section'],requirement=requirement,actor=actor,
                        preconditions=f'Áp dụng các điều kiện được nêu tại §{b["section"]}; cần fixture cụ thể trước khi thực thi.',
                        input='Dữ liệu theo dòng nguồn; phân biệt giá trị mẫu/đề xuất với ràng buộc bắt buộc.',expected=requirement,
                        businessRules=[b['id']],modules=[context(b)],impact=5 if b['chapter'] in [3,5,8] else 4,probability=3,
                        implementationStatus='NOT VERIFIED',codeEvidence=[],scenarios=scenarios,categoryAssessment=assessment,
                        extractionReviewStatus='DRAFT - atomicity not independently verified',
                        testDesignStatus='DRAFT - fixture/data/oracle refinement required',
                        notes='Catalog bảo toàn phát biểu nguồn; scenario là thiết kế sơ bộ, chưa phải bằng chứng thực thi. '+extra))
    return rid

skip_ranges = [(1,27),(30,54)]
headers = {'Thông tin','Thành phần','Nhóm','Nội dung','Mã','Trường','Chức năng','Trạng thái'}
for b in blocks:
    t=b['text']; n=int(b['id'][1:]); ids=[]
    if b['kind']=='heading':
        kind, reason = 'heading','Tiêu đề/cấu trúc, nội dung được kiểm tra tại các block con.'
    elif any(a<=n<=z for a,z in skip_ranges):
        kind,reason='supporting','Metadata/mục lục/câu hỏi mục đích; không phát sinh yêu cầu triển khai độc lập.'
    elif n in range(526,547) or n in range(682,690):
        kind,reason='example','Request/response mẫu; giữ tham chiếu, không ép giá trị minh họa thành ràng buộc nghiệp vụ.'
    elif b['images']:
        kind,reason='supporting','Đã xem hình kiến trúc/luồng; các bước và trách nhiệm được yêu cầu độc lập trong phần chữ.'
        image_rules = (['React gọi API qua HTTPS/JSON; API phối hợp Authentication/Authorization và Application Services.',
                        'Application Services kết nối Domain, Infrastructure/SQL Server, Notification, Payment và Reporting qua dịch vụ.'] if b['chapter']==1 else
                       ['Hồ sơ hợp lệ mới được tạo; sai hoặc trùng phải trả lỗi.',
                        'Thanh toán chưa thành công không tạo quyền lợi sử dụng; thanh toán thành công tạo Membership.',
                        'Membership cho phép đăng ký lớp/PT; buổi tập dẫn tới Attendance/Workout Result và lịch sử/báo cáo.'])
        ids=[add(b,x,extra='Trích từ hình đã quan sát trực tiếp.') for x in image_rules]
        kind='requirement'
    elif b['kind']=='table_row' and ('cells' in b and (not t.replace('|','').strip() or b['cells'][0] in headers)):
        kind,reason='supporting','Header hoặc hàng trống của bảng, không phải quy tắc.'
    elif t.endswith(':') or t in ['Điều kiện:','Luồng:','Xử lý:','Ví dụ:','Quy ước:'] or n in [245,246,247,248,376,377,378,379,380,381,497,655]:
        kind,reason='supporting','Nhãn/điều kiện ngữ cảnh hoặc định nghĩa actor; liên hệ các phát biểu kế tiếp.'
    else:
        kind,reason='requirement','Phát biểu chức năng, điều kiện, ngoại lệ, dữ liệu hoặc quyền được giữ để đối chiếu; chưa kết luận đạt.'
        if b['section']=='3.6' and b['kind']=='table_row':
            for actor,val in zip(['Manager','Coach','Member','Receptionist'],b['cells'][1:]):
                if val=='—':
                    ids.append(add(b,f'{actor} không có quyền mặc định đối với {b["cells"][0]}.',actor))
                else:
                    for action in re.split('/',val.split(' ')[0]):
                        ids.append(add(b,f'{actor}: quyền {action} đối với {b["cells"][0]}; phạm vi: {val}.',actor))
        elif b['section']=='6.5' and b['kind']=='table_row':
            for actor,val in zip(['Member','Receptionist','Manager'],b['cells'][1:]):
                ids.append(add(b,f'{actor} cập nhật trường {b["cells"][0]}: {val}.',actor))
        else:
            parts=re.split(r'(?<=[.!?])\s+(?=[A-ZĐ])|;\s*',t)
            ids=[add(b,p) for p in parts if p.strip()]
    ledger.append(dict(sourceId=b['id'],classification=kind,requirementIds=ids,reason=reason,
                       review='Read in full with chapter context; draft extraction requires atomicity/oracle review before 100% claim.'))

# Concrete audit evidence only: absence of iat, and missing account-link guard before the fix.
def annotate(source_id,path,line,symbol,note,status):
    for req in catalog:
        if source_id in req['sourceIds']:
            req['implementationStatus']=status
            req['codeEvidence']=[dict(path=path,line=line,symbol=symbol,note=note)]

annotate('S00614','src/SportsCenterManagement.Infrastructure/Identity/JwtTokenIssuer.cs',23,'Create',
         'Audit initial claims list has sub, unique_name, jti; no explicit iat. Regression PeopleSpecificationTests.LoginTokenContainsRequiredIssuedAtClaim checks actual JWT.', 'PARTIALLY IMPLEMENTED')
annotate('S00678','src/SportsCenterManagement.Infrastructure/Members/MemberService.cs',719,'ProvisionAccountAsync',
         'CreateAsync checks linked UserId; ProvisionAccountAsync originally omitted guard before member.UserId assignment. Regression required for this second linking path.','PARTIALLY IMPLEMENTED')
for sid in ['S00703','S00704']:
    annotate(sid,'src/SportsCenterManagement.Application/Contracts/Members/MemberQuery.cs',7,'MemberQuery',
             'DTO exposes Search, Status, SortBy, SortDirection, Page/PageSize only; no created-date or current-membership filter. SearchAsync only applies textual/status filters.','NOT IMPLEMENTED')
annotate('S00997','src/SportsCenterManagement.Infrastructure/Memberships/MembershipService.cs',663,'PauseAsync',
         'Checks Active and pause window <=30 days; no pause count/maximum-times check. Need official configured maximum to implement policy.','PARTIALLY IMPLEMENTED')

# Explicit source/test audit pairs. These are candidate evidence; execution stays NOT TESTED.
pairs = [
    ('S00514','src/SportsCenterManagement.Infrastructure/Identity/RefreshTokenService.cs',127,'ToRow','tests/SportsCenterManagement.Tests/IdentityAuthServiceTests.cs','LoginStoresOnlyAHashedRefreshToken','Persisted token Name stores prefix plus SHA256; raw token must not appear in DB.'),
    ('S00562','src/SportsCenterManagement.Infrastructure/Identity/RefreshTokenService.cs',35,'RotateAsync','tests/SportsCenterManagement.Tests/IdentityAuthServiceTests.cs','RefreshRotatesAndRejectsThePreviousToken','Old refresh rejected; new token differs from old token.'),
    ('S00552','src/SportsCenterManagement.Infrastructure/Identity/RefreshTokenService.cs',68,'RevokeAsync','tests/SportsCenterManagement.Tests/IdentityAuthServiceTests.cs','LogoutRevokesTheCallersRefreshToken','Revoked token no longer refreshes caller session.'),
    ('S00711','src/SportsCenterManagement.Infrastructure/Members/MemberService.cs',71,'GetAsync','tests/SportsCenterManagement.Tests/MemberServiceTests.cs','MemberOnlyReadsOwnProfile','Owner succeeds; stranger receives AUTH_FORBIDDEN.'),
    ('S00731','src/SportsCenterManagement.Infrastructure/Members/MemberService.cs',445,'UpdateAsync','tests/SportsCenterManagement.Tests/MemberServiceTests.cs','OwnerCanOnlyUpdateAddress','Owner updates address; identity fields remain protected.'),
    ('S00838','src/SportsCenterManagement.Infrastructure/Employees/EmployeeService.cs',494,'TerminateAsync','tests/SportsCenterManagement.Tests/EmployeeServiceTests.cs','TerminateReportsFutureAssignmentsAndKeepsHistory','Employee terminated; future class/PT returned; existing ClassSessions/PTSessions counts preserved.'),
    ('S00901','src/SportsCenterManagement.Infrastructure/Memberships/MembershipService.cs',118,'PurchaseAsync','tests/SportsCenterManagement.Tests/MembershipServiceTests.cs','PlanPriceChangeKeepsPurchasedSnapshot','After Plan price changes 100000 to 250000, membership PriceAtPurchase remains 100000.'),
]
for sid,path,line,symbol,testpath,method,oracle in pairs:
    for req in catalog:
        if sid in req['sourceIds']:
            req['codeEvidence']=[dict(path=path,line=line,symbol=symbol,note=oracle+' Source reviewed; runtime result pending.')]
            req['notes']+=' Exact existing assertion reviewed, but source evidence alone cannot establish PASS.'
            req['scenarios'][0].update(testMethod=f'SportsCenterManagement.Tests.{Path(testpath).stem}.{method}',oracle=oracle)
            req['scenarios'][0]['evidence']=[f'{testpath}: {method} (source assertions reviewed; not execution evidence)']
for req in catalog:
    if 'S01036' in req['sourceIds']:
        req['notes']+=' AMB-PEOPLE-01: No_Refund filename contradicts conditional refund language; policy not resolved.'
        for s in req['scenarios']:
            s['executionStatus']='BLOCKED';s['evidence']=['§8.11 conditional refund versus No_Refund name; no confirmed policy.']
(OUT/'people-catalog.json').write_text(json.dumps(catalog,ensure_ascii=False,indent=2),encoding='utf-8')
(OUT/'people-source-review.json').write_text(json.dumps(ledger,ensure_ascii=False,indent=2),encoding='utf-8')
print(f'{len(blocks)} blocks read; {len(catalog)} draft requirements; no PASS inferred from extraction.')
