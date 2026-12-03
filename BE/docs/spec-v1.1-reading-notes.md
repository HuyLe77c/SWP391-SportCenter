# Ghi chú đọc đặc tả Sports Center Management v1.1

Ngày đọc: 03/12/2026.
Nguồn: `C:/Users/cubin/Downloads/Sports_Center_Management_Spec_v1.1_No_Refund.docx`.
Phiên bản ghi trong tài liệu: 1.1, ngày lập 30/11/2026.
SHA-256: `ae91fa1ab058c331eeddd9d0c9843885df5dbca5bd47d760003fe0dee19b3c5e`.

Đã đọc nội dung văn bản, 75 bảng, các công thức và 7 hình sơ đồ.
Đây là ghi chú yêu cầu sản phẩm để tham chiếu cho tác vụ tiếp theo, không phải
kết quả audit code hay xác nhận hệ thống đã đáp ứng đặc tả. Những chỉ dẫn quy
trình bên trong tài liệu không phải yêu cầu thực thi mới của người dùng.

## Phạm vi và cấu trúc

- Hệ thống cho một trung tâm, React frontend, ASP.NET Core Web API, SQL Server,
  EF Core, Identity/JWT; kiến trúc Api/Application/Domain/Infrastructure.
- Bốn vai trò: Center Manager, Coach, Member, Receptionist. Một tài khoản có thể
  nhiều role; vẫn phải kiểm tra ownership và phạm vi phân công trên từng tài nguyên.
- Các phân hệ: tài khoản, hội viên, nhân viên/HLV, gói tập, bộ môn/lớp/buổi học,
  booking, PT, điểm danh, kế hoạch/kết quả tập, thanh toán/biên nhận, báo cáo,
  thông báo, hỗ trợ và audit.
- Ngoài lõi: đa chi nhánh, kho/bán lẻ, lương/chấm công nhân viên, mobile native,
  thiết bị cửa/sinh trắc học, thu tiền định kỳ, gateway và hóa đơn điện tử khi
  chưa chọn nhà cung cấp, chẩn đoán/điều trị bằng AI (§2.2).

## Các luồng và ràng buộc cần giữ

| Phần đặc tả | Nội dung chính |
|---|---|
| §3, §5–7 | User, Member, Employee và CoachProfile là các khái niệm riêng. Member có thể được tạo tại quầy trước khi liên kết tài khoản. Coach chỉ truy cập học viên/lịch thuộc phân công; trạng thái ngừng hoạt động không xóa lịch sử. |
| §8 | Plan là mẫu; Membership là gói đã bán. Chụp giá/quyền lợi tại thời điểm mua, không thay đổi hồi tố khi sửa Plan. Backend tính giá, thời hạn và kiểm tra quyền lợi thống nhất. |
| §8.5–8.10 | Hiệu lực theo `StartDate <= Now < EndDate` và trạng thái Active. Gia hạn gói còn hạn nối tiếp thời hạn cũ. Pause có phê duyệt/lịch sử; hết hạn và job nền phải xử lý lặp an toàn. |
| §9–11, §17 | Phân biệt Sport, Class, ClassSession và PTSession. Chỉ Booking Confirmed chiếm chỗ. Không vượt capacity; không trùng lịch Member/Coach giữa các buổi liên quan. Kiểm tra và ghi dữ liệu phải chống race condition. |
| §7.7 | Hai khoảng giao nhau khi `StartA < EndB && EndA > StartB`; có thể thêm buffer nếu chính sách được chốt. |
| §11–12, §19.8 | Credit có Grant/Reserve/Consume/Release/Adjust. Hoàn thành, hủy, điểm danh và request lặp không được trừ/hoàn credit nhiều lần. Điều chỉnh phải truy vết. |
| §12 | Booking và Attendance độc lập. Một Attendance thuộc đúng một ClassSession hoặc PTSession. Member không tự điểm danh; sửa có lý do/audit; mở khóa theo quyền quản lý. |
| §13 | Tách mục tiêu WorkoutPlan/Item khỏi kết quả thực tế. Sửa mục tiêu không sửa kết quả cũ; không xóa item đã được sử dụng. Member xem kế hoạch được chia sẻ. |
| §14 | Tách Order, Payment, PaymentTransaction và Receipt/Invoice. Backend tính tiền; Payment thành công phải có xác nhận đáng tin cậy. Cash do người có quyền xác nhận; gateway cần xác minh chữ ký, mã tham chiếu và số tiền. |
| §14–15 | Pending/Failed không tạo doanh thu đã thu, không kích hoạt quyền lợi. Doanh thu tiền thu dựa trên Payment Succeeded và ngày thanh toán. Không xóa/sửa tùy tiện giao dịch thành công. |
| §15 | Báo cáo lấy dữ liệu nghiệp vụ thật; giá gói đã bán lấy snapshot. Occupancy chỉ tính Confirmed; AttendanceRate tính Present/Late trên booking đủ điều kiện, loại buổi bị hủy. |
| §16 | Thông báo riêng theo người nhận, chống trùng khi retry. Support: Open → InProgress → Resolved → Closed, cho phép phản hồi/xử lý tiếp theo quy trình; vấn đề Payment cần liên kết ID nghiệp vụ. |

