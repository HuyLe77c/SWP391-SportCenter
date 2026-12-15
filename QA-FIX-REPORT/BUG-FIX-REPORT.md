# Báo cáo sửa lỗi SportHub

Ngày 15/12/2026. Đối chiếu [QA gốc](../QA-20261215/BA-QA.md) với mã làm việc trên dev. Bảng đếm 5 lỗi chính, 3 lỗi hạ tầng kiểm thử và 2 nhóm lỗi phát hiện khi rà soát. 8 test cùng thiếu cột được tính là một nguyên nhân. Các giới hạn nghiệm thu nằm ở [vấn đề còn lại](REMAINING-ISSUES.md).

| Bug ID | Mô tả | Severity | Root cause | Đã sửa | Đã test | Kết quả |
|---|---|---|---|---|---|---|
| BUG-01 | Manager, lễ tân lưu hồ sơ tự thu tiền | High | Dùng giá niêm yết làm thực nhận khi lưu | Tách modal, nhập đúng tiền, khóa gửi lặp | Chrome, API, SQL | Hồ sơ không tăng thu, xác nhận 150.000 chỉ ghi một lần |
| BUG-02 | Member và lễ tân vượt số buổi/tuần | High | FE quy đổi số buổi thành tổng kỳ | weeklyLimit trong snapshot, kiểm tra từng tuần khi giữ chỗ | xUnit, SQL, HTTP | Lần hai 422, hủy đặt lại được, cả khóa không ghi dở |
| BUG-03 | Thiếu hội viên và danh sách liên quan | High | Chỉ lấy trang đầu | Kiểm tra và ghép đủ trang cho màn hình cần toàn bộ danh sách | Node, API, Chrome | Manager 112/112, đợt sau cả quầy và báo cáo 117 |
| BUG-04 | Nhật ký và CSV Manager thiếu dòng | Medium | Lọc trên 100 bản ghi | Lấy đủ, lọc ngày UTC+7, ẩn IP, chặn xuất khi lỗi | Chrome, Node | 115/115 rồi 154/154 |
| BUG-05 | Hạn gói sai ngày | Medium | Dùng 30/365 ngày cho kỳ lịch | Cộng kỳ theo đơn vị và mốc UTC, dùng endAt khi đã có | Node, xUnit | 15/12 đến 15/01, qua tháng ngắn và năm nhuận |
| DB-01 | Fixture SQL lỗi | High | Thiếu RegistrationType, Priority | Bản vá bổ sung, đồng bộ fixture và cloud bundle | SQL Server | Các ca lỗi cũ đã qua |
| DB-02 | Test rollback SePay | Medium | Chọn sai migration tiền nhiệm | Tra đúng tên migration | xUnit SQL | Đạt |
| API-01 | OpenAPI lệch, test ghi file | Medium | Snapshot cũ, xuất tự động | Xuất có chủ đích, mặc định so sánh | Test hợp đồng | Đạt |
| NOTI-01 | Báo đã đọc khi API lỗi, thiếu phản hồi hỗ trợ | Medium | FE bỏ qua lỗi, BE chỉ báo lúc mở phiếu | Chờ server, giữ trạng thái đọc, thông báo chủ phiếu | Lỗi 500 giả lập, thử lại, F5, xUnit | 1 chưa đọc, sau thành công còn 0 |
| REP-01 | Dashboard sai kỳ khi rỗng hoặc lỗi | Medium | Fallback danh sách chung | Chặn KPI và CSV thiếu dữ liệu, lọc theo kỳ, ghi rõ thực thu | Chrome, xUnit | Lỗi báo cáo khóa xuất, tổng hội viên khớp |

## Đối chiếu và cách sửa

