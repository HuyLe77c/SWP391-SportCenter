# Chạy SePay local

Không cần thuê VPS/server. Cấu hình hiện tại dùng MB, secret trong .NET user-secrets, database local và Cloudflare Quick Tunnel. Các file runtime riêng của máy nằm trong `%LOCALAPPDATA%\SportCenterSePay`; không chứa secret trong source dự án.

## Mở lại sau khi tắt máy

Mở PowerShell tại BE rồi chạy:

```powershell
powershell -File .\scripts\start-sepay-local.ps1
```

Script mở BE và đường chuyển tiếp chỉ dành cho webhook, sau đó in URL. Nếu URL khác URL đã lưu trên SePay, sửa mục URL trong webhook, giữ nguyên HMAC secret. Script không thay secret, không tự chuyển tiền, không migrate database, không sửa FE.

Kiểm tra tiến trình hiện tại mà không khởi động:

```powershell
powershell -File .\scripts\start-sepay-local.ps1 -StatusOnly
```

Máy phải bật, có mạng và không Sleep. Quick Tunnel không bảo đảm tên miền cố định hoặc uptime. Đây là cách chạy demo/local miễn phí ở phía hosting, không phải cam kết rằng ngân hàng hoặc gói SePay không thu phí. Muốn URL cố định cần tên miền/tunnel được cấu hình riêng; không bắt buộc cho demo hiện tại.

## Đối soát không cần FE

Trong Postman, đăng nhập bằng tài khoản CenterManager của bạn, lấy accessToken rồi gửi GET với Authorization Bearer token:

```text
http://localhost:5184/api/v1/payments/sepay-events?page=1&pageSize=20
```

Các kết quả cần chú ý:

| Disposition | Ý nghĩa / xử lý |
|---|---|
| Applied | Đã đối chiếu, ghi nhận payment và cấp gói |
| AmountMismatch | Thiếu/thừa tiền: so sánh với ngân hàng và quyết định xử lý thủ công |
| Unmatched | Sai/thiếu nội dung chuyển khoản: tìm giao dịch theo mã ngân hàng |
| WrongAccount | Không khớp ngân hàng/tài khoản nhận đã lưu ở checkout |
| LatePayment | Tiền chuyển ngoài thời hạn: kiểm tra thời gian giao dịch |
| OrderUnavailable / FulfillmentConflict | Tiền đã có sự kiện nhưng không thể cấp gói: kiểm tra đơn và hồ sơ hội viên |
| AlreadySettled | Đơn đã thanh toán; kiểm tra có khoản chuyển dư/lặp |
| IgnoredOutgoing | Tiền ra, không phải khoản thanh toán |

`payloadConflictCount > 0` nghĩa là cùng ID giao dịch nhưng nội dung khác; cần kiểm tra trong nhật ký SePay. HTTP 200 của webhook xác nhận đã nhận dữ liệu, không đồng nghĩa mọi event đều Applied. Request Gửi thử id=0 chỉ kiểm tra kết nối và không tạo event tài chính.

BE chưa có chức năng tự hoàn tiền hoặc nút xác nhận đối soát thủ công. Đối chiếu với ngân hàng/SePay trước khi quyết định xử lý tiền; không dùng Cash Confirmation để biến giao dịch online thành tiền mặt, không xóa event để xử lý lại. Không cần FE để xem API này.

Dừng tunnel/proxy được quản lý khi chuyển máy (giữ BE chạy):

```powershell
powershell -File .\scripts\start-sepay-local.ps1 -Stop
```
