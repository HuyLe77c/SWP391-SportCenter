# Backend readiness — kiểm định đang thực hiện

## Cập nhật sau đợt giải quyết gap (03/12/2026)

Run mới nhất `executions/final2/final-readiness-2.trx`: **337/337 PASS, 0 FAIL, 0 SKIP**;
build thành công; coverage report được đính kèm trong cùng thư mục. Các số liệu
297/324 bên dưới là lịch sử.

Đã bổ sung và kiểm chứng: Member filters; pause policy duration/count với audit;
gói 0 VND; idempotency expiry; unique notification events; SQL scheduling lock
cho last-credit/cross-calendar/coach slot/attendance; cash payment và audit cùng
transaction; live JWT account/role validation; canonical API envelope với legacy
mode rõ ràng; `/memberships/purchase` theo giá server; migrations forward/down/
reapply; backup checksum/verify/restore; selected mutation tests; security JWT,
protocol, anonymous, CORS và static .NET ruleset; Profile change bằng mã email.

Postman/Swagger đã xuất lại (144 operations), hướng dẫn ở `docs/api/README.md`;
database lifecycle ở `docs/database-lifecycle.md`; quyết định Booking gap và
No Refund ở `docs/spec-readiness-decisions.md`.

**Vẫn chưa thể gọi FULLY VERIFIED:** deep implementation/oracle reconciliation
toàn bộ catalog chưa xong; một số kiến trúc business service lệch chương21;
các background jobs ngoài MembershipExpiry chưa đầy đủ; lịch backup deployment
chưa cài; chưa có staging/production để xác minh vận hành; RTM vẫn có các hàng
NOT TESTED/DRAFT. 337 test xanh không tự chứng minh mọi yêu cầu DOCX đã đạt.

**Kết luận hiện tại: NOT READY / NOT FULLY VERIFIED.**
Không có chấp thuận rủi ro của chủ dự án để gọi READY WITH ACCEPTED RISKS.

Nguồn chính: DOCX v1.1, SHA-256 trong `source/manifest.json`. Đã đọc văn bản,
bảng, công thức, 7 hình và lưu locator XML thay cho số trang chưa render.
Các sơ đồ được xem trực tiếp; phần nguồn bị đứt cuối9.5→10.7 và mâu thuẫn
No_Refund/§8.11 được giữ như điểm chưa chốt.

## Kết quả có bằng chứng

- Baseline: 275 test đạt, `executions/baseline.trx`.
- Regression mới ban đầu: 11 fail/4 pass, `executions/spec-red.trx`.
- SQL Server2022 Express local thực thi schema gốc trên DB riêng;
  constraint, rowversion, API persistence và phân trang10000 dòng đã chạy.
- SQL test chỗ cuối phát hiện deadlock1205 bị EF bọc thành InvalidOperationException,
  API trả500. Có sửa middleware nhận diện chuỗi inner exception để trả409;
  run `final-regression.trx` đã qua cả5 SQL tests.
- `final-regression.trx`: 296/297 đạt; còn1 sai HTTP code amount mismatch422/409.
  Mapping đã sửa theo §25.1. Run mới `verified-regression.trx`: **297/297 PASS,
  0 FAIL, 0 SKIP**, gồm5 test SQL Server; build trong lệnh dotnet test thành công.
- Dependency audit NuGet đã chạy, `executions/dependency-audit.json`;
  đây không thay thế SAST/DAST hay xác nhận không có mọi lỗ hổng.

Các lỗi đã có regression và bản sửa: JWT thiếu iat; liên kết tài khoản với Member
thứ hai; Coach tạo Workout Plan ngoài phạm vi; item dùng bài tập thiếu/inactive
hoặc chỉ số âm; Workout Result liên kết PT của Coach khác; yêu cầu hỗ trợ Payment
thiếu link; đọc support bằng replay status trước kiểm quyền; ngày báo cáo9999-12-31;
cash kích hoạt gói cho Member bị khóa; permission mặc định chặn tự mua/xem Payment;
HTTP code Payment mismatch; SQL deadlock trả500. Chi tiết và source evidence nằm
trong các file `people-findings.md`, `scheduling-findings.md`, `finance-findings.md`
và các test `*SpecificationTests.cs`.

## Coverage gate chưa đạt

`requirement-catalog.json` hiện chứa **2750 ứng viên yêu cầu**, không phải2750
yêu cầu đã được kiểm chứng. `traceability.csv` là RTM nháp. Các câu mẫu, metadata,
quy tắc ghép và trường dữ liệu còn cần rà soát nguyên tử/đối chiếu độc lập.
Không dùng việc có sourceId hoặc có template scenario để nhận extraction/design100%.

| Chỉ số bắt buộc | Trạng thái trung thực |
|---|---|
| Requirement Extraction Coverage | Chưa xác lập mẫu số nguyên tử đã review; không công bố100% |
| Requirement-to-Code Traceability | Một phần có anchor; chưa đối chiếu sâu toàn bộ |
| Requirement Test Design | Một phần có Given/When/oracle cụ thể; phần còn lại DRAFT/NOT DESIGNED |
| Requirement Test Execution | Chưa ánh xạ và kiểm tra oracle cho từng yêu cầu nguyên tử |
| Passed Requirement Coverage | Chưa tính; test đạt không đồng nghĩa toàn bộ yêu cầu đạt |
| Blocked/Failed/Untested Requirement counts | Cần hoàn thiện RTM; không đồng nhất với số test fail/pass |

## Công việc còn lại

1. Review nguyên tử catalog, gắn từng yêu cầu với file/class/line và oracle thật;
   phân loại mọi phần nguồn, không bỏ khỏi mẫu số để làm đẹp chỉ số.
2. Hoàn thiện test cho các rule chưa có evidence, chuyển scenario DRAFT thành
   case có dữ liệu cụ thể, đánh giá đủ10 nhóm test cho từng yêu cầu.
3. Kiểm chứng cạnh tranh last-credit, PT slot, callback/notification đồng thời,
   rollback giữa chừng và cross-module còn thiếu.
4. SQL schema tạo mới đã chạy nhưng project chưa có EF migrations để chứng minh
   migrate/rollback đúng đặc tả. Không coi chạy schema SQL là pass migration gate.
5. Mutation testing chưa thực hiện; SAST/DAST, backup/restore, SLA/performance đầy
   đủ chưa được kiểm chứng. Đo query10000 dòng chỉ là bằng chứng giới hạn.
6. Hợp đồng success envelope/API route/schema khác DOCX và chính sách chưa chốt
   phải được đối chiếu/giải quyết; hiện chưa đủ cơ sở xác nhận FE integration ready.

Mọi database test dùng tên `SportsCenterSpecAudit_<GUID>` và được dọn theo whitelist;
không chỉnh database nghiệp vụ `SportsCenterManagement`. Không thực hiện Git
pull/checkout/reset/merge/commit.
