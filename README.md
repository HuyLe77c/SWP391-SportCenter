# SportHub · Sports Center Management System

**SportHub** là ứng dụng web quản lý trung tâm thể thao trong đồ án SWP391. Từ một lịch học, quản lý có thể phân công huấn luyện viên, hội viên đặt chỗ, lễ tân check-in và huấn luyện viên ghi nhận kết quả. Các khoản thu được đối chiếu qua biên nhận và báo cáo.

[Ứng dụng web](https://swp-391-sport-center.vercel.app) · [Hướng dẫn frontend](FE/README.md) · [Tài liệu API](BE/docs/api/README.md) · [Mã nguồn backend](BE/src/)

![Không gian tập luyện của SportHub](FE/public/images/hero-center.jpg)

## Chọn cách bắt đầu

| Mục tiêu | Điểm bắt đầu |
| --- | --- |
| Xem giao diện của bốn vai trò | [Chạy frontend với dữ liệu mẫu](FE/README.md#chạy-với-dữ-liệu-mẫu) |
| Phát triển và kiểm tra dữ liệu lưu trong SQL Server | [Chạy toàn bộ hệ thống](#chạy-toàn-bộ-hệ-thống) |
| Tìm một chức năng từ URL trên trình duyệt | [Bảng tra màn hình và mã nguồn](FE/README.md#tìm-mã-nguồn-theo-màn-hình) |
| Đọc hợp đồng API | [Controllers](BE/src/SportsCenterManagement.Api/Controllers/) và [bộ sưu tập Postman](BE/docs/api/SportsCenterManagement.postman_collection.json) |

## Chức năng theo vai trò

| Vai trò | Công việc chính |
| --- | --- |
| **Quản lý** · `CenterManager` | Quản lý nhân sự, phân quyền, gói tập, bộ môn, phòng và lịch lớp. Theo dõi doanh thu và lịch sử thao tác. |
| **Lễ tân** · `Receptionist` | Tạo hồ sơ, đăng ký hoặc gia hạn gói, thu tiền mặt, đặt từng buổi hoặc cả khóa hộ hội viên, check-in và xử lý hỗ trợ. |
| **Hội viên** · `Member` | Mua gói, đăng ký lớp, xem lịch cá nhân, mở thẻ QR, theo dõi kết quả tập luyện và hỏi trợ lý AI. |
| **Huấn luyện viên** · `Coach` | Xem lịch dạy và học viên phụ trách, điểm danh, lập kế hoạch, xem gợi ý bài tập và gửi nhận xét. |

## Kiến trúc

```mermaid
flowchart LR
    Browser["React + Vite"] -->|HTTPS / JSON| API["ASP.NET Core API"]
    API --> Services["Dịch vụ nghiệp vụ"]
    Services -->|EF Core| DB[("SQL Server")]
    Services --> AI["AI và email"]
    Services --> Payment["SePay"]
    Payment -->|Webhook| API
```

| Thư mục | Trách nhiệm |
| --- | --- |
| [FE/src](FE/src/) | Giao diện React, điều hướng, trạng thái dùng chung và API client. |
| [Api](BE/src/SportsCenterManagement.Api/) | Khởi động ứng dụng, xác thực, phân quyền, controller và phản hồi HTTP. |
| [Application](BE/src/SportsCenterManagement.Application/) | Khai báo interface, dữ liệu yêu cầu, kết quả và mã lỗi. |
| [Domain](BE/src/SportsCenterManagement.Domain/) | Thực thể nghiệp vụ và tên vai trò. |
| [Infrastructure](BE/src/SportsCenterManagement.Infrastructure/) | Thực thi quy tắc nghiệp vụ, truy cập dữ liệu, tác vụ nền và tích hợp dịch vụ ngoài. |
| [BE/tests](BE/tests/) · [FE/tests](FE/tests/) | Kiểm thử backend và các quy tắc xử lý trên trình duyệt. |

### Ví dụ từ thao tác đặt cả khóa

1. Lễ tân chọn hội viên và lớp trong [ReceptionistBookingPage.jsx](FE/src/pages/receptionist/ReceptionistBookingPage.jsx). Khi xác nhận, [classesApi.js](FE/src/api/classesApi.js) gửi `POST /api/v1/members/{memberId}/bookings/course/{classId}`.
2. [BookingsController](BE/src/SportsCenterManagement.Api/Controllers/BookingsController.cs) kiểm tra quyền tại quầy. Hội viên tự đăng ký qua `POST /api/v1/bookings/course/{classId}`.
3. [BookingService.Course.cs](BE/src/SportsCenterManagement.Infrastructure/Bookings/BookingService.Course.cs) bỏ qua các buổi đã đặt, kiểm tra hiệu lực gói, hạn mức từng tuần, trùng lịch và sức chứa. Nếu một buổi cần đặt không hợp lệ, hệ thống không thêm lượt nào trong yêu cầu đó.
4. Kết quả trả về số buổi mới đặt và số buổi đã có. Với sáu buổi sắp tới và hai chỗ đã xác nhận, một yêu cầu hợp lệ sẽ thêm bốn lượt đặt.

## Chạy toàn bộ hệ thống

Ví dụ dưới đây dùng **PowerShell trên Windows**, SQL Server cục bộ với Windows Authentication, Node.js 22 và npm. Cài .NET SDK theo [BE/global.json](BE/global.json) và công cụ `dotnet-ef` cùng phiên bản chính với EF Core 10.

```powershell
git clone --branch dev https://github.com/HuyLe77c/SWP391-SportCenter.git
cd SWP391-SportCenter
```

### 1. Chuẩn bị backend

Từ thư mục gốc, mở terminal thứ nhất. Chỉ dùng cơ sở dữ liệu phát triển riêng. Kiểm tra máy chủ đích trước khi áp dụng migration.

```powershell
cd BE
dotnet restore SportsCenterManagement.sln
dotnet ef --version
```

Nếu chưa có công cụ EF, chạy `dotnet tool install --global dotnet-ef --version 10.0.16`. Sau đó cấu hình lần đầu trong cùng terminal.

```powershell
$api = "src/SportsCenterManagement.Api"
$env:SPORTS_MIGRATION_SQL = "Server=localhost;Database=SportsCenterManagement;Integrated Security=True;TrustServerCertificate=True"
dotnet user-secrets set "ConnectionStrings:SportsCenterManagement" $env:SPORTS_MIGRATION_SQL --project $api

$key = New-Object byte[] 32
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($key)
dotnet user-secrets set "Jwt:SigningKey" ([Convert]::ToBase64String($key)) --project $api
dotnet user-secrets set "Seed:AdminEmail" "admin@example.test" --project $api
$password = Read-Host "Mật khẩu quản lý cho môi trường local" -AsSecureString
dotnet user-secrets set "Seed:AdminPassword" ([Net.NetworkCredential]::new("", $password).Password) --project $api

dotnet ef database update --project src/SportsCenterManagement.Infrastructure --startup-project $api
dotnet run --project $api --launch-profile http
```

- [DesignTimeDbContextFactory](BE/src/SportsCenterManagement.Infrastructure/Persistence/DesignTimeDbContextFactory.cs) đọc `SPORTS_MIGRATION_SQL` khi chạy migration. API đọc `ConnectionStrings:SportsCenterManagement`. Hai giá trị phải trỏ tới cùng cơ sở dữ liệu.
- Profile Development bật tạo tài khoản quản lý ban đầu. Chọn mật khẩu riêng có chữ hoa, chữ thường, số và ký tự đặc biệt. Đổi cấu hình seed không đặt lại mật khẩu tài khoản đã tồn tại.
- Mở [Swagger](http://localhost:5184/swagger) để kiểm tra API đã khởi động. Các lần chạy sau chỉ cần chạy lại lệnh `dotnet run` với đường dẫn project tương ứng.

### 2. Kết nối frontend

Mở terminal thứ hai tại thư mục gốc.

```powershell
cd FE
npm ci
```

Tạo hoặc cập nhật hai dòng sau trong `FE/.env.local`. Giữ nguyên các cấu hình khác nếu tệp đã tồn tại.

```dotenv
VITE_API_BASE_URL=http://localhost:5184/api/v1
VITE_USE_MOCK=false
```

Chạy `npm run dev`, mở [localhost:5173](http://localhost:5173) và đăng nhập bằng tài khoản quản lý vừa cấu hình. Để kiểm tra kết nối, mở Network trong trình duyệt và xác nhận yêu cầu đăng nhập đi tới API cục bộ.

### 3. Kiểm thử và build

Chạy từ thư mục gốc với các phụ thuộc đã cài.

```powershell
cd FE
node --test
npm run build
cd ../BE
dotnet test SportsCenterManagement.sln
```

Các kiểm thử tích hợp SQL có thể cần cấu hình riêng. Xem [mã kiểm thử backend](BE/tests/SportsCenterManagement.Tests/) trước khi chọn môi trường chạy.

## Triển khai và cấu hình

- [Workflow frontend](.github/workflows/deploy-fe-vercel.yml) theo dõi thay đổi trong `FE/**` trên nhánh `dev` và hỗ trợ chạy thủ công. Bản triển khai Vercel dùng API trên Render với dữ liệu thật khi đã cấu hình đủ GitHub Secrets.
- [Dockerfile backend](BE/Dockerfile) đóng gói API. Cấu hình kết nối SQL, khóa JWT và danh sách origin được phép tại môi trường chạy.
- Email, AI và SePay cần cấu hình dịch vụ tương ứng. Đối soát chuyển khoản dựa trên trạng thái thanh toán đã xác nhận. Việc hiện mã QR chưa chứng minh giao dịch thành công.
- Chỉ đặt thông tin công khai trong biến `VITE_*`. Giữ thông tin xác thực bên máy chủ và loại bỏ dữ liệu cá nhân khỏi ảnh chụp, log và ví dụ gửi lên GitHub.
