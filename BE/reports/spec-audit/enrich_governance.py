"""Read-only source checks and reviewed security/contract scenario mapping.
Run after review_governance.py. Static evidence is explicitly not an HTTP oracle.
"""
import json,re,pathlib,hashlib
from collections import Counter
ROOT=pathlib.Path(__file__).resolve().parents[2];OUT=ROOT/'reports/spec-audit'
catalog=json.loads((OUT/'governance-catalog.json').read_text(encoding='utf-8'))
sources={int(b['id'][1:]):b for b in json.loads((OUT/'source/blocks.json').read_text(encoding='utf-8'))}
files={p.relative_to(ROOT).as_posix():p.read_text(encoding='utf-8-sig') for p in (ROOT/'src').rglob('*.cs') if 'obj' not in p.parts and 'bin' not in p.parts}
def anchors(path,needle):
    return [{'path':p,'line':txt[:m.start()].count('\n')+1,'symbol':needle,'scope':'STATIC SOURCE ONLY'} for p,txt in files.items() if path in p for m in list(re.finditer(re.escape(needle),txt))[:1]]
checks=[]
def check(rec,label,evidence,oracle,scenario,category='Validation',gap=None):
    cid=rec['id']+'-STATIC'
    item={'id':cid,'requirementId':rec['id'],'check':label,'sourceEvidence':evidence,'oracle':oracle,'observed':'Anchors found: '+str(len(evidence)),'executionStatus':'COMPLETED SOURCE INSPECTION','scope':'Không thay thế HTTP/SQL integration hoặc chứng minh điều kiện vận hành.'}
    checks.append(item)
    for e in evidence:
        if e not in rec['codeEvidence']:rec['codeEvidence'].append(e)
    rec['sourceAuditStatus']='REVIEWED'
    rec['sourceAuditEvidence']={'path':'reports/spec-audit/governance-static-checks.json','checkId':cid}
    rec.setdefault('scenarios',[]).append({'id':rec['id']+'-AUDIT-S01','category':category,'given':scenario[0],'when':scenario[1],'then':oracle,'testMethod':None,'executionStatus':'NOT TESTED','verificationKind':'MANUAL / INTEGRATION SCENARIO','executionEvidence':None})
    if rec['testDesignStatus']=='NOT DESIGNED':rec['testDesignStatus']='DESIGNED'
    if rec['implementationStatus']=='NOT VERIFIED' and evidence:rec['implementationStatus']='PARTIAL'
    if gap:rec['gap']=gap
    rec['categoryAssessment'][category]={'applicable':True,'reason':label+'; scenario có dữ liệu/điều kiện/oracle cụ thể, chưa chạy nếu không có testMethod.'}