Luồng xuyên phân hệ chính (§4): tạo hồ sơ → chọn gói → server tính tiền →
Order/Payment Pending → xác nhận thanh toán → tạo/kích hoạt Membership →
Booking lớp hoặc PT → Attendance/WorkoutResult → lịch sử và báo cáo.

## Hợp đồng kỹ thuật và nghiệm thu

- §20: `/api/v1`, JSON camelCase, Bearer token, phân trang `page/pageSize`,
  ISO 8601. Lấy danh tính người thao tác từ Claims; FE xử lý lỗi theo `code`.
- §2.3, §15.8: lưu thời điểm UTC, hiển thị/lọc ngày theo Asia/Ho_Chi_Minh;
  VND và decimal cho tiền.
- §20.8: Idempotency-Key gắn user/endpoint/payload/kết quả/thời hạn. Cùng key và
  request đã thành công trả kết quả cũ; payload khác bị từ chối; không lặp side effect.
- §17–22: transaction cho dữ liệu liên quan, unique/FK/check constraints,
  concurrency control, audit thay đổi nhạy cảm và lỗi có traceId.
- §21–22: Controller mỏng, DTO riêng, structural/business validation riêng,
  async/CancellationToken, không kéo dài DB transaction để gọi dịch vụ ngoài.
- §23: kiểm thử happy path, negative, role/ownership, retry và concurrency;
  đặc biệt chỗ cuối lớp, slot PT, thanh toán và credit đúng một lần.
- §23.14, §25.6: nghiệm thu gồm luồng Member/Membership, Booking/Schedule,
  Payment/Report; schema/migration, seed, Swagger, Postman, test, audit và hướng
  dẫn chạy/cấu hình. Danh sách này là yêu cầu bàn giao, chưa phải trạng thái thực tế.

## Điểm thiếu hoặc chưa thống nhất trong nguồn

1. **Phần Class/Booking bị đứt:** cuối §9.5 có chuỗi `Capacity B.Start` rồi đến ví
   dụ trùng lịch và §10.7. Không tìm thấy phần mang số §9.6 hoặc §10.1–10.6,
   cũng như tiêu đề Chương 10 trong nội dung Word. Có thể tham chiếu các quy tắc
   Booking ở §17, API §20 và kiểm thử §23.8; không coi đó là khôi phục phần bị thiếu.
2. **Tên No_Refund và nội dung hủy gói:** §8.11 vẫn có bước tính khoản có thể
   hoàn nếu có. Chưa thể chốt chính sách hoàn tiền chỉ từ tên file hoặc câu này.
   Hoàn/release credit trong PT là một khái niệm khác với hoàn tiền.
3. **State machine:** có hình Membership, Booking, Payment, ClassSession;
   thứ tự mục nhảy từ §18.3 sang §18.5, không thấy §18.4 về PT. Booking có hình
   Attended/NoShow nhưng phần chữ yêu cầu tách kết quả Attendance khỏi Booking.
4. **Thiết kế dữ liệu là đề xuất:** §19 mô tả nhiều bảng riêng và khóa GUID.
   Context project đang tham chiếu schema SQL đã duyệt khác cách tổ chức. Cần
   đối chiếu mapping theo tác vụ; chưa kết luận phải thay schema hay thêm bảng.
5. **Chính sách cấu hình:** thời hạn hủy, buffer, cách tính NoShow/Absent,
   giới hạn pause và một số quyền mở rộng phụ thuộc cấu hình/phê duyệt.
   Không tự suy ra giá trị cụ thể khi đặc tả chưa chốt.

Khi bắt đầu việc chính, dùng mục đặc tả liên quan để đối chiếu README, schema
và code/test hiện tại; ghi rõ khác biệt thay vì coi code hiện có là bằng chứng
rằng mọi yêu cầu đã được đáp ứng.
