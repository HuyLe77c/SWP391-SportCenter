# Hướng dẫn nhanh cho Team FE & BE — SportHub (SWP391)

## 1. Cách chạy dự án Frontend trên máy
```bash
cd FE
npm install
npm run dev
```
Mở trình duyệt tại: `http://localhost:5173`

> **Mẹo test nhanh 4 vai trò (Mock Mode):**
> Khi `VITE_USE_MOCK=true` trong file `FE/.env`, trên thanh header có ô **"Đổi Role"** giúp chuyển tức thì giữa **Manager / Coach / Member / Receptionist** mà không cần đăng nhập lại.

---

## 2. Công nghệ đang sử dụng
- **React 18 + Vite 6 (JavaScript / JSX)**
- **Tailwind CSS** (layout, spacing, màu sắc) + **Ant Design v5 (`antd`)** (Table, Form, Modal, DatePicker, Tag...)
- **React Router v6** (phân quyền route theo 4 role)
- **Axios** (`src/api/axiosClient.js` tự động gắn JWT Bearer Token)
- **Recharts** (biểu đồ báo cáo) & **Lucide React** (icon)

---

## 3. Phân vùng code cho FE2 (để không bị Merge Conflict)
FE2 chỉ cần tạo & code trong các thư mục sau:
- `src/pages/public/` — Landing Page (mở rộng thêm nếu muốn)
- `src/pages/auth/` — Login, Register, Forgot Password
- `src/pages/profile/` — Hồ sơ cá nhân & Đổi mật khẩu
- `src/pages/member/packages/`, `src/pages/member/training/`, `src/pages/member/notices/`
- `src/pages/receptionist/` — Members, Check-in, Booking hộ, Support Requests

Sau khi tạo xong trang nào, import trang đó vào `src/routes/AppRoutes.jsx` thay cho `<ModulePlaceholder />` tương ứng.

> **Tái sử dụng Thanh toán Online cho trang `/member/packages`:**
> FE1 đã code sẵn component `src/components/payment/OnlineCheckoutModal.jsx`. Ở trang chọn gói của Member, khi bấm nút "Đăng ký / Gia hạn", FE2 chỉ cần mở `<OnlineCheckoutModal open={open} preselectedPackageId={pkg.id} onClose={...} />` là chạy trọn luồng VietQR / VNPay / MoMo / Thẻ và tự cộng hạn gói + xuất hóa đơn!

---

## 4. Quy ước API gửi 2 bạn Backend (.NET + SQL Server)
1. Bật **CORS** cho `http://localhost:5173`.
2. Chuẩn tên **4 Role** trong JWT/Login response: `Manager`, `Coach`, `Member`, `Receptionist`.
3. Format JSON khuyến nghị:
   ```json
   {
     "success": true,
     "message": "Thành công",
     "data": {}
   }
   ```
4. Khi BE xong endpoint, đổi `VITE_USE_MOCK=false` và điền đúng `VITE_API_BASE_URL` trong `FE/.env`.