# Individual security statements were read alongside these concrete call paths.
# Fields: exact source path/symbol, stimulus, oracle, material limitation.
P='SportsCenterManagement.Api/Program.cs';A='Infrastructure/Identity/IdentityAuthService.cs';R='Infrastructure/Identity/RefreshTokenService.cs';J='Infrastructure/Identity/JwtTokenIssuer.cs';AW='Infrastructure/Persistence/AuditWriter.cs'
plans={
2502:(P,'AddIdentityCore','Tạo account giả với password AccountPassword123!, đọc PasswordHash và gọi UserManager.CheckPasswordAsync','PasswordHash khác plaintext và Verify thành công qua Identity; không custom reversible encryption.',None),
2503:(P,'RequiredLength = 8','Đăng ký với password abc, thiếu digit, thiếu uppercase và password hợp lệ','Password yếu bị từ chối; password hợp lệ tạo được account.',None),
2504:(J,'expires:','Phát JWT, đọc exp/nbf, gọi endpoint trước và sau exp','exp hữu hạn theo AccessTokenMinutes; token hết hạn bị401.',None),
2505:(R,'RevokeAsync','Login account giả rồi logout và replay refresh token','Refresh token đã thu hồi bị401, không phát cặp token mới.',None),
2506:(P,'SigningKey','Quét tracked/untracked source và appsettings; so sánh fingerprint key môi trường triển khai','Không chứa signing secret thật; key chỉ cấu hình từ secret store/environment.', 'Chưa có lịch sử Git/secret store production để xác minh toàn bộ lịch sử; test signing key giả không tự là leak.'),
2507:(A,'LoggerMessage','Login/refresh/logout bằng token canary, thu log provider in-memory','Không có access/refresh token canary trong log.', 'Chưa có canary log-capture test toàn pipeline.'),
2508:(R,'rawToken','Gửi token qua query trên /auth/refresh, đồng thời gửi body đúng chuẩn','Query không cấp token; body/Authorization mới là kênh được chấp nhận.',None),
2509:('Api/Controllers/AuthController.cs','EnableRateLimiting','Cấu hình permit2 rồi gửi3 login hoặc forgot-password trong cùng cửa sổ','Request thứ3 trả429, trước đó nhận status chức năng hợp lệ.',None),
2511:('Api/Controllers','[Authorize','Gọi mọi protected action thiếu bearer token','Mỗi action trả401 trước mọi mutation.',None),
2512:('Api/Configurations/AuthorizationPolicies.cs','PaymentOperations','Member token POST xác nhận cash, rồi Receptionist đủ permission thử lại','Member403, staff đủ policy được đi tiếp vào kiểm tra nghiệp vụ.',None),
2513:('Infrastructure/Bookings/BookingService.cs','actor','MemberA đọc/hủy booking của MemberB bằng GUID hợp lệ','403/404, không thay đổi booking của B.',None),
2514:('Api/Controllers','Authorize','Gọi API trực tiếp bỏ qua UI bằng Member token vào manager action','403 dù request tự khai role quản lý trong body.',None),
2515:('Api/Controllers/BookingsController.cs','Actor','MemberA gửi MemberId/UserId/CoachId của B vào request đặt lớp','Actor lấy từ token; request không tạo booking dưới danh tính B.',None),
2516:('Infrastructure/Bookings/BookingService.cs','actor','MemberA biết đúng GUID booking của B rồi GET/cancel','GUID đúng không đủ quyền;403/404 và dữ liệu B giữ nguyên.',None),
2518:('Application/Contracts','Required','POST member thiếu FullName, invalid date và amount âm qua raw HTTP','Server từ chối cấu trúc và nghiệp vụ; không ghi dòng không hợp lệ.', 'Cần ma trận DTO toàn API, không chỉ kiểm một form.'),
2519:('Application/Contracts','MaxLength','Gửi chuỗi đúng MaxLength và MaxLength+1 ở từng DTO','Biên hợp lệ đi tiếp; vượt biên400, không lưu giá trị bị truncate.',None),
2520:('Api/Controllers','IFormFile','Gửi multipart vượt giới hạn vào từng upload endpoint được công bố','Nếu có upload:413 trước ghi file; nếu không có upload:không có surface multipart.', 'Không tìm thấy upload controller; yêu cầu điều kiện nếu có, phải đánh giá lại khi thêm upload.'),
2521:('Infrastructure','ExecuteSql','Gửi search=\' OR 1=1-- và sort không hợp lệ','Input không trở thành SQL syntax; kết quả vẫn đúng quyền và không trả500.', 'Static scan chỉ tìm callsite SQL, chưa là kiểm chứng mọi đường ghép SQL.'),
2522:('Infrastructure/Members/MemberService.cs','Where','Search member bằng ký tự quote, %, _ và chuỗi SQL giả','Query parameterized; không mở rộng quyền hoặc trả dữ liệu ngoài bộ lọc.',None),
2523:('Api/Program.cs','AddJsonOptions','POST JSON có $type trỏ System.Diagnostics.Process cùng field hợp lệ','Không kích hoạt polymorphic arbitrary type; payload chỉ bind DTO.',None),
2524:('Api/Controllers/MembersController.cs','CreateMemberRequest','POST member thêm Status=Active/UserId/CreatedAt ngoài DTO','Không overpost thuộc tính Entity; field hệ thống do backend quyết định.',None),
2526:(P,'WithOrigins','Preflight origin localhost:5173 và https://untrusted.example.test','Chỉ origin cấu hình có Access-Control-Allow-Origin.',None),
2527:(P,'WithOrigins','Host Production với Cors:AllowedOrigins whitelist, preflight origin lạ và credentials','Không trả wildcard origin+Allow-Credentials.',None),
2528:(P,'allowedOrigins','Khởi tạo Development và Production với origin khác nhau','Mỗi host chỉ cho phép whitelist môi trường mình.', 'Chưa có môi trường Production triển khai; dùng setting riêng không chứng minh cấu hình ngoài repo.'),
2531:('Api/Controllers/AuthController.cs','LoginPolicy','Gửi3 login với permit2 cùngIP/cửa sổ','Lần3 trả429.',None),
2532:('Api/Controllers/AuthController.cs','RecoveryPolicy','Gửi3 forgot-password permit2 cùngIP/cửa sổ','Lần3 trả429.',None),
2533:('Api/Controllers/AuthController.cs','RecoveryPolicy','Gửi3 reset-password permit2 cùngIP/cửa sổ','Lần3 trả429, token không bị consume bởi request bị chặn.',None),
2534:('Api/Controllers/AuthController.cs','RecoveryPolicy','Spam resend-confirmation khi permit2','Lần3 trả429; không gửi email bổ sung.',None),
2535:('Api/Controllers/PaymentsController.cs','EnableRateLimiting','Spam tạo cash payment từ cùng user/IP qua ngưỡng cấu hình','Trả429 khi vượt ngưỡng, không tạo payment sau rejection.', 'RateLimitingExtensions chỉ đăng ký login/refresh/recovery; Payment không thấy policy nghiệp vụ.'),
2536:('Api/Controllers/BookingsController.cs','EnableRateLimiting','Spam booking hợp lệ/không hợp lệ từ cùng user/IP','Sau ngưỡng trả429 trước mutation.', 'Booking controller không thấy rate-limit policy riêng; idempotency không thay thế chống spam.'),
2537:('Api/Controllers','webhook','Gửi callback không chữ ký, chữ ký sai và replay callback hợp lệ','Reject callback giả; replay không ghi doanh thu/membership trùng.', 'Cash MVP; không có payment-provider webhook route để kiểm. Giữ nghĩa vụ nguồn và scope decision, không coi PASS.'),
2564:(AW,'BeforeJson','Đổi password rồi sửa Member bằng canary password/accessToken/refreshToken trong dữ liệu đầu vào','Audit payload không chứa bất kỳ canary secret hoặc private field ngoài allowlist.', 'AuditWriter nhận raw beforeJson/afterJson; cần kiểm allowlist từng caller, chưa có central scrubber.'),
2567:('Infrastructure/Bookings/BookingService.cs','BeginTransactionAsync','Hai Member cùng đặt session capacity1','Đúng1 confirmed; request còn lại409; DB count1.',None),
2569:('Infrastructure/PT/PtSessionService.cs','SchedulingMutationLock.AcquireAsync','Hai Member cùng đặt Coach/StartAt/60phút','Đúng1 confirmed; DB không có hai slot trùng.',None),
2571:('Infrastructure/Payments','Confirm','Gửi hai xác nhận cash đồng thời và replay cùng idempotency key','Chỉ1 succeeded effect,1 membership/receipt, doanh thu chỉ1 lần.', 'Provider callback chưa có route trong cash MVP.'),
2573:('Infrastructure/Persistence/SportsCenterDbContext.cs','IsRowVersion','Hai writer cập nhật cùng profile với RowVersion cũ','Writer2 xung đột, dữ liệu writer1 không bị ghi đè.',None),
2576:('Api/Middleware/ExceptionHandlingMiddleware.cs','Status409Conflict','PATCH Member bằng stale RowVersion qua HTTP','409 CONCURRENCY_CONFLICT và hướng dẫn reload, không500.', 'Test SQL hiện hữu kiểm DbUpdateConcurrencyException; không tự chứng minh HTTP PATCH stale token.'),
2578:('Api/Middleware/ExceptionHandlingMiddleware.cs','catch (Exception','Inject service throw InvalidOperationException trước response','Global middleware trả500 ProblemDetails, request sau vẫn phục vụ được.',None),
2580:('Api/Program.cs','InvalidModelStateResponseFactory','POST member thiếu FullName','400 VALIDATION_ERROR ProblemDetails, không persist.',None),
2581:('Api/Controllers/BookingsController.cs','ToProblem','Book session đã đầy','409 CLASS_SESSION_FULL, không mutate.',None),
2582:('Api/Controllers/MembersController.cs','Status404NotFound','GET member GUID không tồn tại','404 MEMBER_NOT_FOUND.',None),
2583:('Api/Program.cs','OnForbidden','Protected request thiếu token rồi Member gọi manager API','401 thiếu token,403 thiếu quyền; code/traceId có mặt.',None),
2584:('Api/Middleware/ExceptionHandlingMiddleware.cs','DbUpdateConcurrencyException','Inject DbUpdateConcurrencyException và SQL deadlock1205 inner exception','409 CONCURRENCY_CONFLICT cho cả hai.',None),
2585:('Api/Middleware/ExceptionHandlingMiddleware.cs','Status500InternalServerError','Inject SQL unavailable exception','500 INTERNAL_ERROR, không connection string trong response.',None),
2586:('Api/Middleware/ExceptionHandlingMiddleware.cs','Status500InternalServerError','Inject exception có message SECRET_CANARY','500 INTERNAL_ERROR, không SECRET_CANARY/stacktrace trong body.',None),
2587:('Api/Middleware/ExceptionHandlingMiddleware.cs','Detail = concurrency','Host Production inject exception có stacktrace/token canary','Response không stacktrace/private exception detail.',None),
2588:('Api/Middleware/ExceptionHandlingMiddleware.cs','traceId','Inject failure, đọc ProblemDetails và log record cùng request','traceId không rỗng và khớp trace trong log.', 'Middleware đưa traceId vào body; chưa có log-capture oracle xác nhận correlation.'),
2590:('docs/database-lifecycle.md','chưa cài lịch backup','Kiểm tra scheduler SQLExpress/Windows được vận hành','Có scheduled job daily chạy thành công và lưu backup đúng vùng.', 'Runbook chỉ đề xuất, chưa cài scheduler.'),
2591:('tests/SportsCenterManagement.Tests/SqlMigrationReadinessTests.cs','SqlBackupCanRestore','Backup synthetic DB có RESTORE-KEEP rồi restore vào DB khác','Dòng RESTORE-KEEP còn đúng1, checksum/restore thành công.',None),
2592:('docs/database-lifecycle.md','## Backup/restore','Người vận hành theo runbook restore DB test rồi smoke login/member','Khôi phục được DB độc lập và API smoke; hướng dẫn đủ quyền/path.', 'Runbook hiện chỉ mô tả nguyên tắc, thiếu lệnh backup/restore vận hành cụ thể.'),
2593:('docs/database-lifecycle.md','giữ7','Cài retention7 bản và tạo8 bản thử trong thư mục synthetic','Giữ7 bản gần nhất, không xóa bản ngoài whitelist.', 'Retention là baseline đề xuất; chưa thực thi job retention.'),
2594:('docs/database-lifecycle.md','được truy cập','Thử đọc .bak bằng principal không thuộc admin/SQL service','Access denied; backup không nằm webroot/public share.', 'Chưa kiểm ACL thật của môi trường triển khai.'),
2595:('docs/database-lifecycle.md','forward-fix','Mô phỏng deploy thất bại sau upgrade trên DB test có Member','Rollback/forward-fix hoặc restore phục hồi row; API smoke thành công.', 'Migration test chỉ một bước index; chưa full failed-deployment drill.'),
2598:('Api/Middleware/ExceptionHandlingMiddleware.cs','traceId','Gọi endpoint200 và endpoint500; capture request log','Cả hai có RequestId/TraceId truy vết được.', 'Chưa có request logging middleware xác nhận toàn bộ successful requests.'),
2599:('Api/Middleware/ExceptionHandlingMiddleware.cs','context.Request.Path','Gọi GET /api/v1/members thành công và inject failure','Log có endpoint cho cả success/failure.', 'Unhandled logger chỉ log path khi exception.'),
2600:('Api/Program.cs','Use','Gọi request200/400/401/403/409/500 rồi capture logs','Mỗi request có HTTP status tương ứng.', 'Chưa có custom request status logging assertion.'),
2601:('Api/Program.cs','Use','Đo request200/500 và capture logs','Mỗi request có elapsed milliseconds không âm.', 'Không thấy elapsed request logging middleware riêng.'),
2602:('Api/Middleware/ModulePermissionMiddleware.cs','LoggerMessage','Đăng nhập user giả rồi gọi protected request','Log chứa authenticated UserId, anonymous không giả danh.', 'Chưa chứng minh mọi endpoint log UserId.'),
2603:('Api/Middleware/ExceptionHandlingMiddleware.cs','LogUnhandledException','Inject exception rồi capture logger','Log record có error và correlation, response vẫn che chi tiết.',None),
2604:(AW,'action','Staff confirm cash và thay role; capture business logs/audit','Có action+entity+actor ghi kết quả nghiệp vụ quan trọng.',None),
2606:(AW,'BeforeJson','Submit password PASSWORD_CANARY rồi capture tất cả logs','Không record nào chứa PASSWORD_CANARY.', 'Chưa có canary log-capture toàn pipeline.'),
2607:(AW,'AfterJson','Login với token canary rồi capture logs','Không record nào chứa access/refresh token canary.', 'Chưa có canary log-capture toàn pipeline.'),
2608:(P,'SigningKey','Host test cấu hình key SECRET_CANARY rồi gây validation error','Không record/body nào chứa SECRET_CANARY.', 'Chưa có canary log-capture toàn pipeline.'),
2609:('Infrastructure/Payments','Amount','Confirm cash có canary private payment metadata','Log không chứa thông tin thanh toán nhạy cảm ngoài amount/code được phép.', 'Cash MVP không có PAN; chưa kiểm toàn caller.'),
2610:(AW,'BeforeJson','Sửa private support/member content PRIVATE_CANARY, capture log sink','Log không chứa nội dung riêng tư không cần thiết.', 'Cần allowlist dữ liệu riêng tư cho từng module, chưa kiểm động.')}

