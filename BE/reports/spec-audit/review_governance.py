"""Reproducible transcription of the manual chapter 21–25 source review.
No application execution; TRX evidence is read, never synthesized.
"""
import json, re, pathlib, xml.etree.ElementTree as ET
from collections import Counter
ROOT=pathlib.Path(__file__).resolve().parents[2]
OUT=ROOT/'reports/spec-audit'
blocks=[b for b in json.loads((OUT/'source/blocks.json').read_text(encoding='utf-8-sig')) if 21<=b['chapter']<=25]
excluded={}
def exclude(a,b,kind,reason):
    for n in range(a,b+1): excluded[n]=(kind,reason)
for a,b in [(2296,2339),(2378,2412),(2448,2456),(2574,2575),(2906,2916)]:
    exclude(a,b,'example','Cây thư mục/mã/tên minh họa; nghĩa vụ kiến trúc và hành vi được giữ ở phát biểu quy tắc, không đếm mỗi dòng mã thành yêu cầu.')
exclude(2985,3008,'glossary','Định nghĩa thuật ngữ; không tự bổ sung oracle chấp nhận sản phẩm.')
exclude(3079,3088,'explanatory-summary','Tóm tắt quan hệ module đã quy định ở chương nghiệp vụ; không có điều kiện mới.')
exclude(3089,3099,'implementation-sequence','Thứ tự lộ trình thực hiện; không phải chức năng có thể nghiệm thu độc lập. Nghĩa vụ thay đổi/review/build vẫn được giữ riêng.')
intro=[2378,2413,2422,2439,2444,2447,2459,2460,2467,2482,2530,2579,2597,2605,2613,2752,2760,2769,2796,2809,2816,2828,2834,2845,2852,2862,2867,2877,2927,3049,3065]
for n in intro: excluded[n]=('list-introduction','Dẫn nhập/danh mục; nghĩa vụ và từng kết quả con được giữ ở block nội dung tiếp theo.')
headers=[2278,2483,2540,2616,2626,2640,2652,2662,2679,2691,2707,2719,2733,2894,2941,3066]
for n in headers: excluded[n]=('table-header','Tên cột bảng, không phải yêu cầu.')
for a,b in [(2797,2807),(2817,2827),(2835,2844),(2853,2861),(2868,2876)]:
    exclude(a,b,'roadmap-work-item','Danh mục công việc giai đoạn, không bổ sung oracle ngoài quy tắc ch21–23; đầu ra nghiệm thu và bàn giao vẫn giữ riêng, không coi danh mục đã hoàn thành.')
# Optional patterns are guidance, not a mandate to introduce a redundant abstraction.
for n in [2437,2438,2440,2441,2442,2443]: excluded[n]=('optional-design-guidance','Repository/Query Service là lựa chọn thiết kế được cho phép, không bắt buộc một lớp hay một implementation riêng.')
# Explicit independent obligations within one source statement.
split={
2294:['Pin phiên bản SDK trong solution.','Pin phiên bản package trong solution.','Công bố môi trường triển khai thống nhất.'],
2349:['Cấu hình Swagger tại Api.','Cấu hình CORS tại Api.'],
2435:['Service không gom tất cả nghiệp vụ vào một lớp khổng lồ.'],
2472:['Structural validation dùng cơ chế thống nhất (Data Annotations hoặc FluentValidation).','Business validation đặt trong Application/Domain Service.'],
2492:['Background job chạy lặp không tạo tác động trùng.','Background job có log.','Nhiều instance job đồng thời không cập nhật trùng.'],
2509:['Login có Rate Limiting.','Forgot Password có Rate Limiting.'],
2564:['Audit không ghi password.','Audit không ghi Access Token.','Audit không ghi Refresh Token.','Audit không ghi dữ liệu nhạy cảm không cần thiết.'],
2571:['Callback thanh toán lặp không tạo tác động trùng.','Xác nhận thanh toán đồng thời không ghi nhận trùng.'],
2614:['Booking có test thất bại.','Booking có test request lặp.','Booking có test đồng thời.','Membership có test thất bại.','Membership có test request lặp.','Membership có test đồng thời.','Payment có test thất bại.','Payment có test request lặp.','Payment có test đồng thời.'],
2771:['Luồng User/Membership hoạt động xuyên suốt.','Luồng Class Booking/Schedule hoạt động xuyên suốt.','Luồng Payment/Report hoạt động xuyên suốt.'],
2777:['Attendance không ghi nhận lặp.','Credit không bị trừ lặp.'],
2781:['Có Unit Test cho nghiệp vụ quan trọng.','Có Integration Test cho nghiệp vụ quan trọng.'],
2782:['Có log vận hành.','Có Audit Log.'],
2903:['Không bỏ trách nhiệm kiểm thử khi gộp vai trò.','Không bỏ trách nhiệm review khi gộp vai trò.','Không bỏ trách nhiệm quản lý thay đổi khi gộp vai trò.'],
2929:['Chức năng có DTO.','Chức năng có validation.'],
3068:['Bàn giao SQL Server schema.','Bàn giao EF migrations.'],
3073:['Bàn giao Unit Test.','Bàn giao Integration Test.'],
3076:['Bàn giao API contract cho FE.','Bàn giao mã lỗi cho FE.','Bàn giao request mẫu cho FE.','Bàn giao response mẫu cho FE.'],
3100:['Không bỏ transaction để làm giao diện nhanh.','Không bỏ concurrency để làm giao diện nhanh.','Không bỏ idempotency để làm giao diện nhanh.','Không bỏ authorization để làm giao diện nhanh.']}

