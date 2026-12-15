# Hướng dẫn Team FE & BE — SportHub Enterprise (SWP391)

Tài liệu này mô tả chính xác kiến trúc Frontend hiện tại trên nhánh `dev`, danh sách màn hình đã hoàn thiện (FE1 — 70%), các màn hình còn lại dành cho FE2 (30%), quy chuẩn UI/Dark Mode và quy ước API gửi 2 bạn Backend (`.NET` + `SQL Server`).

---

## 1. Cách cài đặt & chạy Frontend trên máy

```bash
git clone -b dev https://github.com/HuyLe77c/SWP391-SportCenter.git
cd SWP391-SportCenter/FE
npm install
npm run dev
```

Mở trình duyệt tại: `http://localhost:5173`

> **Các tiện ích có sẵn trong môi trường Mock (`VITE_USE_MOCK=true`):**
> - **Đổi nhanh 4 vai trò:** Dùng ô **"Vai trò:"** trên thanh Header (hoặc 4 nút đăng nhập nhanh ở `/login`) để chuyển tức thì giữa `Manager`, `Coach`, `Member`, `Receptionist`.
> - **Bật / Tắt Dark Mode:** Bấm biểu tượng **Mặt trăng / Mặt trời** trên thanh Header (lưu tự động trên `localStorage`).
> - **Khôi phục dữ liệu mẫu:** Nếu test thêm/sửa/xóa nhiều muốn quay về dữ liệu gốc ban đầu, bấm nút **"Khôi phục dữ liệu mẫu"** ở góc dưới Sidebar.

---

## 2. Công nghệ & Quy chuẩn Code dùng chung

- **Core:** React 18 + Vite 6 (JavaScript / JSX), alias `@/` trỏ vào `FE/src/`.
- **UI & Styling:** Tailwind CSS v3 (`darkMode: 'class'`) + Ant Design v5 (`antd`, locale `vi_VN`, hỗ trợ tự động `darkAlgorithm`) + `lucide-react` (icon).
- **Font & Design System:** Phong cách **Enterprise (Obsidian `#111827` & Pine `#0F766E`)**, font **Be Vietnam Pro** & **JetBrains Mono**, chế độ Sáng (`#F6F7F9`) & Dark Mode Obsidian (`#0A0C10` / `#11141B`).
- **Tiện ích có sẵn (FE2 nên tái sử dụng để đồng bộ 100%):**
  - `src/utils/notify.js` → Dùng `notify.success(...)`, `notify.error(...)`, `notify.warning(...)`, `notify.info(...)` **thay cho `message.*` tĩnh của AntD** để giữ sạch 0 warning console.
  - `src/utils/format.js` → `formatVND(amount)`, `formatDate(dateStr)`, `exportToCsv(filename, headers, rows)`.
  - `src/components/common/PageHeader.jsx` & `StatCard.jsx` → Header & thẻ KPI chuẩn Enterprise (đã hỗ trợ sẵn Light/Dark Mode).
  - `src/contexts/DataContext.jsx` (`useData()`) → Kho dữ liệu mẫu tương tác đồng bộ chéo cả 4 role (lưu `localStorage`).
  - `src/contexts/AuthContext.jsx` (`useAuth()`) → Lấy `user`, `role`, `isAuthenticated`, `login`, `logout`.
  - `src/contexts/ThemeContext.jsx` (`useTheme()`) → Lấy `isDark`, `toggleTheme`.
  - `src/hooks/usePermission.js` (`usePermission()`) → Kiểm tra quyền động `can(moduleKey, action)` theo cấu hình Manager đặt ở `/manager/roles`.
  - `src/components/payment/OnlineCheckoutModal.jsx` → Modal thanh toán trực tuyến 2 bước (**VietQR / VNPay / MoMo / Thẻ**), tự động gia hạn gói + cộng doanh thu + xuất hóa đơn PDF.

---

## 3. Hiện trạng phân công màn hình (FE1 70% — FE2 30%)

### A. Đã hoàn thiện 100% & kiểm thử PASS (FE1 — 18 màn hình/luồng)