# Audit schema fields: aliases in the approved SQL schema are retained deliberately.
fieldmap={2541:'ChangeId',2542:'UserId',2543:'Action',2544:'RecordType',2545:'RecordId',2546:'BeforeJson',2547:'AfterJson',2548:'Reason',2549:'IpAddress',2550:'UserAgent',2551:'CreatedAt'}
for n,symbol in fieldmap.items():
    plans[n]=('Domain/Entities/ChangeRecord.cs',symbol,'Staff sửa Member synthetic FullName từ Before sang After với reason TestAudit','Audit field '+symbol+' khớp actor/entity/before/after/time của mutation.', 'UserAgent là optional theo nguồn; entity không lưu trường này.' if n==2550 else None)
auditoperations={2553:('Identity/IdentityAuthService.cs','TryWriteAsync','tạo/sửa/khóa account'),2554:('Roles/RolePermissionService.cs','TryWriteAsync','thay role'),2555:('Members/MemberService.cs','TryWriteAsync','tạo/sửa/khóa Member'),2556:('Memberships/MembershipService.cs','TryWriteAsync','thay Membership'),2557:('Memberships/MembershipService.cs','TryWriteAsync','pause/cancel Membership'),2558:('Scheduling','TryWriteAsync','đổi lịch/cancel Session'),2559:('Scheduling','TryWriteAsync','thay Coach'),2560:('Attendances','TryWriteAsync','sửa Attendance'),2561:('Payments','TryWriteAsync','confirm cash'),2562:('Memberships','TryWriteAsync','điều chỉnh credit'),2563:('Roles','TryWriteAsync','sửa system configuration')}
for n,(path,symbol,action) in auditoperations.items():plans[n]=('Infrastructure/'+path,symbol,'Staff đủ quyền '+action+' với dữ liệu synthetic','ChangeHistory có đúng actor/action/entityId/reason/before/after cho '+action+'; rollback không để audit sai trạng thái.', 'Tìm callsite không chứng minh mọi nhánh action; cần integration assert ChangeHistory từng mutation.')

