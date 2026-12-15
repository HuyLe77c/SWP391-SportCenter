# Rà soát nghiệp vụ

## Quy tắc có bằng chứng

| Phạm vi | Kết quả và nguồn |
|---|---|
| Tài khoản, phân quyền | Bốn vai trò đăng nhập Chrome bằng hồ sơ giả. Test EveryProtectedApiActionRejectsAnonymousRequests và nhóm auth, role, audit kiểm tra quyền ở máy chủ. Không dùng quyền hiển thị FE làm căn cứ cấp quyền. |
| Hồ sơ, hội viên, gói | Hồ sơ có thể tồn tại khi chưa thu tiền. Form cho biết giá phải thu, đợi nhập đủ và xác nhận riêng. Trạng thái gói lấy từ API. FreePlanRequiresStaffConfirmationActivatesOnceAndCollectsZero kiểm tra gói miễn phí. Giá trị priority quyết định nâng cấp. |
| Thanh toán | Đặt hàng, xác nhận, cấp gói, hóa đơn và nhật ký dựa trên đường xử lý của BE. Đã kiểm tra sai giá, replay, bỏ nội dung phản hồi, ghi nhận hóa đơn và tổng thu. Test SQL cho giá đổi đồng thời và webhook lặp. Không có tiền thật. |
| Lớp, đặt lịch và nghỉ | Kiểm tra quota tại service theo snapshot, không theo gói đang bán. Đặt hộ dùng cùng quy tắc. Hủy hợp lệ nhả chỗ và quyền lợi, không phát sinh lệnh hoàn tiền. Kiểm tra khi đổi lịch và chuyển gói. Hệ thống tập hợp thời gian buổi thực tế cho cả khóa. Không coi lịch gợi ý là đã giữ chỗ. |
| Check-in, điểm danh và PT | Theo BE/README.md, POST /check-ins cần booking. GymAccess đơn thuần không đủ điều kiện. Không mở check-in tự do và không trừ lượt lớp cho người tập gym. Quầy có thể check-in sớm, HLV chỉ được ghi khi buổi đã bắt đầu. Khi đã có attendance phải PATCH bản ghi, POST trùng bị 409. PT sử dụng quyền riêng. |
| Giáo án, kết quả | Thử nghiệm tổng hợp thực tế cho HLV xem học viên, quầy check-in, HLV xác nhận điểm danh, tạo giáo án, nhập kết quả và hội viên đọc lịch sử. |
| Thông báo và hỗ trợ | Nhân viên phản hồi thì chủ phiếu được báo qua NOTI-015. Thông báo gắn replyId và không lộ nội dung phản hồi. Đã thử lỗi 500, thử lại, F5 và đóng phiếu. Publisher dùng cơ chế best effort hiện có. |
| Dashboard, CSV | Thực thu dựa trên Succeeded và PaidAt. Doanh số theo ngày tạo đơn. Cửa sổ báo cáo dùng ngày Việt Nam. Số gói đang hoạt động và phân bố gói hiện tại khác chỉ số phát sinh trong kỳ. Không thay báo cáo lỗi bằng dữ liệu mặc định. |
| AI | Đọc mã thấy FE có sẵn câu trả lời theo quy tắc. Có test phân quyền endpoint AI, đặc biệt CoachCannotRecommendForAStudentTheyDoNotTrain. Đóng kết nối nhà cung cấp khi QA. Không kết luận mô hình đang chạy trên server. |

## Quyết định áp dụng và giới hạn

- Theo yêu cầu, chọn tuần thứ Hai đến hết Chủ nhật theo Asia/Ho_Chi_Minh. Hạn mức gắn membershipId, không gộp thủ công hai hợp đồng khác nhau. Khi nâng cấp, kiểm tra buổi giữ lại theo quyền lợi mới.
- Giá trị UI 0 tạo GymAccess, 99 là lựa chọn không giới hạn. Dữ liệu API weeklyLimit dương là số hữu hạn. value của GroupClass là tổng buổi trong kỳ nếu có. Nếu có cả hai thì phải thỏa cả hai. Không có GroupClass thì không có quyền đặt lớp. Không suy đoán hạn mức tuần từ mô tả hay tổng buổi của hợp đồng cũ.
- Thời hạn tính theo AddMonths hoặc AddYears trên thời điểm kích hoạt UTC như BE, hiển thị giờ Việt Nam. Ngày hết hiệu lực không có nghĩa được dùng hết ngày đó. Gia hạn gói còn hiệu lực theo kỳ kế tiếp, gói hết hạn bắt đầu lại khi được kích hoạt. Thời gian tạm dừng và mở lại do BE quản lý.
- Phân trang giữ cách lọc cục bộ của các bảng đang cần tổng hoặc tìm kiếm toàn tập. Mỗi request tối đa 100 bản ghi, tải tuần tự, không lấy các danh sách ngoài vai trò. Khi tổng thay đổi giữa các trang phải tải lại. Với quy mô lớn cần đo tải và tách tiếp truy vấn theo màn hình.
