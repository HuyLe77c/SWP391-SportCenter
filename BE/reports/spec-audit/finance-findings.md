# Kiểm định tài chính, báo cáo, thông báo, dữ liệu và API (§14–20)

Đã đọc 785 block trích xuất trong phạm vi này, gồm bảng và sơ đồ liên quan.
Catalog hiện có 646 assertion ứng viên; mỗi assertion có assessment 10 nhóm test.
**Đây chưa phải bằng chứng đạt 100% test design hoặc execution.** Nhiều kịch bản
trong catalog còn `designStatus: DRAFT`, không có fixture/oracle đủ cụ thể để chạy.
Các anchor source được ghi là bằng chứng đối chiếu một phần, không tự nhận PASS.

## Defect cần reproduce trước khi sửa

| ID | Mức độ | Nguồn | Phát hiện từ source | Regression |
|---|---|---|---|---|
| FIN-001 | High | §16.2 S01769 | SupportRequestService.CreateAsync cho category Payment bỏ RelatedType/RelatedId; chỉ kiểm tra khi người dùng tự gửi RelatedType | PaymentSupportRejectsMissingOrWrongBusinessLink |
| FIN-002 | High | §16.2 S01766, §17.7 | ChangeStatusAsync trả request đầy đủ ngay khi target == current Status trước khi kiểm tra assigned handler/owner; nhân viên không được phân công có thể đọc request bằng mutation replay | UnassignedReceptionistCannotReadRequestByRepeatingItsCurrentStatus |
| FIN-003 | Medium | §15.8 S01685/S01686 | ReportService.TryResolvePeriod thực hiện DateOnly.MaxValue.AddDays(1) không có guard | ReportRejectsAnUnrepresentableExclusiveUpperDate |
| FIN-004 | High | §8.7, §14.5 | ConfirmCashAsync không kiểm tra lại Member bị Blocked sau khi tạo Order/Payment, vẫn kích hoạt Membership | CashConfirmationRechecksMemberStatusBeforeActivatingMembership |
| FIN-005 | High | §14.4/§20.5.10 | RolePermissionService mặc định Member không View/Create Payments, khiến luồng self-service Order→Payment bị chặn ở middleware dù service có kiểm tra ownership | CashPurchaseEnforcesServerPriceOwnershipAndSingleRevenueRecognition |
| FIN-006 | Medium | §25.1 PAYMENT_AMOUNT_MISMATCH | PaymentProblemMapping trả 422 cho sai số tiền, đặc tả yêu cầu 409; phát hiện khi E2E đi qua middleware sau FIN-005 | CashPurchaseEnforcesServerPriceOwnershipAndSingleRevenueRecognition |

## Chênh lệch và giới hạn còn mở

- §20.3 response thành công có envelope `success/message/data/meta/errors`;
  Controllers đang trả trực tiếp DTO. Cần thống nhất contract, không đánh dấu
  phù hợp chỉ vì endpoint trả 200/201.
- §14.2/14.3 và §19 gợi ý PaymentCode/OrderCode, ProviderReference, bảng
  PaymentTransactions/Receipts và nhiều bảng riêng; triển khai dùng
  PaymentNumber/OrderNumber, ReceiptCode trong Payment, JSON và bảng gộp.
  Phải phân biệt tương đương nghiệp vụ với tương thích schema vật lý; chưa có
  phê duyệt mapping thì không kết luận tất cả schema đúng đặc tả.
- OrderService và PaymentService từ chối giá/tổng tiền 0, trong khi §17.6 và
  §19.5 dùng Amount >=0. Đây là khác biệt biên còn cần làm rõ luồng gói miễn phí.
- PaymentService chỉ Cash; không có webhook gateway. §2.2/14.6 có điều kiện
  chọn nhà cung cấp; các dòng gateway giữ trong mẫu số với lý do không áp dụng
  hiện tại, không tự xóa khỏi catalog.
- ReportService có aggregation, snapshot giá, lọc local day và loại Pending/Failed
  khỏi thu tiền; chỉ các assertion thực tế chạy có bằng chứng mới nhận PASS.
- NotificationPublisher kiểm tra dedupe bằng AnyAsync rồi INSERT; chưa chứng minh
  chống duplicate khi hai producer đồng thời bằng SQL unique constraint.
- IdempotencyStore lưu ExpiresAt nhưng ClaimAsync không kiểm tra hết hạn; chưa
  có xác nhận policy cho key sau 24h. Đừng nhận PASS cho vòng đời key toàn phần.
- Không tìm thấy exporter Excel/PDF hoặc saved reports trong các report service;
  yêu cầu quyền trước export/audit saved report vẫn được giữ là conditional.
- Mục §18.4 thiếu trong nguồn; diagram Booking thể hiện Attended/NoShow nhưng
  phần chữ yêu cầu Attendance độc lập. Đã ghi tách ý hình khỏi mô hình persistence.

## Thực thi và review

Đã reproduce FIN-001/002/003 trong `executions/spec-red.trx` do parent thực thi:
Created thay vì BadRequest, OK thay vì Forbidden và ArgumentOutOfRangeException
trên upper date. FIN-004/005 cũng bị phát hiện qua regression (thành công sai khi
Member Blocked; Forbidden ở POST Order hợp lệ). Các guard và default permission
được sửa sau RED. Run `executions/verified-regression.trx` xác nhận cả 8 case
FinanceSpecificationTests PASS, cùng support/history fixture regressions trong
suite 297/297 PASS do parent thực thi. 12 concrete scenario links của finance
được gắn TRX executionId; các scenario DRAFT và trạng thái yêu cầu PARTIALLY
IMPLEMENTED/NOT VERIFIED được giữ nguyên. SQL constraints/concurrency không
được suy ra từ các case EF InMemory này.
Fixture SupportRequestsEndpointsTests được sửa để gắn Payment thật của Member,
thay vì hợp thức hóa yêu cầu Payment không có ID. Parent đang điều phối green,
SQL Server và regression. Tham chiếu TRX chính thức từ parent trước khi nâng
scenario thành PASS/FAIL. Test mới dùng dữ liệu giả, factory riêng từng case,
exact status/code và kiểm tra DB side effect; review kỹ thuật KEEP, chưa có
human acceptance/merge và không tự nhận đã có.