# Architecture responsibility inspection: production services currently implement
# Application interfaces in Infrastructure. Keep that deviation visible.
architecture={
2279:(P,'WebApplication','C# entrypoint compiled; inspect project language and all source extensions.'),
2280:(P,'WebApplication.CreateBuilder','ASP.NET Core WebApplication routes API requests.'),
2281:('Domain/SportsCenterManagement.Domain.csproj','net10.0','.NET10 target in every project and pinned SDK global.json.'),
2282:('Infrastructure/Persistence/SportsCenterDbContext.cs','DbContext','Persistence uses EF Core DbContext and EF package references.'),
2283:(P,'UseSqlServer','Production DI selects SQL Server provider; test InMemory is isolated.'),
2284:(P,'AddIdentityCore','Auth uses ASP.NET Core Identity registration.'),
2285:(P,'AddAuthorization','Role/policy authorization registered server-side.'),
2286:(P,'AddSwaggerGen','Swagger/OpenAPI generated and routed for Development.'),
2287:('Application/Contracts/Members/CreateMemberRequest.cs','Required','DataAnnotations supply structural validation and service validates business rules.'),
2288:('Api/Middleware/ExceptionHandlingMiddleware.cs','ILogger','Production code uses ILogger; Serilog is optional.'),
2289:('tests/SportsCenterManagement.Tests/SportsCenterManagement.Tests.csproj','xunit','Test project explicitly references xUnit.'),
2290:('tests/SportsCenterManagement.Tests/SportsCenterManagement.Tests.csproj','Moq','Moq or NSubstitute dependency required by technology list; hand-written fakes are not proof of either library.'),
2291:('tests/SportsCenterManagement.Tests/TestApiFactory.cs','WebApplicationFactory','Integration fixture hosts API through WebApplicationFactory.'),
2292:('SportsCenterManagement.sln','Project','Source repository exists; no state-changing Git operation authorized.'),
2293:(P,'builder.Services','ASP.NET Core built-in service container registers services.'),
2294:('global.json','version','SDK pin is explicit; latestFeature rollForward permits installed feature-band roll forward; package versions in csproj explicit.'),
2342:('Api/Controllers/BookingsController.cs','class BookingsController','Controller types reside Api.'),
2343:('Api/Controllers/BookingsController.cs','CreateBookingRequest','HTTP binding stays Api Controller.'),
2344:(P,'AddJwtBearer','Token authentication registered in Api composition root.'),
2345:(P,'UseMiddleware','Middleware pipeline configured Api.'),
2346:(P,'InvalidModelStateResponseFactory','ApiController ModelState rejection uses unified ProblemDetails.'),
2347:('Api/Controllers/BookingsController.cs','IBookingService','Api depends on Application service abstraction.'),
2348:('Api/Controllers/BookingsController.cs','Ok(','API returns DTO/action results.'),
2349:(P,'AddSwaggerGen','Swagger+CORS registration must both remain Api.'),
2350:('Api/Controllers/BookingsController.cs','bookingService','Controller delegates state/credit/capacity to service.'),
2352:('Infrastructure/Bookings/BookingService.cs','IBookingService','Concrete usecase service currently Infrastructure, not Application as literal responsibility list.'),
2353:('Infrastructure/Bookings/BookingService.cs','CreateAsync','Service orchestrates member/session/membership/transaction.'),
2354:('Infrastructure/Bookings/BookingService.cs','ResolveMembershipAsync','Business validation implemented in concrete Infrastructure service.'),
2355:('Infrastructure/Bookings/BookingService.cs','OwnsMemberAsync','Resource ownership checked server-side in service.'),
2356:('Infrastructure/Bookings/BookingService.cs','SportsCenterDbContext','Concrete service injects DbContext directly; Application interface avoids EF dependency but literal abstract-data-access boundary is not implemented.'),
2357:('Infrastructure/Bookings/BookingService.cs','BeginTransactionAsync','Service owns transaction; transaction code located Infrastructure.'),
2358:('Infrastructure/Bookings/BookingService.cs','BookingResult','Service returns Application result to Controller.'),
2360:('Domain/Entities/Member.cs','class Member','Entities reside Domain.'),
2361:('Domain/Authorization/BusinessRoles.cs','class BusinessRoles','Roles represented by constants; inspect Domain for actual business enums.'),
2362:('Domain','ValueObject','Value Object implementation not found by this architectural pass.'),
2363:('Infrastructure/Scheduling/ScheduleRules.cs','class ScheduleRules','Rules predominantly Infrastructure rather than Domain.'),
2364:('Infrastructure/Memberships/MembershipService.cs','Status','State transitions predominantly Infrastructure rather than Domain.'),
2365:('Domain','Exception','Business result error codes used; Domain Business Exception type not found by this pass.'),
2366:('Domain/SportsCenterManagement.Domain.csproj','TargetFramework','Domain project has no ASP.NET/EF package or project references.'),
2368:('Infrastructure/Persistence/SportsCenterDbContext.cs','class SportsCenterDbContext','DbContext resides Infrastructure.'),
2369:('Infrastructure/Persistence/SportsCenterDbContext.cs','OnModelCreating','EF configuration resides Infrastructure.'),
2370:('Infrastructure','Repository','Dedicated repository not mandatory per21.6; direct EF services used.'),
2371:('Infrastructure/Identity/IdentityAuthService.cs','class IdentityAuthService','Identity implementation resides Infrastructure.'),
2372:('Infrastructure/Payments/PaymentService.cs','ConfirmCashAsync','Cash payment implementation present; external provider not implemented in cash scope.'),
2373:('Infrastructure/Notifications/SmtpEmailSender.cs','class SmtpEmailSender','SMTP/notification adapters reside Infrastructure.'),
2374:('Infrastructure/Memberships/MembershipExpiryWorker.cs','BackgroundService','Background worker resides Infrastructure.'),
2375:('Infrastructure/Persistence/AuditWriter.cs','ILogger','Logging adapter uses ILogger in Infrastructure.'),
2377:('Api/Controllers/BookingsController.cs','bookingService.CreateAsync','Inspect every controller action for delegation; sample Booking delegates.'),
2421:('Infrastructure/Bookings/BookingService.cs','CreateAsync','Service owns booking business logic.'),
2423:('Infrastructure/Bookings/BookingService.cs','ResolveMemberAsync','Member actor resolved from authenticated subject except authorized staff-on-behalf flow.'),
2424:('Infrastructure/Bookings/BookingService.cs','db.ClassSessions','Service queries session.'),
2425:('Infrastructure/Bookings/BookingService.cs','SessionBookingError','Service checks session state before booking.'),
2426:('Infrastructure/Bookings/BookingService.cs','ResolveMembershipAsync','Service validates Membership.'),
2427:('Infrastructure/Bookings/BookingService.cs','SportAccessBenefit','Service checks sport benefit.'),
2428:('Infrastructure/Bookings/BookingService.cs','HasMemberConflictAsync','Service checks class/PT overlap.'),
2429:('Infrastructure/Bookings/BookingService.cs','session.Capacity','Capacity count checked under serializable transaction.'),
2430:('Infrastructure/Bookings/BookingService.cs','db.Bookings.Add','Booking insert owned by service.'),
2431:('Infrastructure/Bookings/BookingService.cs','ScheduleRules.Confirmed','Confirmed row reserves capacity.'),
2432:('Infrastructure/Bookings/BookingService.cs','MembershipId','Booking references Membership; explicit Credit Ledger table not found in approved schema; do not call same thing ledger.'),
2433:('Infrastructure/Bookings/BookingService.cs','CommitAsync','Booking service commits relational transaction.'),
2434:('Infrastructure/Bookings/BookingService.cs','ToResponseAsync','Service maps result DTO.'),
2435:('Infrastructure/Bookings/BookingService.cs','class BookingService','Usecase services split by modules; maintainability size threshold unspecified.'),
2446:('Api/Controllers/MembersController.cs','MemberResponse','HTTP API exposes response DTO types, not EF Entity.'),
2457:('Application/Contracts/Members/CreateMemberRequest.cs','class CreateMemberRequest','Create/update/response have separate request/response types.'),
2461:('Application/Contracts/Members/CreateMemberRequest.cs','Required','FullName missing rejects400.'),
2462:('Application/Contracts/Members/CreateMemberRequest.cs','StringLength','FullName length151 exceeds150 limit and rejects400.'),
2463:('Application/Contracts/Members/CreateMemberRequest.cs','EmailAddress','Email invalid string rejects400.'),
2464:('Infrastructure/Members/MemberService.cs','Phone','Phone invalid format rejects server-side; DTO alone only length20.'),
2465:('Application/Contracts','Range','Numeric DTO ranges checked alongside business constraints.'),
2466:('Api/Configurations/UtcDateTimeJsonConverter.cs','DateTime','Malformed dates reject binding, UTC converter governs timestamps.'),
2468:('Infrastructure/Bookings/BookingService.cs','ResolveMembershipAsync','Expired membership booking denied.'),
2469:('Infrastructure/Bookings/BookingService.cs','session.Capacity','Full session booking denied.'),
2470:('Infrastructure/Scheduling','Coach','Overlapping coach assignment denied.'),
2471:('Infrastructure/Payments/PaymentService.cs','PaymentAlreadySucceeded','Repeated successful payment confirmation rejected/replayed without duplicate effects.'),
2472:('Application/Contracts/Members/CreateMemberRequest.cs','Required','DataAnnotations structural rules; concrete business services live Infrastructure, not Application/Domain.'),
2474:('Infrastructure/Bookings/BookingService.cs','await','EF I/O calls async; scan all production methods for synchronous database/network I/O.'),
2475:('Infrastructure/Bookings/BookingService.cs','CancellationToken','CancellationToken propagated through EF/service call chain.'),
2476:('Infrastructure/Bookings/BookingService.cs','await','Search production for .Result/.Wait() and review every finding.'),
2477:('Infrastructure/Bookings/BookingService.cs','BeginTransactionAsync','Transaction owned concrete service; literal layer placement differs.'),
2478:('Infrastructure/Bookings/BookingService.cs','BeginTransactionAsync','Measure SQL transaction duration with blocked SQL/external-service fault; no duration SLA specified.'),
2479:('Infrastructure/Bookings/BookingService.cs','CommitAsync','Audit/notifications happen after commit; review payment SMTP/provider paths for external calls under open transaction.'),
2480:('Infrastructure/Payments/PaymentService.cs','Pending','Cash Pending exists; provider confirmation/retry not implemented in current cash scope.'),
2484:('Infrastructure/Memberships/MembershipExpiryWorker.cs','ExpireDueAsync','Periodic worker expires memberships every15min.'),
2492:('Infrastructure/Memberships/MembershipExpiryWorker.cs','PeriodicTimer','One worker instance serial loop; no distributed job lock inspected.'),
2494:('Infrastructure/Persistence/Migrations/20261202190000_NotificationEventUniqueness.cs','class','Versioned migration file exists locally; Git commit intentionally not performed.'),
2495:('docs/database-lifecycle.md','migration','Review deployment history before editing applied migration; historical shared-environment execution unavailable.'),
2496:('Infrastructure/Persistence/Migrations/20261202190000_NotificationEventUniqueness.cs','Down','Notification downgrade drops index only; initial Down destructive explicitly restricted disposable DB.'),
2497:('tests/SportsCenterManagement.Tests/SqlMigrationReadinessTests.cs','MigrateAsync','Migration executed SQL test; exact runtime evidence in prior scenario.'),
2498:('docs/database-lifecycle.md','forward-fix','Rollback/forward-fix documented; SQL test preserves row for index downgrade.'),
2499:(P,'Build()','Application startup does not call Database.Migrate/EnsureDeleted; deploy migration requires controlled operator step.')}
for n,(path,symbol,oracle) in architecture.items():
    plans[n]=(path,symbol,'Review source/project references và thực hiện acceptance check: '+oracle,oracle,'Bằng chứng tĩnh chỉ phạm vi anchor; chưa thay thế runtime regression.' if n not in [2352,2354,2356,2362,2365,2472,2477,2480,2492] else oracle)
