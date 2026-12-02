# Kiểm định Scheduling/Workout

Đã đọc toàn bộ các block chương 9–13 (S01062–S01490), gồm bảng và các luồng ngoại lệ. Catalog là bản trích xuất ứng viên, không phải xác nhận 100% thiết kế test hay audit hoàn tất.

## Rủi ro và invariant

- Scope Coach: không có quan hệ phân công → không được tạo kế hoạch cho Member.
- Exercise phải tồn tại và hoạt động; JSON hợp lệ cú pháp không đủ chứng minh item hợp lệ.
- PTSession gắn kết quả phải thuộc Member và Coach tương ứng.
- Booking/Attendance/Credit phải độc lập và consume đúng một lần; SQL Server kiểm chứng riêng với InMemory.

## Kịch bản → oracle trước code

| ID | Nguồn | Given/When | Expected/oracle |
|---|---|---|---|
| SW-SCOPE | §13.5, §13.9 S01444,S01484 | Coach và Member tồn tại nhưng không có PT/class/plan assignment; tạo plan | Forbidden; không có WorkoutPlan mới và audit CreateWorkoutPlan |
| SW-ASSIGNED | §13.5 | Có PT assignment hợp lệ; tạo plan | Thành công; MemberId/CoachId và bản ghi đúng |
| SW-EXERCISE | §13.5 S01452 | Có assignment; item tham chiếu exercise không tồn tại hoặc Inactive | Validation error; không lưu plan |
| SW-PT-SCOPE | §13.7, §13.8 | Plan của Coach A, PT của Coach B cùng Member; tạo result | Forbidden; không có WorkoutResult mới |
| SW-CROSS-CALENDAR | §11.3, §17.3 | Member có PT 09–10 giờ; đặt lớp cùng khung | BOOKING_TIME_CONFLICT, không có Booking mới |
| SW-LAST-CLASS | §17.8, §22.7 | Membership còn 1 lượt, hai lớp khác ngày còn đủ chỗ, hai request đồng thời | Đúng 1 request thành công, DB đúng 1 Confirmed |
| SW-LAST-PT | §11.3, §17.8 | Còn 1 PT credit, hai Coach/slot không trùng, hai request đồng thời | Đúng 1 request thành công, DB đúng 1 PT Confirmed |

Các kịch bản SQL dùng cùng fixture SQL thật của parent, database độc lập mỗi test;
khởi phát đồng thời qua TaskCompletionSource, không dùng fixed sleep. Kết quả lỗi
exception cũng làm test thất bại, không bị coi tương đương từ chối nghiệp vụ.

## Phát hiện tĩnh chưa gắn execution

- DEF-SW-001 High: CreateAsync kiểm tra Member/Employee tồn tại nhưng không kiểm tra assignment.
- DEF-SW-002 High: ItemsJson chỉ parse JSON, không kiểm tra Exercise tồn tại/active hay shape/số hiệp/số lần.
- DEF-SW-003 High: RecordAsync PTSession chỉ so MemberId, không so CoachId.
- Source bị lỗi tại §9.5 `Capacity B.Start` nối sang §10.7; không tự phục hồi §§9.6–10.6.
- Catalog giữ các quy tắc schema GUID, field lengths, cardinality; cần đối chiếu SQL/schema thực, không âm thầm loại vì schema hiện tại gộp bảng.
