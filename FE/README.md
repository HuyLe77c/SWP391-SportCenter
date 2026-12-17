# SportHub Frontend

Giao diện web cho quản lý trung tâm, lễ tân, huấn luyện viên và hội viên. Ứng dụng dùng **React 18**, **Vite 6**, **React Router 6** và **Ant Design 5**. Tailwind CSS phụ trách bố cục, Axios giao tiếp với API và Recharts hiển thị báo cáo.

[Trang dự án](../README.md) · [Ứng dụng web](https://swp-391-sport-center.vercel.app) · [Cấu hình mẫu](.env.example) · [Danh sách route](src/routes/AppRoutes.jsx)

## Chạy với dữ liệu mẫu

Dùng Node.js 22 và npm để đồng nhất với [workflow triển khai](../.github/workflows/deploy-fe-vercel.yml). Từ thư mục gốc của repo, chạy các lệnh sau trong PowerShell.

```powershell
cd FE
npm ci
if (!(Test-Path .env.local)) { Copy-Item .env.example .env.local }
npm run dev
```

Mở [trang đăng nhập](http://localhost:5173/login). Nếu đã có `.env.local`, kiểm tra `VITE_USE_MOCK=true` rồi khởi động lại Vite. Chọn một email dưới đây và nhập một chuỗi bất kỳ vào ô mật khẩu theo cơ chế đăng nhập mẫu của [AuthContext](src/contexts/AuthContext.jsx).

| Vai trò | Email chỉ dùng với mock | Trang để khám phá |
| --- | --- | --- |
| Quản lý | `manager@sporthub.vn` | `/manager/dashboard` |
| Lễ tân | `reception@sporthub.vn` | `/receptionist/booking` |
| Huấn luyện viên | `coach@sporthub.vn` | `/coach/schedule` |
| Hội viên | `member@sporthub.vn` | `/member/classes` |

Dữ liệu mẫu nằm trong [mockData.js](src/mocks/mockData.js). Dùng chế độ này để xem giao diện và thử chuyển vai trò. Muốn kiểm tra quyền truy cập, giao dịch, hạn mức hoặc dữ liệu giữa các tài khoản, hãy kết nối backend.

## Kết nối API thật

Khởi động backend theo [hướng dẫn tại thư mục gốc](../README.md#chạy-toàn-bộ-hệ-thống). Trong `FE/.env.local`, đặt hai giá trị sau.

```dotenv
VITE_API_BASE_URL=http://localhost:5184/api/v1
VITE_USE_MOCK=false
```

1. Dừng và chạy lại `npm run dev`. Đăng nhập bằng tài khoản đã tạo trên API.
2. Trong **DevTools → Network**, kiểm tra yêu cầu `POST /api/v1/auth/login` đi tới đúng máy chủ.
3. Mở một trang có dữ liệu theo vai trò. Tải lại trang để kiểm tra phiên đăng nhập và dữ liệu trả về.

| Biến | Cách ứng dụng đọc cấu hình |
| --- | --- |
| `VITE_API_BASE_URL` | Mặc định là `http://localhost:5184/api/v1`. Giữ tiền tố `/api/v1` khi thay máy chủ. |
| `VITE_USE_MOCK` | Chỉ chuỗi `true` bật mock. [Tệp mẫu](.env.example) bật sẵn, còn [env.js](src/config/env.js) mặc định dùng API khi biến này chưa được đặt. |

> Vite đưa các biến `VITE_*` vào mã gửi tới trình duyệt. Khóa JWT, thông tin SQL, khóa AI và bí mật webhook chỉ được cấu hình ở backend.

## Tìm mã nguồn theo màn hình

Đọc URL, tìm `path` trong [AppRoutes.jsx](src/routes/AppRoutes.jsx), sau đó mở component tương ứng. Tìm nhãn nút hoặc sự kiện `onClick`, `onOk`, `onFinish` để phân biệt bước mở biểu mẫu và bước gửi dữ liệu.

| URL | Màn hình | Hàm hoặc thành phần liên quan |
| --- | --- | --- |
| `/login` | [Đăng nhập](src/pages/auth/LoginPage.jsx) | [AuthContext](src/contexts/AuthContext.jsx) |
| `/manager/classes` | [Lớp học và phân công HLV](src/pages/manager/ManagerClassesPage.jsx) | `handleSaveClass`, `handleSaveRoom` |
| `/manager/dashboard` | [Tổng quan và báo cáo](src/pages/manager/ManagerDashboardPage.jsx) | [reportsApi](src/api/reportsApi.js) |
| `/receptionist/members` | [Đăng ký gói tại quầy](src/pages/receptionist/ReceptionistMembersPage.jsx) | `handleRenewSubmit` |
| `/receptionist/booking` | [Đặt và hủy hộ](src/pages/receptionist/ReceptionistBookingPage.jsx) | `handleBookForMember`, `handleBookCourse` |
| `/receptionist/checkin` | [Điểm danh tại quầy](src/pages/receptionist/ReceptionistCheckinPage.jsx) | [Quét QR](src/components/receptionist/QrCheckinScannerModal.jsx) |
| `/member/classes` | [Đăng ký lớp](src/pages/member/MemberClassesPage.jsx) | [Chế độ đăng ký](src/utils/registrationType.js) |
| `/member/schedule` | [Lịch tập cá nhân](src/pages/member/MemberSchedulePage.jsx) | [Thẻ QR](src/components/member/MemberQrPassModal.jsx) |
| `/member/packages` | [Gói thành viên](src/pages/member/MemberPackagesPage.jsx) | [Thanh toán trực tuyến](src/components/payment/OnlineCheckoutModal.jsx) |
| `/member/ai-assistant` | [Trợ lý hội viên](src/pages/member/MemberAiAssistantPage.jsx) | [aiApi](src/api/aiApi.js) |
| `/coach/attendance` | [Điểm danh lớp](src/pages/coach/CoachAttendancePage.jsx) | `handleSaveAttendance`, `handleLockAttendance` |
| `/coach/ai-recommend` | [Gợi ý bài tập](src/pages/coach/CoachAiRecommendPage.jsx) | `handleGenerate`, `handleApplyToPlan` |
| `/payment/transactions` | [Giao dịch](src/pages/payment/PaymentTransactionsPage.jsx) | [Biên nhận](src/components/payment/PaymentReceipt.jsx) |

## Cách dữ liệu đi qua ứng dụng

- [main.jsx](src/main.jsx) gắn React vào trang. [App.jsx](src/App.jsx) khởi tạo giao diện, phiên đăng nhập, dữ liệu và bộ định tuyến.
- [MainLayout](src/layouts/MainLayout.jsx) dựng menu từ [roles.js](src/constants/roles.js). [ProtectedRoute](src/components/common/ProtectedRoute.jsx) kiểm tra quyền mở màn hình. API tiếp tục kiểm tra quyền thao tác trên từng bản ghi.
- [DataContext](src/contexts/DataContext.jsx) chia sẻ dữ liệu giữa các trang và tải lại phần liên quan sau thao tác. Một số trang, như báo cáo, gọi trực tiếp module trong [src/api](src/api/).
- [axiosClient.js](src/api/axiosClient.js) xử lý địa chỉ API, token và phản hồi. [mappers.js](src/api/mappers.js) chuyển dữ liệu API sang cấu trúc dùng cho giao diện.
- [components](src/components/) chứa phần giao diện dùng lại, [hooks](src/hooks/) chứa logic React dùng chung và [utils](src/utils/) chứa hàm xử lý lịch, gói, định dạng và phân trang. Bí danh `@/` trỏ đến `src/` theo [vite.config.js](vite.config.js).

### Ví dụ kiểm tra đăng ký lớp

Trong [classesApi.js](src/api/classesApi.js), phân biệt ba loại mã trước khi gửi yêu cầu.

| Thao tác | Mã cần dùng | Kết quả cần đối chiếu |
| --- | --- | --- |
| Đặt một buổi | `sessionId` | Một lượt đặt cho ngày giờ đã chọn. |
| Đặt cả khóa | `classId` và thêm `memberId` khi đặt hộ | Số lượt mới `createdCount` và số lượt đã có `alreadyBookedCount`. |
| Hủy một lượt | `bookingId` | Chỉ lượt được chọn thay đổi trạng thái. |

[Trang xếp lịch tuần](src/pages/member/MemberAutoPlannerPage.jsx) gửi từng yêu cầu đặt buổi riêng. Nếu một buổi hết chỗ, hãy kiểm tra kết quả từng lượt. Đăng ký cả khóa gửi một yêu cầu chung để backend kiểm tra tất cả buổi còn thiếu.

## Lệnh phát triển

Chạy trong thư mục `FE/`. Các script npm được khai báo tại [package.json](package.json). Bộ kiểm thử dùng trình chạy tích hợp của Node.js.

| Lệnh | Mục đích |
| --- | --- |
| `npm ci` | Cài phiên bản phụ thuộc đã khóa trong `package-lock.json`. |
| `npm run dev` | Chạy Vite, mặc định ở cổng 5173. |
| `node --test` | Chạy bộ kiểm thử trong [tests](tests/). |
| `node --test tests/registrationType.test.js tests/frontDeskSchedule.test.js` | Kiểm tra riêng chế độ đăng ký và lịch tại quầy. |
| `npm run build` | Tạo bản triển khai trong `dist/`. |
| `npm run preview` | Xem trước bản build vừa tạo. |

## Xử lý sự cố thường gặp

| Hiện tượng | Cách kiểm tra |
| --- | --- |
| Đăng nhập vẫn dùng dữ liệu mẫu | Kiểm tra `.env.local`, biến môi trường của terminal và khởi động lại Vite. Đăng xuất phiên cũ trước khi đổi chế độ. |
| API trả 404 | Kiểm tra `VITE_API_BASE_URL` có đúng một lần `/api/v1`. Đối chiếu URL thực tế trong Network với controller. |
| Trình duyệt chặn CORS | So sánh origin đang mở với `Cors:AllowedOrigins` của backend. Kiểm tra cổng Vite thực tế nếu 5173 đã được sử dụng. |
| Tải lại URL con bị lỗi trên hosting | Kiểm tra cấu hình đưa route của ứng dụng về `index.html` trong [vercel.json](vercel.json). |
| QR đã hiện nhưng gói chưa kích hoạt | Kiểm tra trạng thái từ API và [useTransferStatus.js](src/components/payment/useTransferStatus.js). Chỉ xác nhận đã thu tiền sau khi backend ghi nhận thành công. |