for n in range(2414,2420):
    verbs={2414:'truy vấn nhiều bảng tính quyền lợi',2415:'kiểm tra capacity',2416:'trừ credit',2417:'tính ngày Membership',2418:'xác nhận Payment',2419:'cập nhật state machine'}
    plans[n]=('Api/Controllers','Service','Review tất cả controller để tìm '+verbs[n],'Controller không tự '+verbs[n]+'; chỉ bind/auth/delegate/map response.','Cần rà soát từng action; không coi một controller mẫu là toàn bộ hệ thống.')
jobs={2485:'MembershipReminderJob',2486:'PendingPaymentExpirationJob',2487:'ClassSessionStatusJob',2488:'PTSessionReminderJob',2489:'NotificationRetryJob',2490:'PaymentReconciliationJob',2491:'CleanupJob'}
for n,job in jobs.items():plans[n]=('Infrastructure',job,'Gọi scheduled tick '+job+' hai lần với dữ liệu đến hạn','Job xử lý đúng tập đến hạn, chạy lại không side effect trùng; có log.','Không tìm thấy worker/job tương ứng trong source hiện tại; duy nhất MembershipExpiryWorker được đăng ký. Chưa chứng minh chỗ khác thay thế đầy đủ nghĩa vụ.')

dbfields={3010:('OnModelCreating','Đối chiếu danh sách Entity với ApprovedSchema.sql; mọi entity/bảng và ngoại lệ có quyết định.'),3011:('HasKey','Mọi bảng có PK đúng kiểu; thử duplicate key bị SQL từ chối.'),3012:('HasForeignKey','Insert FK giả bị SQL từ chối; quan hệ khớp approved schema.'),3013:('WithMany','Đối chiếu cardinality từng FK với navigation/model SQL; quan hệ1:1 có unique FK.'),3014:('IsRequired','Thử NULL vào từng NOT NULL; nullable fields hợp lệ lưu đượcNULL.'),3015:('HasIndex','Duplicate business key bị SQL unique constraint/index từ chối.'),3016:('HasCheckConstraint','Insert giá trị âm/status sai bị CHECK từ chối.'),3017:('OnDelete','Thử delete parent có business child; DeleteBehavior khớp chính sách giữ lịch sử.'),3018:('Status','Các endpoint archive/cancel giữ business rows; không hard-delete lịch sử.'),3019:('CreatedAt','Insert/update synthetic giữ CreatedAt và audit actor đúng; không client-overpost.'),3020:('IsRowVersion','Cập nhật cùng Member bằng RowVersion cũ bị conflict.'),3021:('PriceAtPurchase','Sửa Plan.Price sau purchase; Membership giữ PriceAtPurchase/BenefitsAtPurchase.'),3022:('MembershipId','Đối chiếu mô hình Credit Ledger yêu cầu với schema; đặt/hủy/complete giữ phép bảo toàn quyền lợi, không coi FK là ledger.'),3023:('Payment','Order/Payment relationship cóFK/cardinality/unique một succeeded effect đúng.'),3024:('HasCheckConstraint','Mọi status lưu trong miền đã thống nhất; transition không hợp lệ bị service từ chối.'),3025:('DateTime','UTC persisted và ngày báo cáo Asia/Ho_Chi_Minh, test biên17:00UTC chuyển ngày.')}
for n,(symbol,oracle) in dbfields.items():plans[n]=('Infrastructure/Persistence/SportsCenterDbContext.cs',symbol,oracle,oracle,'§25.3 checklist thiết kế cần chủ dự án xác nhận model/schema; anchor một cấu hình không chứng minh mọi entity.')
handoff={
3027:('SportsCenterManagement.sln','Project','Chạy dotnet build SportsCenterManagement.sln; exit0, không build error.'),
3028:('docs/database-lifecycle.md','Migration','EF migration tạo mới/nâng cấp SQL test, rollback1bước giữ row và reapply.'),
3029:('Infrastructure/Persistence/Seed/DatabaseSeeder.cs','Seed','Seed hai lần trên DB test: role/admin/synthetic data không duplicate; secret không plaintext trong source.'),
3030:('Infrastructure/Identity/IdentityAuthService.cs','LoginAsync','Login accountActive đúng password cấp JWT dùng được; sai/locked/disabled không cấp token.'),
3031:('Api/Configurations/AuthorizationPolicies.cs','PaymentOperations','Kiểm mọi role×endpoint×ownership; unauthorized không mutate dữ liệu.'),
3032:('Api/Controllers/PaymentProblemMapping.cs','StatusFor','Kích từng failure condition trong25.1; HTTP và code đúng table, không chỉ khai constant.'),
3033:('Application/Contracts/Members/CreateMemberRequest.cs','Required','Mọi endpoint bind DTO riêng và kiểm required/length/range/business rules; không overpost Entity.'),
3034:('Api/Middleware/ExceptionHandlingMiddleware.cs','InvokeAsync','Inject unexpected/SQL concurrency errors; ProblemDetails500/409 đúng và không stacktrace.'),
3035:('Api/Middleware/ExceptionHandlingMiddleware.cs','LogUnhandledException','Capture successful/error request logs:trace/endpoint/status/duration/actor đủ và không secret.'),
3036:(AW,'TryWriteAsync','Staff mutate member/account/payment/attendance:ChangeHistory có actor/action/entity/reason/before/after.'),
3037:('Infrastructure/Bookings/BookingService.cs','BeginTransactionAsync','SQL failure giữa insert vàcommit:không còn booking/credit mutation nửa chừng.'),
3038:('Infrastructure/Scheduling/SchedulingMutationLock.cs','AcquireAsync','Race lastseat/PTslot/lastcredit:chỉ1winner và DB invariants giữ nguyên.'),
3039:('Api/Filters/IdempotencyFilter.cs','Idempotency','Replay cùnguser/endpoint/key/payload trả kết quả cũ; payloadkhác409; userkhác không thấy response cũ.'),
3040:('Api/Configurations/SuccessEnvelopeOperationFilter.cs','Apply','So sánh OpenAPI schema từngroute với response canonical thực; legacy là compatibility riêng.'),
3041:('docs/api/SportsCenterManagement.postman_collection.json','"info"','Import collection/environment, chạy login→me→purchase→confirm→booking→attendance→report và assertions; existence file chưa là collection-run evidence.'),
3042:('tests/SportsCenterManagement.Tests/SportsCenterManagement.Tests.csproj','xunit','Unit tests rule quan trọng có oracle và chạy không skipped.'),
3043:('tests/SportsCenterManagement.Tests/TestApiFactory.cs','WebApplicationFactory','Integration WebApplicationFactory và SQL tests chạy, persisted effects được assert.'),
3044:('docs/spec-readiness-decisions.md','secret','Scan workingtree+lịch sửGit cho secret thật, xác minh findings với chủ key; không suy no-secret từ dependency audit.'),
3045:('README.md','dotnet','Thực hiện README fresh machine/test account:restore/build/configure DB/start API/login thành công.'),
3046:('docs/api/README.md','## Chạy kiểm chứng','Thiết lập môi trường tách biệt bằng tài liệu:connection/JWT/CORS/SMTP/rate limits; startup validation rõ lỗi khi thiếukey.'),
3047:('Infrastructure/Persistence/Seed/DatabaseSeeder.cs','Seed','Seed dữ liệu giả đủ cácrole/member/plan/session vào DB test; Postman FE smoke chạy được không dùng PII thật.'),
3067:('SportsCenterManagement.sln','Project','Solution đầy đủ Api/Application/Domain/Infrastructure/Tests restore vàbuild được từ bản bàn giao.'),
3068:('docs/database-lifecycle.md','Migration','Bàn giao ApprovedSchema.sql cùng versioned EF migrations; tạoDB mới và upgrade SQL test.'),
3069:('Infrastructure/Persistence/Seed/DatabaseSeeder.cs','Seed','Tài khoản/role/dữ liệu mẫu idempotent và không chứa mật khẩu production trong source.'),
3070:('docs/api/openapi.json','"openapi"','Snapshot OpenAPI validJSON, routes/schema/auth/error/envelope đồng nhất với server đang chạy.'),
3071:('docs/api/SportsCenterManagement.postman_collection.json','"info"','Collection validJSON có auth/variable/sample; chạy collection trên testenvironment và giữ kết quả assertion.'),
3072:('docs/spec-v1.1-reading-notes.md','Membership','Bàn giao spec business rules, source gap và quyết định NoRefund/Booking được phân biệt rõ; không giả nội dungDOCX thiếu.'),
3073:('tests/SportsCenterManagement.Tests/SportsCenterManagement.Tests.csproj','xunit','Bàn giao sourceUnit/Integration tests cùng command vàTRX; source test không tự là chứng cứ đã chạy.'),
3074:('docs/api/README.md','## Xác thực','Tài liệu mô tả bearer/refresh/logout/401/403 và role/ownership; FE thực hiện đúng token flow trên môi trườngtest.'),
3075:('docs/api/README.md','## Chạy kiểm chứng','Tài liệu deployment cấu hình secrets/DB/CORS/seed vàrun/build; operator thực hiện được trên testhost.'),
3076:('docs/api/README.md','## Response','Đọc APIcontract/error/request/response mẫu và kiểm wire login/member với envelope mặcđịnh; sample đúng camelCase/meta/ProblemDetails.')}
for n,(path,symbol,oracle) in handoff.items():plans[n]=(path,symbol,oracle,oracle,'Chứng cứ artifact tồn tại không thay thế end-to-end execution/đối chiếu đầy đủ mọi API.')

