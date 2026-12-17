# Giới hạn xác minh và mức sẵn sàng

**Có thể demo trên môi trường QA** với dữ liệu thử nghiệm cho các luồng đã đạt. Ưu tiên minh họa chọn lại gói tháng, bỏ qua thanh toán, xác nhận đúng tiền, tải lại hồ sơ, đổi lịch giữa hai tuần và xem thông báo. Không dùng kết quả này để cam kết hiệu năng hay đối soát tài chính trên server thật.

| Phần | Điều đã kiểm tra và giới hạn |
|---|---|
| Check-in gym | API hiện yêu cầu booking theo tài liệu BE. Chưa có chức năng ghi lượt vào cửa độc lập. Xem [quyết định nghiệp vụ](BUSINESS-RULE-DECISIONS.md). |
| Thanh toán | Xác nhận quầy và kiểm tra doanh thu trên SQL QA. Không chuyển khoản, gọi ngân hàng, gửi email hoặc thử webhook thật. Retry đăng nhập lại kiểm tra cùng khóa qua API, không chứng minh trình duyệt lưu khóa sau mọi kiểu đóng tab. |
| Quyền và hạn | Các mốc lịch đặc biệt, Suspended, Scheduled và Cancelled có kiểm thử tự động theo hàm. Không thay đồng hồ server để chạy Chrome cho mọi ngày trong năm. Hai script gốc dùng ngày thực của lần chạy. Không suy rộng sang mọi tổ hợp giữa trạng thái và quota. |
| Phân trang | Đã phát hiện thay đổi tổng giữa hai trang. Chưa chứng minh ảnh chụp nhất quán nếu thêm và xóa đồng thời mà tổng không đổi. Số đo CSV chỉ là một lượt localhost, chưa phải thử tải đồng thời. |
| Giao diện | Đã thử một số màn hình ở ba độ rộng trên Chrome headless. Chưa có kiểm thử hình ảnh từng pixel, thiết bị thật, Safari hay Firefox. Script bắt lỗi trang và HTTP ở các luồng chính, không thu toàn bộ console của mọi màn hình. Các thông báo nghiệp vụ BE còn có câu tiếng Anh, chưa rà hết bản dịch. |
| AI | Đã kiểm tra nội dung cung cấp cho AI và logic tư vấn cục bộ. Không gọi model bên ngoài hoặc đánh giá chất lượng câu trả lời sinh ra. |
| Thông báo | Chưa mô phỏng sự cố ghi audit đồng thời với lỗi ghi thông báo. Nếu có ứng dụng khác đọc NOTI-007 qua RelatedId, cần lưu ý loại liên kết mới cho lần đổi lịch. |
| Build | Vite cảnh báo chunk lớn hơn 500 kB. Chưa tối ưu chia bundle trong đợt sửa nghiệp vụ này. |

## Cách đọc log

- Các file before-* lưu bằng chứng lỗi trước sửa. extended-rate-limit.log là lượt đăng nhập lặp thừa gây 429. Script sau dùng lại phản hồi đăng nhập của chính tài khoản thử nghiệm, giữ nguyên giới hạn server. extended-navigation.log và before-logout.log ghi nhận lỗi nhập lại sau đăng xuất, đã kiểm tra lại ở extended.log.
- scale-initial.log ghi lần đọc DOM trước khi trạng thái lọc cập nhật. Script cuối chờ đúng ngày trên dashboard và xác nhận giá trị đã nhập. Không bỏ assertion CSV hoặc dữ liệu trống.
- Các 400, 404, 409, 422 của ca âm và 500 do script chặn chủ động được kiểm tra theo từng kịch bản. Nhật ký SQL ở các lượt khác nhau dùng các DB riêng, không cộng doanh thu giữa các lượt.
- Không triển khai, không đổi DB thật, không xóa DB hoặc thư mục QA cũ, không commit hoặc push. Các DB QA vẫn được giữ để đối chiếu.
