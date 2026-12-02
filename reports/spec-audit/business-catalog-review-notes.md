# Rà soát nguồn chương 9–20

Đã đọc nguồn text và xem trực tiếp image1/3/5/6/7: Membership, ClassSession,
Payment, Booking và ERD. Không coi dòng chứa ảnh là supporting rỗng: mỗi ảnh
được giữ thành yêu cầu, có mô tả trạng thái/quan hệ đã đọc từ ảnh.

Catalog đã loại header, câu mở đầu, JSON mẫu và ví dụ thời gian khỏi mẫu số;
giữ riêng quy tắc Backend không tin payload giá/trạng thái. Các quy tắc cùng
invariant được gộp và giữ tất cả sourceIds, kể cả khi xuất hiện ở chương khác.
Field/schema/API route vẫn là yêu cầu kiểm chứng; không bỏ để giảm mẫu số.

`designStatus=REVIEWED` chỉ áp dụng nơi đã đọc assertion và gắn scenario cụ thể.
Các dòng còn DRAFT/NOT VERIFIED là công việc đối chiếu chưa hoàn tất, không phải
kết luận implementation thiếu. Category có applicable=null là chưa đánh giá,
không phải N/A. Không được quảng bá catalog này là đã kiểm chứng 100% yêu cầu.

Các scenario có PASS dùng executionId/testName/TRX thật, chọn execution mới nhất
theo Times.finish, bỏ mutation artifacts. Red cũ vẫn giữ nguyên trong executions;
không ghi đè lịch sử lỗi bằng tên test mới. Implementation vẫn PARTIAL vì một
oracle hẹp không chứng minh toàn bộ requirement (ví dụ giá0 không chứng minh âm;
scope PT không chứng minh cấm chẩn đoán y tế; envelope không assert tất cả field).

Đã đọc thân các test SchedulingSpecification, SqlSchedulingSpecification,
FinanceSpecification, FinanceReadiness, FinanceSqlSpecification và contract
envelope. SQL chứng minh slot Coach, xung đột lớp/PT, một credit cuối và attendance
atomic/concurrent. Notification oracle chứng minh unique event cùng race, context
thua còn dùng được và FK547 không bị nuốt. Idempotency có replay/hash/actor/path và
expired Processing giữ InProgress. Không nâng PASS sang các route khác chỉ vì
cùng dùng service.

Nguồn bị cắt tại S01143 và thiếu Booking9.5→10.7/18.4 vẫn là source gap. Chính sách
đã được người dùng chốt trong docs/spec-readiness-decisions.md: dùng17/20/23 cho
Booking thiếu; NoRefund, giải phóng lượt hợp lệ khác hoàn tiền. Gateway, Waitlist,
Invoice điện tử là nhánh điều kiện; tên bảng đề xuất19.2 và Ledger khuyến nghị
không tự động là bằng chứng approved schema26 bảng sai.

Giới hạn còn lại: chưa đọc toàn bộ service/DTO/schema/assertion cho mọi field,
mọi route và mọi chuyển trạng thái; các dòng DRAFT cần đối chiếu tiếp. Chưa đưa
ra defect mới chỉ từ thiếu oracle. Chỉ sửa catalog/ledger và script curation;
không sửa product code, không build/test song song với parent.
