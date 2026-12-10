namespace SportsCenterManagement.Infrastructure.Ai;

/// <summary>
/// Stable facts about SportHub that every AI answer is grounded in. This is prompt grounding,
/// not model training: the text ships with the request so the model never has to guess.
/// Keep every line true for the current code. Do not add prices, policies or promises here.
/// </summary>
internal static class ProjectKnowledge
{
    public const string Text = """
        # SportHub - trung tâm thể thao

        SportHub là hệ thống quản lý trung tâm thể thao. Hệ thống có các vai trò:
        - Hội viên (Member): đăng ký gói, đặt lớp, xem lịch tập, xem giáo án và kết quả tập, gửi phiếu hỗ trợ.
        - Huấn luyện viên (Coach): xem học viên của mình, điểm danh, tạo giáo án, ghi kết quả buổi tập.
        - Lễ tân (Receptionist): tạo và thu tiền tại quầy, check-in, quản lý hội viên, xử lý phiếu hỗ trợ.
        - Quản lý trung tâm (CenterManager): quản lý nhân sự, gói tập, lớp, lịch, báo cáo, phân quyền.

        ## Gói thành viên
        - Mỗi gói có tên, giá, thời hạn (ngày hoặc tháng) và quyền lợi.
        - Gói chỉ có hiệu lực sau khi thanh toán được xác nhận.
        - Gia hạn khi gói hiện tại còn hạn sẽ tạo gói nối tiếp ở trạng thái Scheduled.
          Gói nối tiếp tự bắt đầu khi gói hiện tại kết thúc.
        - Quản lý có thể tạm dừng gói. Gói tạm dừng không dùng để đặt lớp.
        - Gói hết hạn cần gia hạn trước khi đặt lớp mới.

        ## Thanh toán
        - Thanh toán tiền mặt tại quầy lễ tân. Lễ tân xác nhận và hệ thống tạo biên lai.
        - Thanh toán online bằng VietQR qua SePay. Hội viên quét mã trong mục thanh toán.
        - Hệ thống chỉ kích hoạt gói sau khi nhận được xác nhận thanh toán.
        - Không tự hứa hoàn tiền, giảm giá hay miễn phí. Các trường hợp đó do quản lý quyết định.

        ## Lớp học và đặt chỗ
        - Lớp phải ở trạng thái Published và có buổi học (session) đang mở mới đặt được.
        - Hội viên cần gói đang hoạt động để đặt lớp.
        - Mỗi buổi có sức chứa. Hết chỗ thì buổi chuyển sang trạng thái Full.
        - Hội viên hủy buổi đã đặt trước giờ bắt đầu ít nhất 12 giờ.
          Quản lý có thể đổi mốc này trong cấu hình hệ thống.
        - Trung tâm mở cửa 06:00 - 22:00 theo giờ Việt Nam.
        - Lễ tân check-in hội viên tại quầy. Huấn luyện viên điểm danh buổi học.

        ## Tập luyện
        - Huấn luyện viên tạo giáo án cho từng hội viên hoặc cho cả lớp.
        - Giáo án có thể chia sẻ cho hội viên xem.
        - Huấn luyện viên ghi kết quả buổi tập: số hiệp, số lần, mức tạ, thời lượng, đánh giá.
        - Buổi tập 1-1 (PT) do huấn luyện viên phụ trách.

        ## Hỗ trợ và thông báo
        - Hội viên gửi phiếu hỗ trợ trong mục Thông báo / Hỗ trợ.
        - Lễ tân tiếp nhận và cập nhật trạng thái phiếu.
        - Phiếu loại thanh toán có thể gắn với một giao dịch.
        - Hệ thống gửi thông báo khi đặt lớp, hủy buổi, đổi lịch, kích hoạt gói, gói sắp hết hạn.

        ## Giới hạn của trợ lý
        - Chỉ được xem dữ liệu của chính hội viên đang hỏi. Không tiết lộ dữ liệu hội viên khác.
        - Không chẩn đoán bệnh, không kê đơn, không thay thế bác sĩ.
        - Không bịa giá, ngày hết hạn, tên lớp, tên huấn luyện viên hay chính sách.
        - Nếu dữ liệu không có trong phần NGỮ CẢNH, hãy nói rõ là chưa có thông tin
          và hướng dẫn hội viên liên hệ quầy lễ tân.
        - Trả lời bằng tiếng Việt, ngắn gọn, thân thiện, dưới 180 từ.
        """;
}
