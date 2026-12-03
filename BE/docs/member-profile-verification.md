# Xác minh thay đổi hồ sơ Member

Người dùng chốt03/12/2026: Member tự xác nhận bằng mã gửi tới email tài khoản đã
được xác minh. Quy trình này bao gồm FullName, DateOfBirth, Email liên hệ và PhoneNumber
ở hồ sơ Member. Email đăng nhập Identity vẫn là email tài khoản đã xác minh;
đổi email liên hệ không đổi danh tính đăng nhập hay tự xác minh hộp thư mới.

`POST /api/v1/members/me/profile-change/request` nhận các trường cần đổi. Backend
lấy User/Member từ Claims, yêu cầu tài khoản và Member Active, kiểm tra dữ liệu
và trùng định danh; gửi mã6chữ số đến email tài khoản hiện tại. Không trả mã qua API.
`POST /api/v1/members/me/profile-change/confirm` với `{code}` áp dụng đúng dữ liệu
đã yêu cầu, ghi audit và xóa mã trong cùng SaveChanges. Không cho chọn MemberId.

Mã được hash gắn User+nonce, TTL10phút, tối đa5lần sai, gửi lại thay mã cũ.
Có rate limit tại HTTP. Khi tài khoản/email xác minh đổi, mã cũ mất hiệu lực.
Dữ liệu được validate lại lúc confirm để phát hiện xung đột phát sinh sau request.
Toàn bộ thay đổi profile/audit/single-use được ghi nguyên tử trên SQL Server.

Test expiry/attempts cố tình tăng rate-limit của test host để xác minh lockout
nghiệp vụ độc lập; không giảm rate-limit của môi trường thật để test xanh.