# Change-management checklist has process oracles, not a runtime endpoint.
changeoracles={3050:'Change request có ID/ngày/phạm vi.',3051:'Decision ghi rõ lý do và người yêu cầu.',3052:'Liệt kê các module/function chịu ảnh hưởng.',3053:'Đánh giá schema/data/migration/rollback.',3054:'Đánh giá endpoint/schema/status/envelope compatibility.',3055:'Đánh giá role/policy/ownership.',3056:'Đánh giá FE token parsing/forms/error handling.',3057:'Liệt kê test mới/regression/oracle cần cập nhật.',3058:'Có quyết định phê duyệt từ chủ nghiệp vụ, không suy từ người triển khai.',3059:'Cập nhật tài liệu business/API/operations tương ứng.',3060:'Code và migration cập nhật theo quyết định; không schema drift.',3061:'Regression phù hợp chạy đạt vàTRX liên kết đúng revision.',3062:'Ghi phiên bản/ngày thay đổi tài liệu.',3063:'Quy tắc nghiệp vụ quan trọng không thay code âm thầm; spec/decision phải được cập nhật.'}
for n,oracle in changeoracles.items():plans[n]=('docs/spec-readiness-decisions.md','Người dùng đã chốt','Review quyết định Booking missing-source/NoRefund ngày03-12-2026 và các thay đổi envelope/pause-policy.',oracle,'Tài liệu decision hiện có không tự chứng minh team approval/review cho mọi thay đổi lịch sử.')
plans[3078]=('Infrastructure/Payments/PaymentService.cs','ConfirmCashAsync','Chạy User→purchase→cashconfirm→Membership→class/PT→attendance→report trên một DBtest.','Membership/quyền lợi/credit/doanh thu và Audit nhất quán qua các module; không dùng CRUD rời rạc để bỏ rule.','Chưa có một oracle bao phủ toàn bộ chuỗi và mọi nhánh lỗi.')
plans[3100]=('Infrastructure/Bookings/BookingService.cs','BeginTransactionAsync','Review change diff Booking/Payment/PT và chạy lastseat/lastcredit/idempotency/unauthorized negative cases.','Transaction/concurrency/idempotency/authorization vẫn tồn tại và invariants giữ nguyên sau thay đổi giao diện.','Đây là nghĩa vụ xuyên suốt; một anchor không chứng minh mọi PR trong lịch sử.')

