# Kết quả hồi quy ngày 17/12/2026

## Kết quả cuối

| Bộ kiểm thử | Đạt | Lỗi | Bỏ qua | Bằng chứng |
|---|---:|---:|---:|---|
| BE .NET 10 | 669 | 0 | 0 | [Kết quả](be-final.log), [danh sách](tests-be.csv) |
| FE Node.js | 69 | 0 | 0 | [Kết quả](fe.log) |
| Tổng test tự động BE và FE | 738 | 0 | 0 | Không cộng lặp lượt coverage |
| Sáu script tích hợp và hai script tái hiện | 8 | 0 | 0 | [Mã thoát](final-after-weeks.log) |

[Đối chiếu tên test](baseline.log) với tests-be.csv và fe.log của QA-FIX-REPORT cho thấy giữ đủ 663 BE và 50 FE, thêm 6 BE và 19 FE. Lượt [coverage](coverage-final.log) chạy lại 669/669, đạt [86,14% dòng và 60,96% nhánh](coverage-summary.log). [Build BE](final-build-be-final.log) không cảnh báo, không lỗi. [Build FE](build-fe.log) thành công, có cảnh báo dung lượng chunk.

## Cách chạy và phạm vi

- BE chạy dotnet build SportsCenterManagement.sln, dotnet test SportsCenterManagement.sln --no-build và lặp lại với --collect:"XPlat Code Coverage".
- FE chạy node --test tests/*.test.js và npm run build. Tích hợp dùng Vite preview localhost:5173, API .NET localhost:5184, Chrome headless qua Playwright, SQL Server localhost. Dùng tài khoản QA, tắt cổng thanh toán và email thật. Các lỗi mạng được tạo có chủ đích trên trình duyệt. Không giả phản hồi thành công.
- DB có tiền tố SportsCenterQA_Fix_dec17e8rcovh. Đuôi red cho tái hiện trước sửa và tải thử, suite và expiry cho lượt đầu, last và green để kiểm tra bản sửa đăng xuất, full và paid cho lượt cuối sau khi sửa thông báo. [Lượt cuối](migrations-final.log) có đủ 7 migration trên mỗi DB. Không áp dụng thay đổi lên DB thật. Script gốc dùng SQL để tạo trạng thái hết hạn cho đúng hợp đồng thử nghiệm.
- Hai dòng exit 1 đầu [results.log](results.log) là lần tái hiện trước sửa, xem [before-expired](before-expired.log) và [before-repurchase](before-repurchase.log). Các lượt 663 test trong be.log và coverage.log có trước khi bổ sung test AI. Kết quả dùng để nghiệm thu nằm ở bảng trên.
- Chạy từ gốc với SPORTFIX_QA_DB trỏ DB QA cục bộ đã migrate, theo đúng thứ tự dưới đây. Hai script cuối dùng node --import ./QA-FINAL-FIX-REPORT/redirect.mjs để chuyển nơi lưu ảnh. Giữ nguyên assertion và toàn bộ thư mục cũ.

## Tích hợp theo thứ tự chạy

1. [check](check.log) kiểm tra 112 hội viên, dòng trùng, sai tiền 409, doanh thu từ 0 lên 150.000 và vẫn 150.000 sau retry, một hợp đồng.
2. [browser](browser.log) kiểm tra tìm kiếm, CSV hội viên 112, audit 115, lưu hồ sơ không thu tiền, thu chủ động và F5.
3. [roles](roles.log) kiểm tra bốn vai trò, đọc tất cả gặp 500 rồi retry và F5, biên nhận, mất phản hồi, hạn mức tuần, hủy và đặt lại, xung đột lịch.
4. [extra](extra.log) kiểm tra 114 hội viên, tìm trang hai, báo cáo lỗi một phần và khóa xuất, CSV audit 138/138, bộ lọc trống trên mobile.
5. [lifecycle](lifecycle.log) kiểm tra điểm danh PT, tranh chỗ cuối, gym, gói hết hạn và đặt lớp sau gia hạn.
6. [calendar](calendar.log) kiểm tra Coach và Member cùng thấy lịch chuyển sang 23/12/2026.
7. [expired](expired.log) chọn lại gói tháng rồi bỏ qua, không thu.
8. [repurchase](repurchase.log) thanh toán và tải lại. [SQL cuối](sql-final.log) ghi 2 hợp đồng hết hạn của hai trường hợp, 1 hợp đồng mới, tổng 3 giao dịch thành công 450.000 đồng gồm 2 giao dịch tạo dữ liệu ban đầu.

## Hồi quy bổ sung

- FE kiểm tra chưa có gói, Expired và Cancelled chọn A → B → A, bỏ chọn, giữ Active/Suspended/Scheduled, gia hạn sớm và muộn, nâng cấp, 31/01, 29/02, giao năm và sát 00:00 Việt Nam. Sáu nhóm quyền, giữ dữ liệu cũ khi sửa và planner qua tuần được kiểm tra ở cấp hàm. BE kiểm tra sáu biến thể ngữ cảnh AI bằng bộ nhận yêu cầu thử nghiệm.
- [extended](extended.log) tạo hồ sơ rồi bỏ thanh toán ở Manager và Receptionist. Double click chỉ gửi một lần. Ngắt trước khi ghi giữ nguyên doanh thu. Retry cùng khóa rồi mất phản hồi sau khi ghi chỉ tăng một lần. Đăng nhập lại và phát lại yêu cầu cùng khóa không thu thêm. Manager và Receptionist xác nhận đồng thời cùng khoản tiền đều nhận 200 nhưng chỉ thêm một hợp đồng và một lần doanh thu.
- [reload](reload.log) giữ phản hồi sau khi API đã ghi, F5 ngay lúc nút còn tải. Một lần gửi, một hợp đồng, một lần tăng doanh thu.
- [extended](extended.log) còn kiểm tra đọc một thông báo lỗi 500, retry và F5, lỗi trang hai chặn CSV một phần, thử lại thành công. Đăng xuất và đăng nhập lại Manager và Receptionist ở 1400px, Coach 820px với logout chậm, Member 390px. Đổi Manager sang Member trên cùng tab, kiểm tra tên mới và không còn nội dung quản lý cũ.
- [scale](scale.log) DB có 2.003 hội viên, xuất đủ 1.000 dòng mới. Lần đo này bảng đầu hiện sau 493 ms, nhận CSV sau 675 ms tính từ trước điều hướng. Phát hiện thay đổi tổng số dòng khi đọc trang hai, bỏ phản hồi chậm của bộ lọc 3 tháng sau khi đổi sang 6 tháng, dashboard 01–02/01/2020 hiển thị 0. Lọc kết hợp mã, trạng thái đã thanh toán và ngày cho CSV đúng một dòng dữ liệu. [dates](dates.log) kiểm tra riêng bộ lọc.
- BE có kiểm thử đặt cả 24 buổi, từ chối nguyên khóa nếu thiếu hạn mức, tranh lượt cuối, tuần qua tháng/năm, tạm dừng, kích hoạt lại, gia hạn và nâng cấp giữ booking. Chi tiết từng tên test trong [CSV](tests-be.csv).
- [weeks](weeks.log) đổi buổi sang tuần đã đủ hạn mức trả 409 và không giải phóng lượt cũ. Sau hủy booking ở tuần đích, đổi thành công, đặt lại tuần cũ được, tuần đích chặn thêm lượt 422. Kiểm tra hai lần đổi thật và một lần phát lại có đúng hai tin. [Truy vấn SQL](sql-weeks.log) xác nhận 2 bản ghi đổi lịch, 2 tin và 1 người nhận. Lỗi trước sửa của script này và mã thoát sau sửa được giữ trong [supplement.log](supplement.log).