| Vai trò / Khu vực | Đường dẫn (Route) | File hiện tại | Trạng thái |
| :--- | :--- | :--- | :---: |
| **Public & Auth** | `/`, `/login`, `/403`, `/404` | `pages/public/LandingPage.jsx`, `pages/auth/LoginPage.jsx`, `pages/public/ErrorPages.jsx` | Xong |
| **Center Manager** | `/manager/dashboard` | `pages/manager/ManagerDashboardPage.jsx` *(4 KPI + 4 biểu đồ + lọc ngày + Xuất CSV)* | Xong |
| **Center Manager** | `/manager/users` | `pages/manager/ManagerUsersPage.jsx` *(CRUD Member/Coach/Staff + Khóa/Mở + Drawer)* | Xong |
| **Center Manager** | `/manager/packages` | `pages/manager/ManagerPackagesPage.jsx` *(CRUD gói tập + Thẻ/Bảng + Bật/Tắt)* | Xong |
| **Center Manager** | `/manager/classes` | `pages/manager/ManagerClassesPage.jsx` *(Lớp + Lịch tuần + Bộ môn + Phòng + Chống trùng lịch HLV/Phòng)* | Xong |
| **Center Manager** | `/manager/roles` | `pages/manager/ManagerRolesPage.jsx` *(Ma trận phân quyền sống ảnh hưởng trực tiếp Sidebar)* | Xong |
| **Center Manager** | `/manager/audit-logs` | `pages/manager/ManagerAuditLogsPage.jsx` *(Nhật ký thao tác + Lọc ngày/phân hệ + CSV)* | Xong |
| **Coach** | `/coach/schedule` | `pages/coach/CoachSchedulePage.jsx` *(Lịch dạy tuần + Drawer DS học viên)* | Xong |
| **Coach** | `/coach/students` | `pages/coach/CoachStudentsPage.jsx` *(Hồ sơ & mục tiêu + Gửi thông báo / Bài tập về nhà)* | Xong |
| **Coach** | `/coach/plans` | `pages/coach/CoachPlansPage.jsx` *(CRUD kế hoạch tập cá nhân / cả lớp)* | Xong |
| **Coach** | `/coach/attendance` | `pages/coach/CoachAttendancePage.jsx` *(Điểm danh buổi tập + Lịch sử điểm danh)* | Xong |
| **Coach** | `/coach/results` | `pages/coach/CoachResultsPage.jsx` *(Ghi nhận kết quả, đánh giá tiến độ & nhận xét)* | Xong |
| **Coach (AI)** | `/coach/ai-recommend` | `pages/coach/CoachAiRecommendPage.jsx` *(Flow 5 — AI gợi ý bài tập + 1-click áp dụng vào Plan)* | Xong |
| **Member** | `/member/schedule` | `pages/member/MemberSchedulePage.jsx` *(Lịch tập 7 ngày + Modal hồ sơ HLV)* | Xong |
| **Member** | `/member/classes` | `pages/member/MemberClassesPage.jsx` *(Tìm lớp + Đăng ký/Hủy lớp + Check hạn gói/trùng giờ)* | Xong |
| **Member (AI)** | `/member/ai-assistant` | `pages/member/MemberAiAssistantPage.jsx` *(Flow 6 — Chatbot AI đọc dữ liệu lịch/gói/kế hoạch thật)* | Xong |
| **Chung (3 role)** | `/payment/transactions` | `pages/payment/PaymentTransactionsPage.jsx` *(Thu tiền tại quầy + Member thanh toán Online + In PDF hóa đơn)* | Xong |

---

### B. Phần việc dành cho FE2 (đang để `<ModulePlaceholder />` rõ checklist)

Để tránh Merge Conflict, FE2 tạo file mới trong đúng thư mục bên dưới rồi thay vào `<ModulePlaceholder />` trong `src/routes/AppRoutes.jsx`:

| # | Route | Thư mục / File gợi ý cho FE2 | Yêu cầu cần hoàn thiện |
| :-: | :--- | :--- | :--- |
| **1** | `/register`, `/forgot-password` | `src/pages/auth/RegisterPage.jsx`, `ForgotPasswordPage.jsx` | Đăng ký tài khoản Member mới & Quên mật khẩu (gắn link từ `LoginPage.jsx`). |
| **2** | `/profile` | `src/pages/profile/ProfilePage.jsx` | Xem/cập nhật họ tên, SĐT, mục tiêu tập luyện & Đổi mật khẩu (dùng chung 4 role). |
| **3** | `/member/packages` | `src/pages/member/MemberPackagesPage.jsx` | Xem gói đang dùng, so sánh các gói tập & bấm đăng ký/gia hạn (**tái sử dụng `<OnlineCheckoutModal />`** của FE1!). |
| **4** | `/member/training` | `src/pages/member/MemberTrainingPage.jsx` | Xem kế hoạch tập luyện, lịch sử điểm danh, kết quả buổi tập & nhận xét từ HLV (đọc sẵn từ `useData()`). |
| **5** | `/member/notices` | `src/pages/member/MemberNoticesPage.jsx` | Trang danh sách thông báo đầy đủ, lọc theo loại & đánh dấu đã đọc (chuông trên Header đã chạy sẵn). |
| **6** | `/receptionist/members` | `src/pages/receptionist/ReceptionistMembersPage.jsx` | Tìm kiếm & xem chi tiết thành viên, kiểm tra hạn gói, đăng ký mới & gia hạn gói tại quầy. |
| **7** | `/receptionist/checkin` | `src/pages/receptionist/ReceptionistCheckinPage.jsx` | Điểm danh (Check-in) thành viên khi đến trung tâm, cảnh báo đỏ nếu gói đã hết hạn + danh sách đã check-in hôm nay. |
| **8** | `/receptionist/booking` | `src/pages/receptionist/ReceptionistBookingPage.jsx` | Chọn thành viên và hỗ trợ đăng ký lớp / hủy lớp hộ tại quầy (dùng lại `bookClass` / `cancelBooking` trong `useData()`). |
| **9** | `/receptionist/support` | `src/pages/receptionist/ReceptionistSupportPage.jsx` | Tiếp nhận, phân loại và cập nhật trạng thái phiếu yêu cầu hỗ trợ từ thành viên. |

