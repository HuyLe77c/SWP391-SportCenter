# Thiết kế kiểm thử tài chính và hợp đồng

Nguồn: DOCX §14–20, block S01491–S02275. Catalog JSON là bản trích xuất ứng viên,
không được gọi là test design hoàn chỉnh cho các scenario còn DRAFT.

## Rủi ro, kịch bản và oracle trước khi viết test

| ID | Nguồn | Rủi ro | Given / When | Oracle |
|---|---|---|---|---|
| FIN-SUPPORT-LINK | S01769 §16.2 | 4×4: yêu cầu thanh toán không có payment ID khiến đối soát không truy vết | Member đã đăng nhập, category Payment; gửi thiếu relatedType/relatedId, hoặc type Order, hoặc ID rỗng | 400 + SUPPORT_RELATED_RESOURCE_INVALID; không ghi SupportRequest, không gửi NOTI-012 |
| FIN-SUPPORT-VALID | S01769 | 4×3: kiểm tra quá chặt làm mất luồng hợp lệ | Member có Payment; gửi RelatedType Payment + ID của mình | 201; lưu đúng RelatedId/Type; không đọc được Payment của Member khác |
| FIN-IDEMPOTENCY | S02249–S02252 | 5×4: retry tạo giao dịch lặp | Claim và complete key; claim cùng user/path/hash rồi đổi hash/user/path | Replay trả JSON ban đầu; đổi hash Conflict; user/path khác New; số row đúng |
| FIN-STATE-LEAK | S01766 | 4×4: người không được phân công nhận dữ liệu khi request cùng trạng thái | Staff khác gửi cùng trạng thái của request InProgress | Forbidden; không lộ nội dung request qua response |
| FIN-REPORT-MAX | S01685–S01686 | 3×3: upper bound DateOnly.MaxValue gây lỗi thay vì validation | Tạo RevenueReportQuery From 9999-12-01, To 9999-12-31 | ReportResult không thành công, REPORT_PERIOD_INVALID; không ném lỗi AddDays overflow |
| FIN-E2E | §14.4/14.5/14.8/15.3, S01539/S01557/S01607 | 5×4: HTTP contract bỏ validation hoặc không duy trì nhất quán Payment→Membership→Report | Member gửi Order/Payment kèm amount/status giả; Member tự confirm; Manager confirm sai số tiền rồi đúng và retry; người khác đọc payment/receipt | Giá từ Plan; Pending trước confirm; 403 tự confirm; sai tiền không kích hoạt gói; confirm đúng chỉ tạo 1 Membership/Receipt; Report chỉ tính 1 Payment Succeeded; IDOR 403 |
| FIN-BLOCKED-ACTIVATION | §8.7, §14.5 S01549/S01557 | 5×4: Member bị Blocked sau khi tạo pending vẫn nhận gói Active | DB có Order/Payment Pending, Member hiện Blocked; staff confirm tiền mặt đúng số tiền | Failure MEMBER_INACTIVE; Payment Pending, Order PendingPayment, không Membership/Receipt |

## Điểm cần làm rõ

- Gateway chỉ áp dụng khi chọn provider (§2.2/14.6); vẫn giữ yêu cầu trong mẫu số với điều kiện.
- Schema SQL hiện có khác bảng gợi ý §19; không tự thay schema theo tên bảng trong hình.
- Success envelope §20.3 khác direct DTO hiện tại; chưa thay toàn bộ contract vì có thể ảnh hưởng FE và mọi test hiện có. Báo cáo conflict rõ.
- Giá 0 hợp lệ ở §17/19 nhưng Order/PaymentService đòi >0; cần phân biệt free plan với giao dịch thu tiền theo schema chốt.

## Review

Test mới sẽ tái sử dụng TestApiFactory, assertion exact status/code + DB state.
Các test case mới có design trên; các catalog item khác chưa được kiểm thử không nhận PASS.
