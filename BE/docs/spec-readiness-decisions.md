# Quyết định triển khai để đóng các khoảng trống kiểm định

Ngày03/12/2026. Phạm vi được người dùng yêu cầu: giải quyết các mục còn thiếu của
báo cáo readiness, bổ sung test và thực thi trên môi trường hiện có.

## Thiết kế thực hiện

Giữ solution .NET10, các tầng và schema đã có. Thêm các thay đổi có giới hạn vào
luồng hiện hữu và migration/bằng chứng kiểm thử; không tạo một backend thay thế.
Người dùng đã yêu cầu thực hiện toàn bộ công việc, gồm kiểm thử và sửa lỗi.

- Member query thêm khoảng thời gian UTC và bộ lọc Membership hiện hiệu lực.
- Pause dùng policy có cấu hình, giữ giới hạn30ngày của constraint hiện có;
  số lần mặc định được công bố là giá trị vận hành, không mạo nhận DOCX quy định.
- Gói giá0 hợp lệ theo Amount>=0; vẫn xác nhận đúng quyền và cấp quyền lợi đúng1lần.
- Idempotency completed hết24giờ có thể tái sử dụng; Processing chưa tự giải phóng
  vì còn khả năng side effect đang chạy. Có test payload khác/user khác/endpoint khác.
- Notification thêm unique index và xử lý race, không xóa dữ liệu trùng tự động khi migrate.
- Lịch/credit kiểm tra dưới khóa SQL cho một trung tâm, gồm cross-flow lớp/PT.
- EF migrations tạo mới và nâng cấp dùng SQL/versioned model; test forward,
  down/reapply trên DB riêng và backup/restore. Không migrate DB nghiệp vụ tự động.
- API success envelope là contract chuẩn; giữ compatibility rõ ràng cho client cũ.
  Lỗi vẫn ProblemDetails. Swagger và test wire phải thể hiện cùng contract.
- Sinh Postman và hướng dẫn auth/token/timezone; test smoke bằng môi trường riêng.
- Mutation chạy trên bản sao cô lập; không sửa temporary source đang dùng của người dùng.

## Phần đặc tả không thể khôi phục từ code

Nguồn DOCX bị thiếu đoạn cuối9.5→10.7 và không có18.4. Giữ nguyên bản gốc,
đánh dấu source gap và truy vết các quy tắc Booking/PT còn xuất hiện ở17/20/23.
Tên No_Refund và phạm vi cash MVP là baseline xử lý không hoàn tiền; giải phóng
credit khi hủy đúng chính sách là hoàn quyền lợi, không phải hoàn tiền.
Người dùng đã chốt trực tiếp trong chat03/12/2026:

1. Dùng chương17/20/23 làm chuẩn triển khai cho phần Booking thiếu.
2. Không hoàn tiền; vẫn giải phóng lượt hợp lệ theo chính sách hủy.

Đây là quyết định nghiệp vụ của người dùng, không phải giả định của người triển
khai. Vẫn giữ locator/source gap để không giả vờ nội dung thiếu đã tồn tại.

## Kế hoạch kiểm chứng

Từng nhóm có requirement→risk→scenario→oracle trước code, red→green cho defect.
Parent điều phối build để tránh bin/obj ghi đồng thời. Toàn bộ regression cuối,
SQL concurrency, contract, migration/restore, security/performance và mutation
phải có log/TRX và liên kết trong RTM. Chỉ ghi PASS khi đúng oracle đã chạy.
