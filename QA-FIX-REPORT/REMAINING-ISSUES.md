# Hạng mục còn lại và điều kiện phát hành

Đã xử lý 10/10 nhóm nguyên nhân trong [bảng lỗi](BUG-FIX-REPORT.md). Không còn lỗi tái hiện được trong 10 nhóm ở các ca đã chạy. Không dùng số 0 này để kết luận hệ thống hết lỗi.

## Giới hạn kiểm thử

Đã chạy 10/10 luồng trên môi trường tích hợp, 0 luồng hoàn toàn chưa chạy. E2E-04 đã kiểm tra ô lịch của Member và Coach trên Chrome. Không phải mọi bước của 10 luồng đều đã thao tác bằng chuột trên UI.

Bốn nhóm tích hợp chưa kiểm thử thực tế do giới hạn môi trường và phạm vi được phép gồm ngân hàng/SePay thật, gửi email thật, nhà cung cấp AI thật và triển khai/phục hồi dữ liệu Somee. Đã kiểm thử giả lập webhook và quyền API. Không có căn cứ khẳng định độ trễ hay cấu hình production.

Các biến thể chưa nghiệm thu đầy đủ gồm hủy modal ngay sau tạo hồ sơ mới trên cả hai vai trò, mất kết nối trước khi nhận header, double click trên mọi màn hình, hai nhân viên khác nhau xác nhận cùng nghiệp vụ, timeout thật, đổi kỳ liên tục trên mạng chậm, đăng xuất rồi đăng nhập lại từng vai trò, mọi kích thước màn hình, chuỗi tạm dừng và gia hạn kết hợp hạn mức tuần, các bộ lọc CSV kết hợp đồng thời. Không có số liệu hiệu năng cho hàng chục nghìn dòng.

## Rủi ro cần theo dõi

- Cao nếu triển khai lệch phiên bản. BE cũ có thể từ chối hoặc không hiểu gói chỉ có weeklyLimit. Triển khai đồng bộ và xác minh một gói mẫu trên staging. Không suy ngược hạn mức từ giá hoặc mô tả. Các gói lịch sử chỉ có value vẫn là hạn mức cả kỳ. Manager cần chọn lại chính sách cho các lần bán mới nếu muốn.
- Trung bình. Các danh sách phục vụ thống kê và lọc toàn tập vẫn tải nhiều trang. Tách dần sang tìm kiếm, đếm và xuất CSV phía server khi tải lớn. Nếu API cập nhật giữa các trang, tổng không đổi vẫn có thể che sự thay đổi thứ tự. Các bảng có cảnh báo cần tải lại trước khi đối soát.
- Trung bình. Khóa xác nhận theo phiên trình duyệt hỗ trợ gửi lại cùng yêu cầu. Mất phiên hoặc tạo yêu cầu khác có thể dẫn đến khóa mới. Kiểm tra lịch sử trước khi thu lại. Thông báo được gửi sau khi lưu phản hồi theo cơ chế sẵn có, không có hàng đợi bảo đảm phát lại khi dịch vụ lỗi.
- Cảnh báo build về kích thước chunk Ant Design. Chưa đo tải mạng chậm. Check-in gym tự do nằm ngoài quy định hiện hành. Nếu mở nghiệp vụ này cần quy định riêng về vào cổng, lượt và chống quét lặp.

**Khuyến nghị** Có thể demo trên DB QA với dữ liệu giả. Chưa nghiệm thu production. Trước khi triển khai cần kiểm tra backup/restore trên staging, rà soát gói lịch sử, xác nhận đồng bộ BE/FE và kiểm thử tải dữ liệu lớn trên staging. Không commit, push, đổi nhánh hoặc sửa DB nghiệp vụ.
