# Thay đổi cơ sở dữ liệu

## Phạm vi

Chỉ dùng SQL Server cục bộ với dữ liệu giả. Không kết nối Somee hoặc chạy lệnh thay đổi DB nghiệp vụ. Không tạo migration EF trùng với hai migration đã có. Giữ nguyên ApprovedSchema.sql vì đây là mốc ban đầu của lịch sử EF.

| Đối tượng | Thay đổi | Dữ liệu hiện có |
|---|---|---|
| dbo.Classes.RegistrationType | varchar(16), NOT NULL, cho phép SingleSession, FullCourse, Both | Cột mới nhận Both |
| dbo.Plans.Priority | int, NOT NULL, CHECK >= 1 | Cột mới nhận 1, manager chủ động chỉnh bậc |
| Plans.BenefitsJson, Memberships.BenefitsAtPurchaseJson | GroupClass có weeklyLimit tùy chọn | Không ghi lại JSON cũ, không tính ngược hạn mức |
| Messages | Dùng loại thông báo NOTI-015 và RelatedType SupportReply, khóa theo ID phản hồi | Không tạo bảng, không phát lại phản hồi cũ |

## Chọn đường nâng cấp

1. Xuất backup và thử phục hồi trên DB tách biệt. Kiểm tra tên DB, quyền, lịch sử EF, số hàng và kiểu dữ liệu hiện có. Khi phát hiện cột cùng tên nhưng sai định nghĩa, dừng để đối chiếu schema.
2. DB do EF quản lý dùng migration 20261214013252_AddClassRegistrationType rồi 20261215003745_AddPlanPriority theo BE/README.md. Không ghi thủ công vào __EFMigrationsHistory. DB SQL cũ có Classes và Plans nhưng thiếu cột chỉ dùng [bản vá](../BE/database/20261215_ClassRegistrationAndPriority.sql) sau khi kiểm tra bản sao. Dùng trình chạy hiểu GO. Script có transaction và XACT_ABORT, kiểm tra tồn tại theo tên. CHECK sẽ từ chối giá trị sai thay vì ghi đè.
3. CloudDeploySchema.sql dành cho cài đặt mới. Không chạy toàn bộ bundle trên DB đang có dữ liệu. Chạy BE mới trước FE, phối hợp thời điểm bật bán gói có hạn mức tuần. BE cũ không hiểu weeklyLimit.
4. Sau nâng cấp đối chiếu tổng số dòng, hợp đồng đã mua, quyền đăng ký, hóa đơn và báo cáo. Khi rollback ứng dụng, tạm dừng bán hoặc đặt các gói mới có weeklyLimit. Giữ cột bổ sung và dữ liệu. Chỉ khôi phục từ backup đã kiểm tra nếu đã có kế hoạch đối soát giao dịch phát sinh.

## Kiểm chứng

- Đã tạo DB QA từ đầu qua 7 migration EF. Log riêng của lệnh này trống. Xem thêm kết quả kiểm thử migration trong tests-be.csv. [legacy.sql](legacy.sql) và [legacy.log](legacy.log) kiểm tra chạy bản vá hai lần trên hai bảng mô phỏng có dữ liệu. Tên lớp và JSON 8 lượt không đổi. Đây là thử nghiệm tương thích tối thiểu.
- Fixture SQL áp dụng bản vá hai lần. Test EfMigrationsCreateRollbackAndReapplyWithoutLosingExistingBusinessRows nằm trong [danh sách kết quả](tests-be.csv). Sửa test SePay chọn đúng mốc trước migration, tránh dựa vào vị trí cuối danh sách.
- Các DB QA tạo riêng cho các kịch bản thủ công được giữ lại trên máy. Fixture xUnit tự quản lý vòng đời DB test. Không xác minh full bundle trên tài khoản hosting, cấu hình quyền SQL thực tế hoặc phục hồi backup production.
