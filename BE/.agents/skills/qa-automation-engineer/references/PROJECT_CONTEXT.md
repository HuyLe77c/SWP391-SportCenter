# Project Context — Sports Center Management

Đọc [QA project context](../../../qa-project-context.md) trước khi thực hiện tác vụ
QA. Đây là nguồn context chung cho cả Codex Testing Kit và thư viện QA đã có;
cập nhật file đó khi stack, môi trường hoặc lệnh test thay đổi.

- **Sản phẩm:** API quản lý trung tâm thể thao; tài khoản, hội viên, nhân viên/HLV,
  gói tập, lịch lớp, booking, PT, điểm danh, thanh toán tiền mặt và báo cáo.
- **Stack:** C# / .NET 10, ASP.NET Core Web API, EF Core 10, SQL Server, JWT.
- **API local:** `http://localhost:5184/api/v1`;
  Swagger UI: `http://localhost:5184/swagger` khi API đang chạy ở Development.
- **Automation hiện có:** xUnit, `WebApplicationFactory`, `HttpClient`, EF Core
  InMemory tại `tests/SportsCenterManagement.Tests`; tái sử dụng `TestApiFactory`.
- **Kiểm chứng:** `dotnet build SportsCenterManagement.sln`, sau đó
  `dotnet test SportsCenterManagement.sln --no-build`.
- **Frontend/mobile:** không nằm trong repository này; chỉ chọn UI/mobile stack
  khi tác vụ có project tương ứng.
- **Nghiệp vụ và dữ liệu:** xem `README.md`, context chung và tài liệu đầu vào của
  tác vụ; dùng dữ liệu giả có thể truy vết, kiểm tra phân quyền, idempotency,
  trạng thái gói tập, trùng lịch và ranh giới ngày UTC+7.

Ví dụ Java/TestNG/REST Assured trong kit là tài liệu tham khảo; automation cho
backend này dùng test project C# hiện có theo `AGENTS.md`.