- BUG-01 từng làm doanh thu từ 1.800.000 lên 1.950.000 khi sửa hồ sơ. [check.log](check.log) cho thấy 0 sau cả hai cách lưu. Sai tiền bị 409, gửi lại cùng khóa vẫn chỉ 1 gói. ProfilePayment dùng khóa theo nhân viên, hội viên, gói và số tiền trong sessionStorage. API kiểm tra tiền và quyền. Không chỉnh lịch sử.
- BUG-02 từng đặt vượt 10/10 lần. [Test đỏ](red-be.log) trả OK khi khóa có hai buổi vượt giới hạn. BookingService kiểm tra cùng transaction và khóa lịch, tính theo giờ bắt đầu, bỏ lượt hủy. Kiểm tra khi chuyển gói và đổi lịch. 10 lần tranh hạn mức trên SQL đều giữ đúng một lượt.
- BUG-03/04 trước đây chỉ thấy 100/112 hội viên và 100/129 nhật ký. [extra.log](extra.log) dùng dữ liệu mới. Phân trang duyệt tuần tự theo metadata của API, không lặp hoặc lấy thêm khi đã đủ. Các wrapper vẫn cho phép yêu cầu một trang cụ thể. Không thay endpoint chi tiết hóa đơn thành danh sách.
- BUG-05 tách ngày dự kiến khỏi thời điểm hết hiệu lực. Gói cũ có tổng số buổi vẫn giữ nguyên. [red-fe.log](red-fe.log) và [fe.log](fe.log) ghi nhận trước/sau.
- NOTI-01 được tái hiện trực tiếp khi nhân viên đã phản hồi nhưng số chưa đọc vẫn bằng 0. BE gửi NOTI-015 theo từng replyId cho chủ phiếu, không đưa nội dung trao đổi vào thông báo. REP-01 giữ kỳ đang chọn, bỏ phản hồi cũ, dùng dữ liệu báo cáo và phân biệt doanh số với thực thu.

## Tệp thay đổi

Danh mục dưới đây được tạo từ Git diff và các tệp mới của lần sửa này. Báo cáo và dữ liệu QA nằm riêng trong QA-FIX-REPORT.

