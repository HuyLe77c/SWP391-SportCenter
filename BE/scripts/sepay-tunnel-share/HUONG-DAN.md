# Mở HTTPS webhook SePay trên laptop mới

1. Giải nén cả thư mục. Máy cần Windows 64-bit và Python 3; khi cài Python từ python.org chọn **Add Python to PATH**.
2. Chạy BE từ thư mục BE bằng lệnh sau để không redirect webhook sang HTTPS local:
   `dotnet run --project src/SportsCenterManagement.Api --launch-profile http -- --HttpsRedirection:Enabled=false`
   BE nghe ở `http://localhost:5184`. BE phải có DB/schema SePay và cấu hình MB, JWT, **cùng HMAC secret** với webhook SePay. Source code không tự mang theo database/user-secrets từ laptop cũ.
3. Nhấn đúp **MO-TUNNEL.cmd**. Lần đầu tự tải cloudflared từ GitHub chính thức và kiểm tra chữ ký Cloudflare.
4. Chờ URL màu xanh. URL đã được copy vào clipboard.
5. SePay → Webhooks → **Sửa webhook hiện có** → URL → Ctrl+V → Lưu. Giữ **HMAC-SHA256 và secret cũ**.
6. Bấm **Gửi thử**, cần nhận HTTP 200 với `success:true`.
7. Giữ cửa sổ mở, BE chạy và laptop không Sleep. Nhấn Enter để dừng tunnel; BE không bị tắt.

Nếu BE dùng port khác, mở PowerShell trong thư mục này:

```powershell
powershell -NoProfile -File .\start-tunnel.ps1 -ApiPort 5184
```

Nếu Windows chặn script, đừng đổi policy toàn máy. Gửi nguyên thông báo lỗi cho người phụ trách BE để kiểm tra chính sách/script.

**Lưu ý:**

- Link có thể đổi mỗi lần chạy; cập nhật URL webhook khi đổi.
- Chỉ POST `/api/v1/webhooks/sepay` được chuyển tiếp. Các API khác không public qua tunnel này.
- Bộ file không chứa secret/ngân hàng; không tự sửa DB, FE hoặc cấu hình BE.
- 401: secret BE mới chưa khớp SePay. 502: BE chưa chạy. 503: kiểm tra SePay:Enabled/database.
- Chỉ dùng một BE/database Live tại một thời điểm. Khi chuyển laptop, tắt tunnel cũ và sửa URL webhook hiện có, không tạo webhook Live trùng lặp.
- Tunnel dành cho demo/local; không bảo đảm hostname cố định hay uptime. Phí ngân hàng/SePay phụ thuộc gói dịch vụ riêng.

Nguồn tải và lệnh tunnel: https://developers.cloudflare.com/tunnel/get-started/quick-tunnels/