def anchor(path,needle):
    p=ROOT/path
    lines=p.read_text(encoding='utf-8-sig').splitlines()
    for i,line in enumerate(lines,1):
        if needle in line:return {'path':path,'line':i,'symbol':needle,'scope':'Bằng chứng cục bộ; không tự chứng minh đầy đủ yêu cầu.'}
    raise ValueError((path,needle))
testfiles=list((ROOT/'tests/SportsCenterManagement.Tests').glob('*.cs'))
def testanchor(method):
    for p in testfiles:
        if re.search(r'\b'+re.escape(method)+r'\s*\(',p.read_text(encoding='utf-8-sig')):
            return anchor(p.relative_to(ROOT).as_posix(),method)
    raise ValueError(method)
def results(method):
    matches=[]
    for p in [OUT/'executions/full/readiness-complete-regression.trx',*sorted((OUT/'executions').glob('*.trx'))]:
        tree=ET.parse(p)
        hits=[r for r in tree.iter() if r.tag.endswith('UnitTestResult') and method in r.attrib.get('testName','')]
        if hits: matches.append({'path':p.relative_to(ROOT).as_posix(),'outcomes':dict(Counter(r.attrib['outcome'] for r in hits))})
    return matches
# These exact oracles were read, including persisted SQL assertions. Other tests
# may exist; absence of an audited mapping is never reported as absence of code.
verified={
2497:('EfMigrationsCreateRollbackAndReapplyWithoutLosingExistingBusinessRows','DB SQL dùng một lần; migrate mới, down một bước, reapply; Member MIGRATE-KEEP vẫn tồn tại; về0 chỉ DB dùng một lần.'),
2498:('EfMigrationsCreateRollbackAndReapplyWithoutLosingExistingBusinessRows','Rollback migration index rồi reapply, giữ Member; không chứng minh rollback mọi deployment production.'),
2591:('SqlBackupCanRestoreIntoAnotherIsolatedDatabase','BACKUP CHECKSUM, VERIFYONLY, RESTORE MOVE vào DB riêng; Member RESTORE-KEEP còn đúng1 dòng.'),
2778:('EfMigrationsCreateRollbackAndReapplyWithoutLosingExistingBusinessRows','Database trống tạo được bằng EF migrations, không pending model changes.'),
3028:('EfMigrationsCreateRollbackAndReapplyWithoutLosingExistingBusinessRows','Forward/down/reapply EF migration trên SQL Server riêng thành công.'),
2526:('CorsAllowsConfiguredOriginsOnly','Preflight localhost:5173 có Allow-Origin đúng origin; origin untrusted.example.test không có header.'),
2511:('EveryProtectedApiActionRejectsAnonymousRequests','Duyệt ApiExplorer >60 action không AllowAnonymous; request thiếu token đều401.'),
2567:('ConcurrentLastSeatNeverCreatesTwoConfirmedBookings','Hai Member đủ quyền gửi đồng thời tới lớp capacity1; đúng1 Created,1 Conflict, DB có1 Confirmed.'),
2703:('ConcurrentLastSeatNeverCreatesTwoConfirmedBookings','Hai Member đủ quyền gửi đồng thời tới lớp capacity1; đúng1 Created,1 Conflict, DB có1 Confirmed.'),
2775:('ConcurrentLastSeatNeverCreatesTwoConfirmedBookings','Hai Member đủ quyền gửi đồng thời tới lớp capacity1; đúng1 Created,1 Conflict, DB có1 Confirmed.'),
2569:('TwoMembersCannotBookTheSameCoachSlotConcurrentlyOnSql','Hai Member đồng thời đặt cùng Coach/StartAt/60 phút trên SQL; đúng1 thành công, DB có1 Confirmed.'),
2573:('RowVersionRejectsLostMemberUpdate','Hai DbContext đọc cùng Member; writer2 dùng RowVersion cũ bị DbUpdateConcurrencyException, DB giữ First writer.'),
2650:('RowVersionRejectsLostMemberUpdate','Hai DbContext đọc cùng Member; writer2 dùng RowVersion cũ bị DbUpdateConcurrencyException, DB giữ First writer.')}
partial={2779:('SwaggerSnapshotIsExportedFromRunningApi','Chỉ kiểm tra HTTP200 và >50 paths; chưa so sánh toàn bộ schema/route với DOCX.'),
3036:('CanonicalSuccessEnvelopeContainsDataAndPaginationMetadata','Kiểm tra envelope không kiểm tra Audit; không được suy từ test này thành PASS.'),
3076:('CanonicalSuccessEnvelopeContainsDataAndPaginationMetadata','Login và member pagination canonical có data/meta; TestApiFactory mặc định legacy=true, test này override=false; chưa xác minh mọi route/schema.')}
partial.pop(3036)
verified.update({
2505:('LogoutRevokesTheRefreshToken','Đăng nhập rồi logout với refresh token,204; refresh lại bằng token đó trả401.'),
2531:('LoginIsRateLimited','PermitLimit2 trong test; hai login đúng trả200, lần3 trả429.'),
2532:('ForgotPasswordIsRateLimited','RecoveryPermitLimit2; hai email giả trả202, lần3 trả429.'),
2631:('LoginWithDisabledAccountReturnsSafeFailure','Identity service nhận account Disabled: Succeeded=false, Response=null, code AUTH_ACCOUNT_DISABLED.'),
2630:('LoginWithLockedAccountReturnsAccountLocked','Identity service nhận account Locked: Succeeded=false, Response=null, code AUTH_ACCOUNT_LOCKED.'),
2629:('LoginWithUnknownCredentialsReturnsSafeUnauthorizedProblem','Email không tồn tại trả401 application/problem+json và không phản hồi tên đăng nhập.'),
2632:('ProtectedEndpointRejectsExpiredOrWrongIssuerToken','JWT hết hạn và sai issuer gọi protected endpoint: cả hai trả401.'),
2633:('RefreshRotatesTheRefreshToken','Refresh token hợp lệ trả200, accessToken không rỗng, refreshToken mới khác token cũ; replay token cũ trả401.'),
2634:('LogoutRevokesTheRefreshToken','Logout204 rồi refresh bằng token bị thu hồi trả401.'),
2946:('RefreshWithUnknownTokenReturnsStableCode','POST refresh unknown-token:401 và chứa AUTH_REFRESH_INVALID.')})
verified.update({
2641:('CreateGeneratesNumberAndWritesAudit','Manager tạo Member phone0901234567; Succeeded, MemberNumberMB-, StatusActive, CreatedAt hợp lệ và ChangeHistory đúng actor/record.'),
2653:('CreateWithNewAccountAssignsRoleWritesAuditAndQueuesEmail','Tạo Coach synthetic: EmployeeNumberEMP-, CoachProfile đúng specialization, Identity roleCoach và audit CreateEmployee đúng record.'),
2654:('CreateRejectsEmailOwnedByAnotherAccount','Tạo account taken@example.test rồi Employee dùng email này: Succeeded=false, EMPLOYEE_ALREADY_EXISTS.'),
2655:('CreateWithNewAccountAssignsRoleWritesAuditAndQueuesEmail','Tạo Employee Coach: IsCoach true, CoachProfile specialization Powerlifting, Identity user gắn roleCoach.'),
2734:('OrderAndCashPaymentActivateTheMembership','Order800000 được tạo PendingPayment; Payment tạo Pending, Amount800000, chưaReceiptCode.'),
2736:('OrderAndCashPaymentActivateTheMembership','Staff confirm cash800000: PaymentSucceeded, PaidAt/receipt/receiver có giá trị, OrderPaid, đúng1MembershipActive và AuditConfirmCashPayment.'),
2745:('RevenueUsesTheLocalDayAndCountsOnlySucceededPayments','Succeeded500000 lúc17:30UTC ngày30-11 thuộc01-12local; Succeeded100000 lúc16:30 bị loại; Pending300000 không cộngCollected; tổngCollected500000/count1.'),
2746:('MembershipSalesUseThePurchaseSnapshot','Plan.Price900000 nhưng Membership.PriceAtPurchase500000: TotalSoldValue và SoldValue500000, count1.'),
2747:('OccupancyAndAttendanceIgnoreCancelledSessions','Live capacity10 có2Confirmed+1Cancelled; cancelled session capacity100 bị loại; ConfirmedBookings2, Capacity10, Occupancy20%.'),
2749:('RevenueUsesTheLocalDayAndCountsOnlySucceededPayments','Revenue From=To01-12-2026local bao gồm17:30UTC30-11 và loại16:30UTC30-11, Collected500000.')})

