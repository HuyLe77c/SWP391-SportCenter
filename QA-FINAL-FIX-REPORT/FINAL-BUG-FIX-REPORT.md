# Báo cáo sửa lỗi Sports Center Management

Ngày 17/12/2026 · Mốc đối chiếu 7026bbc · Chỉ thay đổi trong workspace.

## BUG-05 · Mua lại gói đã hết hạn

Manager mở hồ sơ có gói một tháng hết hạn 17/11/2026. Trước khi sửa, chọn lại đúng gói làm ô dự kiến lấy ngày 17/11 từ hợp đồng cũ. Hai script độc lập đều trả exit 1. Riêng script mua lại cho thấy thông tin sau ghi sổ đã đúng. Lỗi nằm ở cách chọn mốc dự kiến trên giao diện.

Điều kiện cũ so mã gói, trong khi nhiều hợp đồng có thể dùng chung mã gói. FE nay phân biệt xem hợp đồng với mua, gia hạn và nâng cấp. Khi chưa chọn gói mới, ô dự kiến không lấy hạn cũ. Khi xem gói hiện hành, ngày giữ nguyên và thao tác sửa hồ sơ không tự thu tiền. Hợp đồng hết hạn hoặc đã hủy được tính lại theo kỳ lịch. Sau thanh toán dùng kết quả API.

| Bước | Trước | Sau |
|---|---|---|
| Chọn lại gói tháng ngày 17/12 | 17/11/2026 | 17/01/2027 |
| Bấm “Để sau” | Assertion sai ngày | Đúng hạn dự kiến, doanh thu không đổi |
| Thanh toán và F5 | Hiển thị ban đầu khác ngày lưu | Dự kiến, API, SQL và F5 cùng ngày 17/01/2027 |

Ảnh [trước khi sửa](before-expiry.png), [sau khi sửa](expiry.png), [mua lại trước](before-repurchase.png) và [mua lại sau](repurchase.png). Đối chiếu [hủy](expired.log), [thanh toán](repurchase.log) và [SQL](sql-final.log). Giao dịch mua lại tăng 150.000 đồng. Hợp đồng cũ vẫn Expired, hợp đồng mới Active.

## Các lỗi liên quan

- Quyền lợi cũ có thể bị mất tổng lượt khi đổi trần tuần. FE giữ tổng, đơn vị và các quyền khác. Nội dung tư vấn phân biệt gói chỉ tập gym và gói không có quyền lớp. Planner tính cả lịch đã đặt và các buổi vừa đề xuất.
- Ngữ cảnh AI có thể chọn gói Scheduled thay cho gói đang dùng. BE ưu tiên hợp đồng hiện tại và mô tả quyền theo dữ liệu lúc mua, tách khỏi danh mục đang bán.
- CSV giao dịch thiếu lọc theo ngày. Đã thêm khoảng ngày kết hợp với từ khóa và trạng thái, thống nhất giờ trung tâm khi xuất.
- Đổi tài khoản có nguy cơ dùng lại danh sách cũ. Vùng dữ liệu khởi tạo lại theo tài khoản và vai trò. Khi kiểm thử, đăng xuất chậm làm màn hình đăng nhập dựng lại giữa lúc nhập thông tin. Đã đợi kết thúc đăng xuất trước khi chuyển trang. Xem [trước](before-logout.log) và [sau](extended.log).

- Đổi lịch hai lần cho cùng một buổi chỉ gửi tin lần đầu. Khóa chống trùng gắn với mã buổi nên tin tiếp theo bị bỏ. BE dùng ChangeId của bản ghi đổi lịch để phân biệt sự kiện. Gửi lại đúng khung giờ đã lưu trả kết quả hiện tại, không tạo thêm tin. [Trước](before-weeks.log) có 1 tin, [sau](weeks.log) có 2 tin cho 2 lần đổi thành công kể cả khi phát lại yêu cầu cuối.

## File mã nguồn và test thay đổi

Các đường dẫn FE dưới đây tính từ FE/src, trừ file test.

| Nhóm | File |
|---|---|
| Hạn, hạn mức và chuyển đổi dữ liệu | utils/plan.js, utils/format.js, api/mappers.js, contexts/DataContext.jsx |
| Hồ sơ, danh mục và quầy | pages/manager/ManagerUsersPage.jsx, pages/manager/ManagerPackagesPage.jsx, pages/receptionist/ReceptionistMembersPage.jsx |
| Mua và thu tiền | components/payment/ProfilePayment.jsx, components/payment/OnlineCheckoutModal.jsx, pages/payment/PaymentTransactionsPage.jsx |
| Quyền hội viên và tư vấn | pages/member/MemberPackagesPage.jsx, pages/member/MemberAutoPlannerPage.jsx, pages/member/MemberHealthCalculatorPage.jsx, utils/aiAssistantEngine.js |
| Phiên | App.jsx, layouts/MainLayout.jsx |
| BE | BE/src/SportsCenterManagement.Infrastructure/Ai/AiAssistantService.cs, BE/src/SportsCenterManagement.Infrastructure/Persistence/AuditWriter.cs, BE/src/SportsCenterManagement.Infrastructure/Scheduling/ClassSessionService.cs |
| Regression | FE/tests/repurchase.test.js, BE/tests/SportsCenterManagement.Tests/AiEndpointsTests.cs |

Không sửa schema, lịch sử mua, API thanh toán hoặc chính sách check-in. Các script kiểm tra bổ sung nằm trong thư mục báo cáo mới.
