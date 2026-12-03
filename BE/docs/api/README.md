# Hợp đồng tích hợp frontend

API local: `http://localhost:5184/api/v1`, Swagger: `/swagger` trong Development.
`openapi.json` được xuất từ test chạy API thật; Postman được sinh từ snapshot này
bằng `python scripts/spec_audit/export_postman.py`. Import collection/environment
trong cùng thư mục, nhập tài khoản **dữ liệu giả** của môi trường test.

## Response và xử lý lỗi

Mặc định response thành công có `success`, `message`, `data`, `meta`, `errors`.
Danh sách phân trang trả mảng ở `data`, metadata `page/pageSize/totalCount/totalPages`.
HTTP204 không có body. Lỗi là ProblemDetails với `status`, `code`, `traceId`;
frontend xử lý theo `code`, không so sánh thông báo dịch.

Client cũ nhận DTO trực tiếp chỉ khi host bật `Api:LegacyResponses=true`.
Đây là chế độ tương thích được kiểm thử riêng; mặc định tắt. Khi đổi host sang
envelope, frontend chuyển token thành `response.data.accessToken` và danh sách
thành `response.data`/`response.meta`. Không tự bật legacy để bỏ qua lỗi contract.

## Xác thực và phân quyền

`POST /auth/login` dùng `login/password`; collection tự lấy accessToken và
refreshToken từ kết quả đăng nhập. Gửi `Authorization: Bearer <accessToken>`.
Refresh bằng `/auth/refresh`, logout thu hồi refresh token theo API. Không log,
lưu vào source hoặc gửi token qua query string.401 cần đăng nhập/làm mới token;
403 là thiếu quyền/phạm vi;409 là xung đột cần tải lại dữ liệu;422 là lỗi nghiệp vụ.
Không tự retry vô hạn giao dịch khi kết quả chưa xác định.

Manager quản trị; Receptionist hỗ trợ/thu tiền theo quyền; Coach chỉ xem/sửa
phân công; Member chỉ dữ liệu của mình. Quyền thực tế còn chịu module permission;
luôn lấy kết quả từ backend, không coi việc ẩn nút là kiểm soát quyền.

## Thời gian, tiền, retry

Thời điểm ISO8601UTC, hiển thị lịch theo Asia/Ho_Chi_Minh. Lọc ngày báo cáo theo
ngày trung tâm; lọc CreatedFrom/To là khoảng UTC từ bao gồm đến không bao gồm.
Tiền VND decimal, chỉ Payment Succeeded được tính tiền thu; giá0 hợp lệ nhưng
vẫn cần đúng luồng xác nhận. Không hoàn tiền theo quyết định người dùng03/12/2026.
Giải phóng lượt tập khi hủy hợp lệ là hoàn quyền lợi, không hoàn tiền.

Gửi `Idempotency-Key` cho các thao tác có hỗ trợ retry; giữ cùng key/payload
khi gửi lại cùng nghiệp vụ. User+endpoint+key là phạm vi; payload khác bị từ chối.
Completed hết24giờ có thể tái dùng key; Processing phải đối soát, không tự chạy lại.

## Chạy kiểm chứng

`dotnet build SportsCenterManagement.sln` và `dotnet test SportsCenterManagement.sln --no-build`.
SQL test cần Windows auth tới SQL Server local (hoặc `SPORTS_AUDIT_SQL`), quyền
tạo/drop database thử và backup/restore. Chỉ dùng tên DB do fixture tạo riêng.
EF migrations và backup không tự chạy khi API khởi động; xem `docs/database-lifecycle.md`.
Smoke: login→me→mua gói→Payment Pending→staff confirm→Membership→booking/PT→attendance→report;
test tự động kiểm tra cả quyền, số tiền, dữ liệu lưu và retry, không chỉ HTTP200.
