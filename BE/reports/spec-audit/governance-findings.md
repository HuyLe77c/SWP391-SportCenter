# Rà soát chương21–25

Đây là kiểm định có giới hạn bằng chứng, không phải xác nhận READY.
Mọi block nguồn825/825 được giữ trong source-review với locator XML, phân loại,
lý do và liên kết tới nội dung quy phạm. Danh mục công việc giai đoạn, glossary,
header và code ví dụ không tự trở thành requirement runtime. Nghĩa vụ quy trình,
đầu ra và bàn giao vẫn nằm trong mẫu số543 yêu cầu.

Đã đối chiếu source/scenario cho toàn bộ chương21,22 và25, gồm42 contract lỗi.
Source inspection có phạm vi ghi rõ tại từng anchor; scenario chưa chạy ghi
NOT TESTED, không nâng PASS từ việc tìm thấy tên class/constant hay build thành công.
Chương23/24 vẫn còn các nghĩa vụ acceptance/process chưa đối chiếu code đầy đủ.

## Bằng chứng thực thi được dùng

- TRX regression đầy đủ được ưu tiên khi ánh xạ test method; không suy từ tên test.
- Migration SQL thực: tạo mới, down/reapply index, giữ Member; reset migration0
  chỉ trên DB dùng một lần. Không suy thành rollback mọi deployment production.
- Backup SQL thực: CHECKSUM, VERIFYONLY, RESTORE MOVE, kiểm dòng RESTORE-KEEP.
- Last-seat, PT-slot, RowVersion: kiểm DB sau cạnh tranh, không chỉ HTTP.
- Auth/logout/refresh/rate-limit, CORS và anonymous sweep: oracle được đọc trong test.
- Canonical envelope test override LegacyResponses=false; TestApiFactory mặc định
  Development và legacy=true. Không dùng phần lớn legacy suite để chứng minh wire
  contract canonical toàn bộ API.

## Khoảng trống có thể hành động

- Payment và Booking thiếu rate-limit policy nghiệp vụ; các policy hiện tại chỉ
  login/refresh/recovery. Idempotency không thay thế giới hạn spam.
- Global unexpected/concurrency errors có code/traceId; default ModelState400 và
  ApiControllerBase.Failure cần wire assertion riêng cho code/traceId.
-38 error HTTP mappings đã đối chiếu tĩnh;4 chưa giải quyết: VALIDATION_ERROR
  cho model binding và3 provider-only codes. Không coi static MATCH là runtimePASS.
- Provider callback/signature/transaction duplicate không có route trong cash MVP;
  giữ requirement nguồn và phạm vi quyết định, không ghi PASS hoặc xóa mẫu số.
- Ngoài MembershipExpiryWorker, không tìm thấy producer/service/worker thực hiện
  reminder, pending-payment expiry, class-session timed state, PT reminder,
  notification retry, reconciliation và technical cleanup. Cần chức năng hoặc
  quyết định phạm vi rõ ràng; đổi tên job không phải lỗi tự thân.
- Concrete business services và transactions nằm Infrastructure; trách nhiệm
  Application/Domain trong nguồn khác vị trí thực tế. Đây là deviation kiến trúc
  cần đối chiếu, không tự suy business flow hỏng. ValueObject/BusinessException
  chỉ là trách nhiệm layer nếu pattern được dùng; không yêu cầu tạo type giả.
- Chưa có oracle log-capture cho status/duration/actor/correlation toàn request
  hoặc canary secrets; AuditWriter nhận JSON từ caller nên cần kiểm allowlist.
- Lịch backup/retention/ACL/RPO/RTO production chưa vận hành. Runbook công bố
  baseline đề xuất; một test restore local không chứng minh lịch backup đã cài.
- Security production-build log chỉ xác nhận compilation với selected built-in
  analyzers trong security.ruleset; không thay cho SAST/DAST toàn diện.

Source gap9.5→10.7 và18.4 được giữ. Quyết định người dùng về Booking17/20/23 và
NoRefund được tham chiếu tại docs/spec-readiness-decisions.md; không giả vờ đó là
văn bản đã tồn tại trong DOCX.

Tái lập: chạy review_governance.py, sau đó enrich_governance.py. Hai script chỉ
đọc source/TRX và ghi artifact kiểm định, không build hoặc sửa sản phẩm. Summary
lưu fingerprint source để biết khi nào cần chạy lại sau thay đổi code.
