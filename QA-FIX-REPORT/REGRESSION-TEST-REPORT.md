# Kết quả kiểm thử hồi quy

## Số liệu thực chạy

| Bộ | Trước | Đạt | Lỗi | Bỏ qua | Sau | Đạt | Lỗi | Bỏ qua |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| BE xUnit | 647 | 637 | 10 | 0 | 663 | 663 | 0 | 0 |
| FE Node | 28 | 28 | 0 | 0 | 50 | 50 | 0 | 0 |
| Tổng | 675 | 665 | 10 | 0 | 713 | 713 | 0 | 0 |

Mốc trước lấy từ [báo cáo gốc](../QA-20261215/BA-QA.md), không chạy lại bằng cách reset Git. BE Coverlet từ 31.608/36.729 dòng (86,05%) và 4.268/7.031 nhánh (60,70%) lên 31.699/36.806 dòng (86,12%) và 4.323/7.105 nhánh (60,84%). FE chưa đo độ phủ. Không cộng test chạy lặp hoặc các bước kiểm tra thủ công vào tổng số test.

- [BE cuối](complete.log), [663 tên ca](tests-be.csv), [độ phủ](coverage-summary.log), [FE cuối](fe.log), [build FE](build-fe.log). Vite cảnh báo chunk lớn hơn 500 kB, build thành công. Lần chạy test support riêng trùng lúc Coverlet giữ DLL bị lỗi sao chép, đã chạy lại sau đó [đạt](support.log). Test cuối gồm thay đổi hỗ trợ.
- [Đỏ BE](red-be.log) và [đỏ FE](red-fe.log). Thêm 16 ca BE gồm 10 lần tranh lượt, 5 tình huống ranh giới và hoàn lượt, 1 ca khóa không đủ hạn mức. Mở rộng test phiếu hỗ trợ để xác minh đúng người nhận. Thêm 22 ca FE về tách thanh toán, chu kỳ, quyền cũ, số thực nhận, phân trang và múi giờ.
- Kiểm thử BE dùng SQL Server cục bộ và EF InMemory. FE dùng Node, Chrome headless qua Playwright, Vite preview và API localhost. Dữ liệu thay đổi giữa các đợt vì tạo thêm tài khoản QA. Đối chiếu trong cùng đợt. Không gọi cổng thanh toán, AI hoặc email bên ngoài.

## Kịch bản

| Flow | Happy case | Unhappy case | Regression | E2E | Kết luận |
|---|---|---|---|---|---|
| 01 Hồ sơ và thu tiền | Tạo gói, tạo hồ sơ, xác nhận đủ, Active, receipt | Sai tiền 409 và chưa xác nhận giữ nguyên thu | xUnit, FE | Chrome + HTTP, nhiều ca ghép | Đạt các bước đã đo |
| 02 Lớp đến lịch sử | Tạo lớp, gán HLV, đặt, quầy check-in, PATCH, kết quả | Điểm danh trước giờ 422, POST trùng 409 | xUnit | HTTP bốn vai trò | Đạt |
| 03 Hạn mức | Đặt, hủy, đặt lại | Cùng tuần 422, cả khóa vượt mức bị từ chối | SQL, API | HTTP, mua tại quầy | Đạt |
| 04 Dời lịch | Dời thành công, một NOTI-007 | Trùng HLV 409 | xUnit | HTTP và mở lịch Chrome | Đạt, cả hai lịch hiện 15:00 ngày 23/12, không còn ô ngày cũ |
| 05 Hết hạn | Gia hạn 201, đặt 201 | Trước gia hạn 422 MEMBERSHIP_EXPIRED | xUnit | HTTP, tạo mốc hết hạn bằng fixture SQL QA | Đạt |
| 06 Trên 100 dòng | Dashboard, tìm hội viên trang 2, CSV | Lỗi báo cáo khóa xuất, lọc rỗng trên mobile | FE, Chrome | Chrome + API | 117 hội viên, 154 nhật ký |
| 07 Mất phản hồi | Gửi lại cùng khóa, một lần tăng thu, có hóa đơn | Bỏ body sau khi nhận header thành công | SQL, HTTP | HTTP | Đạt trong tình huống mô phỏng |
| 08 Chỗ cuối | Hai hội viên, lễ tân gửi song song | Một 201, một 409 CLASS_SESSION_FULL | SQL | HTTP | Đạt |
| 09 GymAccess | Tạo và mua gói gym | Đặt lớp 422, check-in không booking 404 | API, SQL | HTTP | Đúng quy định hiện tại |
| 10 Hỗ trợ | Mở, nhận, trả lời, thông báo, đóng | Giả lập lỗi đọc 500, thử lại 200, F5 | xUnit, Chrome | Chrome + API | Đạt |

Bằng chứng theo luồng gồm [DataContext và API](check.log), [Chrome Manager](browser.log), [bốn vai trò và hỗ trợ](roles.log), [dashboard và CSV](extra.log), [điểm danh, check-in và gia hạn](lifecycle.log), [các tuần đặc biệt](boundary.log). check.mjs dùng DataProvider với hook giả để đo dữ liệu tích hợp. [Kiểm tra lịch](calendar.log) xác nhận sau khi chọn tuần có lịch, tắt hiển thị buổi chưa đặt thì hội viên chỉ thấy buổi đã giữ chỗ. Chỉ browser.mjs, roles.mjs, calendar.mjs và extra.mjs thực sự chạy trình duyệt. lifecycle.mjs đi qua HTTP. Hai lỗi 500 trong kịch bản Dashboard và lỗi đọc thông báo là chủ đích.

## Tái kiểm thử

Chạy hướng dẫn cuối BE/README.md và FE/FE_GUIDE_FOR_TEAM.md. Chỉ sử dụng SQL Server QA riêng. Các script .mjs là kịch bản bổ sung, chạy từ gốc dự án sau khi build FE và BE Debug, có Chrome và playwright-core tại thư mục tạm sportfix-browser/node_modules. Khởi tạo DB trống qua EF và đặt biến SPORTFIX_QA_DB theo mẫu SportsCenterQA_Fix_ kèm hậu tố chữ thường và số riêng. Chạy check.mjs một lần, sau đó browser.mjs, roles.mjs, extra.mjs, lifecycle.mjs và calendar.mjs tuần tự. Cần cổng localhost 5173 và 5184 trống. Không chạy trên DB dùng chung. lifecycle.mjs chỉ thay ngày của đúng hợp đồng giả vừa tạo để mô phỏng hết hạn. Mỗi lần chạy tạo thêm bản ghi và không dọn DB. Sau khi chạy, script được bổ sung chốt tên DB QA qua biến môi trường, kiểm tra cú pháp bằng node --check. Log được chuẩn hóa UTF-8 và lược đường dẫn cá nhân.