program='src/SportsCenterManagement.Api/Program.cs'
code={
2280:anchor(program,'WebApplication.CreateBuilder'),2283:anchor(program,'UseSqlServer'),2284:anchor(program,'.AddIdentityCore'),
2287:anchor(program,'.ValidateDataAnnotations'),2293:anchor(program,'builder.Services'),
2502:anchor(program,'.AddIdentityCore'),2503:anchor(program,'RequiredLength = 8'),2527:anchor(program,'policy.WithOrigins'),
2578:anchor('src/SportsCenterManagement.Api/Middleware/ExceptionHandlingMiddleware.cs','class ExceptionHandlingMiddleware'),
2587:anchor('src/SportsCenterManagement.Api/Middleware/ExceptionHandlingMiddleware.cs','Detail = concurrency'),
2588:anchor('src/SportsCenterManagement.Api/Middleware/ExceptionHandlingMiddleware.cs','problem.Extensions["traceId"]'),
2294:anchor('global.json','"version"'),2494:anchor('src/SportsCenterManagement.Infrastructure/Persistence/Migrations/20261202190000_NotificationEventUniqueness.cs','class'),
2592:anchor('docs/database-lifecycle.md','## Backup/restore'),2593:anchor('docs/database-lifecycle.md','giữ7'),
2590:anchor('docs/database-lifecycle.md','chưa cài lịch backup'),2594:anchor('docs/database-lifecycle.md','được truy cập'),
3074:anchor('docs/api/README.md','## Xác thực'),3075:anchor('docs/api/README.md','## Chạy kiểm chứng'),
3076:anchor('docs/api/README.md','## Response'),3071:anchor('docs/api/SportsCenterManagement.postman_collection.json','"info"'),
2780:anchor('docs/api/SportsCenterManagement.postman_collection.json','"info"'),3041:anchor('docs/api/SportsCenterManagement.postman_collection.json','"info"')}
categories=['Happy Path','Negative Path','Boundary','Validation','Authorization','State Transition','Database','Exception','Cross-module','Concurrency']
catalog=[]; review=[]
for b in blocks:
    n=int(b['id'][1:]); text=b['text'].replace('\uec03','').replace('\uec02','').strip()
    if b['kind']=='heading': kind,reason='heading','Tiêu đề cấu trúc; nội dung con được review riêng.'
    elif n in excluded: kind,reason=excluded[n]
    else: kind,reason='requirement','Nghĩa vụ sản phẩm, kỹ thuật, quy trình hoặc bàn giao có thể đối chiếu; giữ trong mẫu số dù chưa có test/execution.'
    item={'sourceId':b['id'],'section':b['section'],'sourceLocation':b['location'],'classification':kind,'reason':reason,'requirementIds':[],'reviewStatus':'REVIEWED'}
    review.append(item)
    if kind!='requirement':continue
    values=split.get(n,[text])
    for k,value in enumerate(values,1):
        rid=f'SPEC-{b["chapter"]}-{b["id"]}'+(f'-{k}' if len(values)>1 else '')
        item['requirementIds'].append(rid)
        process=b['chapter']==24 or b['section'] in ['25.3','25.5']
        rec={'id':rid,'sourceIds':[b['id']],'section':b['section'],'requirement':value,'actor':'Nhóm phát triển/vận hành' if process else 'Backend/QA','preconditions':'Đối chiếu phạm vi '+b['section']+' trong source DOCX v1.1 và quyết định nghiệp vụ đã chốt.','input':text,'expected':value,'businessRules':[b['id']],'modules':['Governance' if process else {21:'Architecture',22:'Security',23:'Acceptance',25:'Handoff'}[b['chapter']]],'impact':4,'probability':3,'implementationStatus':'NOT VERIFIED','codeEvidence':([code[n]] if n in code else []),'scenarios':[],'categoryAssessment':{},'extractionReviewStatus':'REVIEWED','testDesignStatus':'NOT DESIGNED','notes':'Đã review nguồn; không suy PASS từ build hoặc từ tên test. NOT VERIFIED nghĩa là chưa có đối chiếu đầy đủ, không khẳng định chưa có implementation.'}
        if process:rec['verificationKind']='PROCESS / DOCUMENT REVIEW'
        if n in verified or n in partial:
            method,oracle=(verified|partial)[n]; evidence=results(method); primary=next((e for e in evidence if '/full/' in e['path']),evidence[-1] if evidence else None)
            passed=primary is not None and set(primary['outcomes'])=={'Passed'}
            full=n in verified and len(values)==1
            rec['codeEvidence'].append(testanchor(method))
            rec['scenarios']=[{'id':rid+'-S01','category':'Database' if any(x in method for x in ['Sql','Migration','RowVersion','Seat']) else 'Authorization' if n==2511 else 'Happy Path','given':oracle.split(';')[0],'when':'Thực thi '+method,'then':oracle,'testMethod':method,'executionStatus':'PASS' if passed else 'NOT VERIFIED','executionEvidence':primary,'coverage':'FULL within stated test environment' if full else 'PARTIAL','limitations':'SQL local/Development fixtures; không suy ra chứng nhận production. '+('' if full else oracle)}]
            rec['implementationStatus']='PASS' if full and passed else 'PARTIAL'
            rec['testDesignStatus']='DESIGNED' if full else 'PARTIAL'
        if n==2590:
            rec['implementationStatus']='NOT IMPLEMENTED';rec['gap']='Chỉ có đề xuất lịch hằng ngày; docs xác nhận chưa cài lịch backup.'
        if n in [2587,2588,2502,2503,2527] and not rec['scenarios']:rec['implementationStatus']='PARTIAL'
        rec['categoryAssessment']={c:{'applicable':None,'reason':'Chưa đánh giá chi tiết loại test cho nghĩa vụ: '+value} for c in categories}
        if process:rec['categoryAssessment']={c:{'applicable':False,'reason':'Nghĩa vụ quy trình/tài liệu; cần review chứng từ thay vì test runtime.'} for c in categories}
        catalog.append(rec)