for rec in catalog:
    n=int(rec['sourceIds'][0][1:])
    if n not in plans:continue
    path,symbol,stimulus,oracle,gap=plans[n]
    evidence=anchors(path,symbol)
    if path.startswith('docs/') or path.startswith('tests/'):
        p=ROOT/path
        if p.exists():
            txt=p.read_text(encoding='utf-8-sig');position=txt.find(symbol)
            if position>=0:evidence=[{'path':path,'line':txt[:position].count('\n')+1,'symbol':symbol,'scope':'DOCUMENT / TEST SOURCE'}]
    if not evidence and pathlib.Path(path).suffix in ['.csproj','.sln','.json','.md']:
        candidates=[p for p in ROOT.rglob(pathlib.Path(path).name) if 'bin' not in p.parts and 'obj' not in p.parts and path in p.relative_to(ROOT).as_posix()]
        for p in candidates[:1]:
            txt=p.read_text(encoding='utf-8-sig');position=txt.find(symbol)
            if position>=0:evidence=[{'path':p.relative_to(ROOT).as_posix(),'line':txt[:position].count('\n')+1,'symbol':symbol,'scope':'PROJECT / DOCUMENT SOURCE'}]
    check(rec,'Đối chiếu '+rec['requirement'],evidence,oracle,('Môi trường test với dữ liệu giả và quyền đúng phạm vi.',stimulus),'Database' if 2541<=n<=2563 or 2590<=n<=2595 else 'Authorization' if 2511<=n<=2516 else 'Exception' if 2576<=n<=2588 else 'Validation',gap)
    if n in [2535,2536]:rec['implementationStatus']='NOT IMPLEMENTED'
    if n in jobs or n in [2290]:
        if not evidence:rec['implementationStatus']='NOT IMPLEMENTED'
    if n in [2362,2365]:
        rec['implementationStatus']='NOT VERIFIED'
        rec['gap']='Trách nhiệm layer có điều kiện: nếu dùng ValueObject/BusinessException thì thuộc Domain. Không có type không tự là thiếu chức năng; cần chốt cách áp dụng kiến trúc, không tạo type giả để đạt checklist.'
    if not evidence and n not in [2520,2550] and rec['implementationStatus']=='NOT VERIFIED':rec['gap']=((gap+' ') if gap else '')+'Không tìm thấy anchor chỉ định; chưa coi là bằng chứng implementation.'

