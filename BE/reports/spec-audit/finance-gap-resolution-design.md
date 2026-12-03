# Chính sách hoàn thiện tài chính v1.1

Phạm vi được người dùng giao: giải quyết các gap readiness theo đặc tả, tiếp tục
tự chủ; không thêm gateway/refund ngoài cash MVP. Đây là thay đổi giới hạn trên
luồng đã có, giữ nguyên ownership và quyền xác nhận của staff.

1. `Price >= 0`, `Amount >= 0`: gói miễn phí đi qua Order/Pending Payment giống gói
   thu tiền. Chỉ staff có quyền mới xác nhận thành công, receipt ghi rõ0 VND.
   Quyền lợi được kích hoạt đúng một lần; báo cáo có1 giao dịch thành công nhưng
   số tiền thu0. Không tự ghi nhận tiền dương hoặc tự kích hoạt từ FE.
2. Idempotency retention24h: Completed hết hạn được giải phóng để key có thể tái
   sử dụng. Key đang Processing không tự giải phóng chỉ vì thời gian trôi qua:
   chưa biết nghiệp vụ đã có side effect hay chưa, tái chạy có thể thu/ghi trùng.
   Recovery phải qua đối soát/Release có kiểm soát. Cùng key trong TTL vẫn phải
   kiểm payload và trả lại kết quả gốc; phạm vi key bao gồm actor và endpoint.
3. Notification chống trùng cả khi đồng thời: SQL filtered unique index trên
   RecipientUserId/Category/RelatedType/RelatedId cho Notification có RelatedId.
   Giữ AnyAsync là đường nhanh, index mới là ràng buộc cuối cùng. Losing insert
   do đúng index này trả false và detach entity, không nuốt lỗi FK/lỗi SQL khác.
   Script nâng cấp phát hiện duplicates cũ thì dừng báo lỗi, không tự xóa lịch sử.

## Scenario và oracle trước implementation

- FREE-001: Plan0 → Order0 → Payment Pending0; Member tự confirm bị từ chối;
  staff confirm hai lần → một Membership, một receipt, một successful Payment,
  CollectedAmount0 và SucceededCount1.
- KEY-EXP-001: clock cố định, Completed key expires đúng Now → claim mới; key
  Completed chưa hết hạn→Replay, payload khác→Conflict; key Processing hết
  retention→InProgress, không phát sinh record/side effect mới.
- NOTI-SQL-001: hai DB contexts cùng gửi một event cho cùng User; kết quả true
  đúng1, false đúng1; SQL chỉ1 row. Seed raw duplicate phải bị SQL2601/2627;
  event/recipient khác vẫn tạo được. Đồng thời phát hiện FK invalid phải không
  bị coi là duplicate, bảo đảm filter catch không che lỗi dữ liệu.
- Script migration chạy hai lần không đổi cardinality; EF migration do parent
  quản lý tích hợp đúng index/rollback, không sửa schema gốc tại worker.