- [BE/database/20261215_ClassRegistrationAndPriority.sql](../BE/database/20261215_ClassRegistrationAndPriority.sql)
- [BE/database/CloudDeploySchema.sql](../BE/database/CloudDeploySchema.sql)
- [BE/docs/api/openapi.json](../BE/docs/api/openapi.json)
- [BE/README.md](../BE/README.md)
- [BE/src/SportsCenterManagement.Application/Contracts/Memberships/BenefitDefinition.cs](../BE/src/SportsCenterManagement.Application/Contracts/Memberships/BenefitDefinition.cs)
- [BE/src/SportsCenterManagement.Application/Contracts/Notifications/NotificationTypes.cs](../BE/src/SportsCenterManagement.Application/Contracts/Notifications/NotificationTypes.cs)
- [BE/src/SportsCenterManagement.Infrastructure/Bookings/BookingService.Course.cs](../BE/src/SportsCenterManagement.Infrastructure/Bookings/BookingService.Course.cs)
- [BE/src/SportsCenterManagement.Infrastructure/Bookings/BookingService.cs](../BE/src/SportsCenterManagement.Infrastructure/Bookings/BookingService.cs)
- [BE/src/SportsCenterManagement.Infrastructure/CheckIns/CheckInService.cs](../BE/src/SportsCenterManagement.Infrastructure/CheckIns/CheckInService.cs)
- [BE/src/SportsCenterManagement.Infrastructure/Memberships/MembershipService.cs](../BE/src/SportsCenterManagement.Infrastructure/Memberships/MembershipService.cs)
- [BE/src/SportsCenterManagement.Infrastructure/Memberships/MembershipUpgrade.cs](../BE/src/SportsCenterManagement.Infrastructure/Memberships/MembershipUpgrade.cs)
- [BE/src/SportsCenterManagement.Infrastructure/Memberships/MembershipUsage.cs](../BE/src/SportsCenterManagement.Infrastructure/Memberships/MembershipUsage.cs)
- [BE/src/SportsCenterManagement.Infrastructure/Plans/PlanService.cs](../BE/src/SportsCenterManagement.Infrastructure/Plans/PlanService.cs)
- [BE/src/SportsCenterManagement.Infrastructure/Scheduling/ClassSessionService.cs](../BE/src/SportsCenterManagement.Infrastructure/Scheduling/ClassSessionService.cs)
- [BE/src/SportsCenterManagement.Infrastructure/Support/SupportRequestService.cs](../BE/src/SportsCenterManagement.Infrastructure/Support/SupportRequestService.cs)
- [BE/tests/SportsCenterManagement.Tests/ApiContractReadinessTests.cs](../BE/tests/SportsCenterManagement.Tests/ApiContractReadinessTests.cs)
- [BE/tests/SportsCenterManagement.Tests/BookingsEndpointsTests.cs](../BE/tests/SportsCenterManagement.Tests/BookingsEndpointsTests.cs)
- [BE/tests/SportsCenterManagement.Tests/FinanceSqlSpecificationTests.cs](../BE/tests/SportsCenterManagement.Tests/FinanceSqlSpecificationTests.cs)
- [BE/tests/SportsCenterManagement.Tests/SqlSePayAtomicityTests.cs](../BE/tests/SportsCenterManagement.Tests/SqlSePayAtomicityTests.cs)
- [BE/tests/SportsCenterManagement.Tests/SqlServerSpecificationTests.cs](../BE/tests/SportsCenterManagement.Tests/SqlServerSpecificationTests.cs)
- [BE/tests/SportsCenterManagement.Tests/SupportRequestsEndpointsTests.cs](../BE/tests/SportsCenterManagement.Tests/SupportRequestsEndpointsTests.cs)
- [BE/tests/SportsCenterManagement.Tests/WeeklyQuotaTests.cs](../BE/tests/SportsCenterManagement.Tests/WeeklyQuotaTests.cs)
- [FE/FE_GUIDE_FOR_TEAM.md](../FE/FE_GUIDE_FOR_TEAM.md)
- [FE/src/api/axiosClient.js](../FE/src/api/axiosClient.js)
- [FE/src/api/classesApi.js](../FE/src/api/classesApi.js)
- [FE/src/api/coachApi.js](../FE/src/api/coachApi.js)
- [FE/src/api/frontDeskApi.js](../FE/src/api/frontDeskApi.js)
- [FE/src/api/mappers.js](../FE/src/api/mappers.js)
- [FE/src/api/paymentsApi.js](../FE/src/api/paymentsApi.js)
- [FE/src/api/plansApi.js](../FE/src/api/plansApi.js)
- [FE/src/api/reportsApi.js](../FE/src/api/reportsApi.js)
- [FE/src/api/usersApi.js](../FE/src/api/usersApi.js)
- [FE/src/components/payment/OnlineCheckoutModal.jsx](../FE/src/components/payment/OnlineCheckoutModal.jsx)
- [FE/src/components/payment/ProfilePayment.jsx](../FE/src/components/payment/ProfilePayment.jsx)
- [FE/src/contexts/DataContext.jsx](../FE/src/contexts/DataContext.jsx)
- [FE/src/pages/manager/ManagerAuditLogsPage.jsx](../FE/src/pages/manager/ManagerAuditLogsPage.jsx)
- [FE/src/pages/manager/ManagerDashboardPage.jsx](../FE/src/pages/manager/ManagerDashboardPage.jsx)
- [FE/src/pages/manager/ManagerPackagesPage.jsx](../FE/src/pages/manager/ManagerPackagesPage.jsx)
- [FE/src/pages/manager/ManagerUsersPage.jsx](../FE/src/pages/manager/ManagerUsersPage.jsx)
- [FE/src/pages/member/MemberAutoPlannerPage.jsx](../FE/src/pages/member/MemberAutoPlannerPage.jsx)
- [FE/src/pages/member/MemberHealthCalculatorPage.jsx](../FE/src/pages/member/MemberHealthCalculatorPage.jsx)
- [FE/src/pages/member/MemberNoticesPage.jsx](../FE/src/pages/member/MemberNoticesPage.jsx)
- [FE/src/pages/member/MemberPackagesPage.jsx](../FE/src/pages/member/MemberPackagesPage.jsx)
- [FE/src/pages/payment/PaymentTransactionsPage.jsx](../FE/src/pages/payment/PaymentTransactionsPage.jsx)
- [FE/src/pages/public/LandingPage.jsx](../FE/src/pages/public/LandingPage.jsx)
- [FE/src/pages/receptionist/ReceptionistMembersPage.jsx](../FE/src/pages/receptionist/ReceptionistMembersPage.jsx)
- [FE/src/utils/aiAssistantEngine.js](../FE/src/utils/aiAssistantEngine.js)
- [FE/src/utils/centreTime.js](../FE/src/utils/centreTime.js)
- [FE/src/utils/membership.js](../FE/src/utils/membership.js)
- [FE/src/utils/pagination.js](../FE/src/utils/pagination.js)
- [FE/src/utils/plan.js](../FE/src/utils/plan.js)
- [FE/tests/qaFix.test.js](../FE/tests/qaFix.test.js)