# Every §25.1 row gets literal->symbol->controller->HTTP mapping evidence.
errorchecks=[]
errorstimuli={
'AUTH_INVALID_CREDENTIALS':'POST /auth/login với existing@example.test và WrongPassword123!.',
'AUTH_ACCOUNT_LOCKED':'Account tồn tại AccountStatus=Locked; POST login với password đúng.',
'AUTH_ACCOUNT_DISABLED':'Account tồn tại AccountStatus=Disabled; POST login với password đúng.',
'AUTH_TOKEN_EXPIRED':'GET /members bằng JWT signed đúng key/issuer/audience nhưng exp đã qua1phút.',
'AUTH_REFRESH_INVALID':'POST /auth/refresh với refreshToken=unknown-token.',
'AUTH_FORBIDDEN':'Member token POST thao tác manager-only.',
'MEMBER_NOT_FOUND':'Manager GET /members/00000000-0000-0000-0000-000000000001 khi DB không có GUID này.',
'MEMBER_ALREADY_EXISTS':'Staff POST hai Member dùng cùng phone0900000123.',
'MEMBER_BLOCKED':'Member có Status=Blocked dùng token hợp lệ POST booking lớp Open còn chỗ.',
'EMPLOYEE_NOT_FOUND':'Manager GET employee GUID không tồn tại.',
'COACH_NOT_AVAILABLE':'Staff phân công Coach Inactive vào class session Open.',
'COACH_TIME_CONFLICT':'Coach đã có PT10:00–11:00; phân công lớp10:30–11:30.',
'MEMBERSHIP_NOT_FOUND':'Staff GET membership GUID không tồn tại.',
'MEMBERSHIP_EXPIRED':'Member đặt lớp sau EndAt của gói đã hết hạn.',
'MEMBERSHIP_SUSPENDED':'Member có gói Suspended đặt lớp thuộc sport của gói.',
'MEMBERSHIP_CANCELLED':'Member có gói Cancelled đặt lớp thuộc sport của gói.',
'MEMBERSHIP_BENEFIT_INVALID':'Member có gói chỉ Gym đặt lớp sport Yoga.',
'MEMBERSHIP_INSUFFICIENT_CREDIT':'Member có0remaining credit POST PT với CoachActive.',
'CLASS_NOT_FOUND':'GET class GUID không tồn tại.',
'CLASS_SESSION_NOT_FOUND':'POST booking session GUID không tồn tại.',
'CLASS_SESSION_FULL':'Session capacity1 đã có1Confirmed; Member thứ2 POST booking.',
'CLASS_SESSION_CANCELLED':'Session Cancelled; Member hợp lệ POST booking.',
'CLASS_SESSION_CLOSED':'Session Closed; Member hợp lệ POST booking.',
'BOOKING_DUPLICATE':'Member POST booking cùng session có Confirmed của chính mình.',
'BOOKING_NOT_FOUND':'Member GET booking GUID không tồn tại.',
'BOOKING_CANCELLED':'Gọi thao tác yêu cầu booking Active trên booking Cancelled; đối chiếu policy idempotent cancel riêng.',
'BOOKING_CANCELLATION_EXPIRED':'Member hủy booking1phút trước lớp với cutoff2giờ.',
'BOOKING_TIME_CONFLICT':'Member đã có lớp10:00–11:00; POST lớp10:30–11:30.',
'PT_SESSION_NOT_FOUND':'Member GET PT GUID không tồn tại.',
'PT_SLOT_UNAVAILABLE':'Hai request Member khác nhau cùng Coach/StartAt/Duration60; request thua nhận lỗi.',
'PT_SESSION_ALREADY_COMPLETED':'Coach complete PT đã Completed với quyền phân công đúng.',
'ATTENDANCE_DUPLICATE':'Coach submit lại Attendance cùng Session/Member đã có record, kiểm endpoint batch có upsert policy riêng.',
'ATTENDANCE_LOCKED':'Coach sửa attendance Locked của lớp mình phụ trách.',
'PAYMENT_NOT_FOUND':'Staff GET payment GUID không tồn tại.',
'PAYMENT_ALREADY_SUCCEEDED':'Staff xác nhận lại cash payment Succeeded bằng key mới.',
'PAYMENT_AMOUNT_MISMATCH':'Staff xác nhận cash amount999 cho payment amount1000.',
'PAYMENT_PROVIDER_INVALID_SIGNATURE':'POST provider callback transaction giả với signature sai; yêu cầu route provider trước khi chạy.',
'PAYMENT_TRANSACTION_DUPLICATE':'Replay provider callback cùng transactionId vào payment khác; yêu cầu route provider trước khi chạy.',
'PAYMENT_FAILED':'Provider callback thông báo failed cho payment Pending; yêu cầu route provider trước khi chạy.',
'VALIDATION_ERROR':'POST /members thiếu FullName và phoneNumber sai định dạng.',
'CONCURRENCY_CONFLICT':'PATCH Member với RowVersion cũ sau khi writer khác đã cập nhật.',
'INTERNAL_ERROR':'Inject service throw InvalidOperationException("PRIVATE_CANARY") trong host test.'}
for rec in catalog:
    if rec['section']!='25.1':continue
    literal,http,*_=rec['requirement'].split(' | ');status=int(http)
    defs=[];mappings=[];calls=[]
    for path,txt in files.items():
        for m in re.finditer(r'public const string (\w+)\s*=\s*"'+re.escape(literal)+'"',txt):
            cls=re.search(r'(?:static )?class (\w+)',txt)
            if cls:defs.append((cls[1]+'.'+m[1],path,txt[:m.start()].count('\n')+1))
    for symbol,path,line in defs:
        for cp,ct in files.items():
            if symbol not in ct:continue
            if '/Controllers/' in cp:
                for m in re.finditer(re.escape(symbol),ct):
                    # A switch arm ends at the comma; an auth tuple is checked separately.
                    tail=ct[m.end():]; arm=re.match(r'\s*(?:or\s+[\w.]+\s*)*=>\s*StatusCodes\.Status(\d{3})\w+',tail)
                    if not arm:arm=re.match(r'\s*=>\s*\(\s*StatusCodes\.Status(\d{3})\w+',tail)
                    if arm:mappings.append({'path':cp,'line':ct[:m.start()].count('\n')+1,'symbol':symbol,'http':int(arm[1])})
            elif '.Infrastructure/' in cp:calls.extend(anchors(cp,symbol))
    # Global paths use literal code instead of a named domain constant.
    for path,txt in files.items():
        if literal in txt and '.Api/' in path and not any(e['path']==path for e in mappings):
            for m in re.finditer('"'+re.escape(literal)+'"',txt):mappings.append({'path':path,'line':txt[:m.start()].count('\n')+1,'symbol':literal,'http':None})
    manual={
      'AUTH_INVALID_CREDENTIALS':('Api/Controllers/AuthController.cs','The login or password is invalid.',401),
      'AUTH_TOKEN_EXPIRED':('Api/Program.cs','? AuthErrorCodes.TokenExpired',401),
      'AUTH_REFRESH_INVALID':('Api/Controllers/AuthController.cs','The refresh token is invalid or expired.',401),
      'INTERNAL_ERROR':('Api/Middleware/ExceptionHandlingMiddleware.cs','"INTERNAL_ERROR"',500)}
    if literal in manual:
        path,needle,httpvalue=manual[literal]
        mappings += [dict(a,http=httpvalue,scope='MANUALLY REVIEWED BRANCH; NOT EXECUTED') for a in anchors(path,needle)]
    evidence=[{'path':p,'line':line,'symbol':sym,'scope':'CONSTANT DEFINITION'} for sym,p,line in defs]+mappings+calls[:6]
    observed=[m['http'] for m in mappings if m['http'] is not None]
    review={'id':rec['id'],'code':literal,'requiredHttp':status,'constantDefinitions':len(defs),'controllerMappings':mappings,'businessCallsites':calls[:6],'staticHttpResult':'MATCH' if observed and all(s==status for s in observed) else 'MISMATCH' if any(s!=status for s in observed) else 'UNRESOLVED','runtimeStatus':'NOT TESTED'}
    errorchecks.append(review)
    scenario=('Account giả/DB synthetic, các điều kiện hợp lệ khác không thay đổi.',errorstimuli[literal]+' Giữ response và snapshot DB trước/sau.')
    oracle=f'HTTP{status}; ProblemDetails.code={literal}; traceId không rỗng; không leak stacktrace; mutation thất bại không ghi side effect.'
    gap=None
    if literal=='VALIDATION_ERROR':gap='Default ModelState path chưa thấy InvalidModelStateResponseFactory gắn code/traceId; không coi các constants dùng trong service là proof cho model-binding400.'
    elif not defs and not mappings:gap='Không có constant/callpath cho '+literal+' trong source hiện tại; không coi các code khác tương đương.'
    elif review['staticHttpResult']=='MISMATCH':gap='Controller mapping có HTTP khác đặc tả: '+str(observed)
    elif not calls:gap='Có định nghĩa/mapping nhưng chưa xác định producer nghiệp vụ thực sự phát code này.'
    check(rec,'Contract '+literal,evidence,oracle,scenario,'Exception',gap)
    rec['errorContractReview']=review
    if not defs and not mappings:rec['implementationStatus']='NOT IMPLEMENTED'
    # Retain prior runtime PASS only where an exact test method already exists.

(OUT/'governance-static-checks.json').write_text(json.dumps(checks,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
(OUT/'governance-error-contract-review.json').write_text(json.dumps(errorchecks,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
(OUT/'governance-catalog.json').write_text(json.dumps(catalog,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
summary=json.loads((OUT/'governance-review-summary.json').read_text(encoding='utf-8'))
summary.update({'statuses':dict(Counter(r['implementationStatus'] for r in catalog)),'sourceAuditedRequirements':sum(r.get('sourceAuditStatus')=='REVIEWED' for r in catalog),'designedRequirements':sum(r['testDesignStatus']=='DESIGNED' for r in catalog),'errorMappingStatic':dict(Counter(e['staticHttpResult'] for e in errorchecks)),'sourceFingerprints':{path:hashlib.sha256(txt.encode('utf-8')).hexdigest() for path,txt in files.items()},'regenerate':'python reports/spec-audit/review_governance.py then python reports/spec-audit/enrich_governance.py'})
(OUT/'governance-review-summary.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps({k:v for k,v in summary.items() if k!='sourceFingerprints'},ensure_ascii=True,indent=2))
