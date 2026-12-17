# Quyết định nghiệp vụ

## Điểm danh và quyền vào trung tâm

Giữ check-in theo booking. [BE/README.md, dòng 503–511](../BE/README.md#check-in-membership-revalidation) yêu cầu xác thực lại đúng hợp đồng trên booking đã xác nhận. [Hướng dẫn FE, dòng 80](../FE/FE_GUIDE_FOR_TEAM.md#L80) mô tả rộng hơn là điểm danh khi đến trung tâm. Quy định API nêu cụ thể điều kiện cho luồng hiện có. Không diễn giải mô tả FE thành một cơ chế ra vào riêng khi chưa có quy tắc tương ứng.

| Nghiệp vụ | Cách xử lý |
|---|---|
| Vào trung tâm tập tự do | GymAccess cho biết quyền tập. Hệ thống hiện chưa có nhật ký ra vào riêng. Không tạo booking giả, không trừ lượt lớp hay PT và không tự đặt giới hạn một lần/ngày. |
| Lớp nhóm | Kiểm tra booking, thành viên, hiệu lực và quyền GroupClass đúng môn của chính hợp đồng đã đặt. Lượt đã được giữ khi đặt, không trừ lần hai khi điểm danh. |
| PT | Ghi nhận theo buổi huấn luyện và lịch sử PT riêng. |

[lifecycle.log](lifecycle.log) ghi nhận đặt lớp bằng gói gym bị từ chối 422 và check-in thiếu booking hợp lệ trả 404 CHECKIN_BOOKING_NOT_FOUND. Mã 404 này không có nghĩa là hội viên mất quyền tập gym. Nếu cần nhật ký ra vào độc lập, cần xác nhận nghiệp vụ đó riêng.

## Hạn hợp đồng

- Khi chỉ sửa hồ sơ, giữ nguyên Active, Suspended hoặc Scheduled. Expired và Cancelled thuộc lịch sử, kể cả khi mua lại cùng mã gói.
- Mua mới, mua lại hoặc nâng cấp tính từ lúc kích hoạt. Gia hạn sớm cùng gói còn hiệu lực nối từ hạn cũ. Gia hạn sau hạn tính từ kích hoạt mới. Nâng cấp so bậc do Manager đặt, thu đủ giá và bắt đầu kỳ mới.
- Cộng tháng/năm theo lịch vào thời điểm UTC như BE, sau đó hiển thị giờ Việt Nam (UTC+7). Kỳ cũ theo ngày giữ số ngày thực. Ngày dự kiến có thể lệch giờ nếu thanh toán muộn. Dữ liệu server là căn cứ cuối cùng.
- Lưu hồ sơ và xác nhận thu tiền là hai thao tác độc lập. Bỏ qua thanh toán vẫn giữ hồ sơ.

## Quyền lớp

| Dữ liệu GroupClass | Quy tắc |
|---|---|
| Chỉ value | Tổng lượt cả kỳ |
| Chỉ weeklyLimit | Tối đa mỗi tuần, từ thứ Hai đến Chủ nhật giờ Việt Nam |
| Cả hai | Phải còn cả hai hạn mức |
| isUnlimited | Không giới hạn lượt, vẫn cần hợp đồng hợp lệ |
| Chỉ GymAccess | Tập gym, không đặt lớp |
| Không có quyền lớp | Không đặt lớp, không tự suy ra quyền gym |

Gói đã mua lấy quyền tại thời điểm mua. Danh mục, kể cả trang giới thiệu, mô tả gói đang bán. Đổi tên, giá, bậc hoặc kỳ không ghi đè quyền. Sửa trần tuần giữ tổng lượt nếu có. Mã 99 trong form bỏ trần tuần, tổng kỳ vẫn áp dụng. Giá trị 0 là thao tác chuyển sang chỉ tập gym. Dữ liệu cũ có trần thực 99 không tự biến thành vô hạn khi chỉ xem.

Planner chỉ tư vấn. BookingService, MembershipUsage và luồng nâng cấp vẫn quyết định việc đặt, đổi lịch và kiểm tra quyền phía server. Không thay cơ chế khóa, lưu lượt hay chuyển booking khi nâng cấp.

## Thông báo đổi lịch

Theo [mục thông báo của BE](../BE/README.md#L393), NOTI-007 gửi cho người có booking xác nhận. Mỗi lần chuyển giờ thật là một sự kiện. Hai lần đổi giờ thành công phải có hai tin, còn yêu cầu bị từ chối hoặc phát lại cùng giờ không thêm tin. Không đổi khóa duy nhất của bảng thông báo. Tin mới dùng RelatedType = ChangeHistory và RelatedId = ChangeId, từ đó truy ngược tới buổi học. Nếu không ghi được audit thì vẫn thử gửi theo cơ chế tin lặp với mã liên quan trống. Không thay các tin đã lưu.