> **Lưu ý về Dark Mode khi FE2 code trang mới:**
> Chỉ cần dùng các component chuẩn của Ant Design (`<Card>`, `<Table>`, `<Form>`, `<Modal>`, `<Drawer>`) và `<PageHeader />` thì **Dark Mode tự hoạt động sẵn**. Với các khối Tailwind tự viết, thêm class `dark:` (hoặc dùng `bg-white`, `bg-slate-50`, `text-slate-900`, `border-slate-200` vì `src/index.css` đã cấu hình tự chuyển màu tối trong `.workspace-content`).

---

## 4. Quy ước API gửi 2 bạn Backend (.NET Web API + SQL Server)

1. **Bật CORS** cho origin `http://localhost:5173`.
2. **JWT Auth & 4 Role Claims:** Trả về tên role khớp chính xác 1 trong 4 chuỗi: `Manager`, `Coach`, `Member`, `Receptionist`.
   - `axiosClient.js` tự động đính kèm header `Authorization: Bearer <token>` và tự chuyển về `/login` khi gặp HTTP `401`.
3. **Chuẩn JSON response khuyến nghị:**
   ```json
   {
     "success": true,
     "message": "Thành công",
     "data": {}
   }
   ```
4. **Các nhóm Endpoint ưu tiên theo thứ tự tích hợp:**
   - *Đợt 1 (Flow 1 & 2 — Required):* `/api/auth/*`, `/api/users/*`, `/api/packages/*`, `/api/roles/*`, `/api/audit-logs`, `/api/sports/*`, `/api/rooms/*`, `/api/classes/*`, `/api/bookings/*`.
   - *Đợt 2 (Flow 3 — Required):* `/api/transactions/*`, `/api/reports/*`, `/api/notifications/*`, `/api/support-requests/*`.
   - *Đợt 3 (Flow 4, 5, 6 — Optional):* `/api/attendance/*`, `/api/workout-plans/*`, `/api/training-results/*`, `/api/ai/workout-recommendation`, `/api/ai/assistant`.
5. **Chuyển từ Mock sang API thật:** Tạo file `FE/.env` (copy từ `FE/.env.example`), đặt:
   ```env
   VITE_API_BASE_URL=https://localhost:7001/api
   VITE_USE_MOCK=false
   ```

---

## 5. Quy trình Git cho Team

- Luôn làm việc trên nhánh riêng tách từ `dev` (VD: `git checkout -b fe/member2/receptionist-desk`).
- Trước khi bắt đầu code mỗi ngày, chạy `git pull origin dev`.
- Sau khi làm xong 1 màn hình và chạy thử `npm run build` không lỗi, tạo Pull Request merge vào `dev`.
- Chỉ merge `dev` → `main` khi cả team đã test ổn định.

## Gói tập, thanh toán và dữ liệu phân trang

Trong FE, dùng `npm ci`, `node --test tests/*.test.js` và `npm run build`. Chạy QA tích hợp với VITE_USE_MOCK=false và VITE_API_BASE_URL trỏ đến API QA riêng. Cập nhật BE trước FE để máy chủ hiểu weeklyLimit. Khi sửa hồ sơ, chỉ gửi dữ liệu hồ sơ. Thu tiền là thao tác riêng có số thực nhận và khóa chống gửi trùng. Khi chưa biết kết quả, đối chiếu lịch sử và dùng lại khóa cũ.

Giữ durationValue và durationUnit khi tính hạn. Mốc hết hiệu lực chính thức lấy từ endAt. Hạn mức tuần và tổng lượt cả kỳ là hai quyền độc lập. Những màn hình cần danh sách đầy đủ phải kiểm tra metadata phân trang, lỗi giữa chừng không được coi là danh sách rỗng. Truyền page rõ ràng khi chỉ cần một trang.