# Retain explicit navigation from excluded examples/headers to normative context.
for item in review:
    item['relatedRequirementIds']=[r['id'] for r in catalog if r['section']==item['section'] and r['id'] not in item['requirementIds']]
assert len({r['id'] for r in catalog})==len(catalog)
assert {r['sourceId'] for r in review}=={b['id'] for b in blocks}
assert all(set(r['requirementIds'])<=set(x['id'] for x in catalog) for r in review)
for name,data in [('governance-catalog.json',catalog),('governance-source-review.json',review)]:
    (OUT/name).write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
summary={'sourceBlocks':len(review),'classifications':dict(Counter(r['classification'] for r in review)),'requirements':len(catalog),'statuses':dict(Counter(r['implementationStatus'] for r in catalog)),'extraction':'Manual source review completed; test design/category assessment intentionally incomplete. Process obligations remain in denominator.','evidenceLimits':['Security ruleset production log reports successful compile only; ruleset contains selected built-in analyzers, not complete SAST/DAST.','SQL migration/restore evidence local only; scheduled backups, production ACL/RPO/RTO not executed.','Default TestApiFactory uses Development/legacy=true; dedicated canonical test overrides legacy=false.','Missing source9.5→10.7 and18.4 cannot be restored; user decisions in docs/spec-readiness-decisions.md are authoritative additions, not source text.']}
(OUT/'governance-review-summary.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps(summary,ensure_ascii=True,indent=2))
