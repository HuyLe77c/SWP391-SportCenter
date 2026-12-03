# Thiết kế kiểm thử SQL Server (trước code)

Nguồn: DOCX §17.8, §19.5, §21.11, §22.7, §23.8 và §23.14.
Rủi ro: ràng buộc chỉ được EF InMemory bỏ qua; index/filter/rowversion và truy vấn
LINQ chạy khác SQL Server. Impact5×Probability4=20.

| Scenario | Given / When | Oracle |
|---|---|---|
| SQL-001 | DB riêng mới; chạy schema SQL được cung cấp và script WorkoutResults hai lần | Có bảng và không mất schema khi patch chạy lặp |
| SQL-002 | Thử insert Plan giá âm, Member thiếu tên, session FK không tồn tại, mã Plan trùng | SqlException số 547/515/2601/2627; không lưu dòng lỗi |
| SQL-003 | Hai context đọc cùng Member; context1 save, context2 save giá trị cũ | DbUpdateConcurrencyException; đọc lại giữ dữ liệu context1 |
| SQL-004 | API tạo Member, đọc và query DB | HTTP201; mã server sinh; row DB đúng; user không có quyền nhận403 |
| SQL-005 | Hai Member đã thanh toán/membership hợp lệ cùng đặt chỗ cuối | Chính xác1 thành công,1 từ chối; DB Confirmed=1; occupancy không vượt1 |
| SQL-006 | Seed10000 member tổng hợp rồi query phân trang | Count đúng; page size20; đo latency quan sát, không gọi SLA pass vì spec chưa chốt ngưỡng |

SQL Server localhost đã probe thành công. Mọi ghi và cleanup chỉ trên database
`SportsCenterSpecAudit_<GUID>`, không chỉnh database SportsCenterManagement.
Schema được tạo từ SQL gốc; hiện chưa có EF migrations để kiểm thử migrate/down:
ghi nhận thiếu implementation, không gọi EnsureCreated là migration pass.
