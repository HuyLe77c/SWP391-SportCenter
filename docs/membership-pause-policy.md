# Chính sách tạm dừng và bộ lọc hội viên

Thay đổi triển khai ngày 03/12/2026 cho §6.4 và §8.9 của đặc tả v1.1.

`GET /api/v1/members` hỗ trợ `createdFrom` bao gồm và `createdTo` không bao gồm,
cả hai là ISO8601 instant có offset và được chuẩn hóa UTC. Nếu nhập cả hai,
`createdTo` phải lớn hơn `createdFrom`. Bộ lọc `hasCurrentMembership=true` chọn
hội viên có ít nhất một Membership Active với `StartAt <= now < EndAt`;
`false` chọn phần bù, bỏ trống không lọc quyền lợi. Các bộ lọc kết hợp theo AND,
áp dụng trước totalCount/phân trang; quyền endpoint vẫn theo policy staff hiện có.

Settings row `membershipPolicy` cấu hình:

```json
{
  "maxPauseDays": 30,
  "maxPausesPerMembership": 2
}
```

Đây là **fallback vận hành mới**, không phải các con số đã được DOCX phê duyệt.
DOCX yêu cầu giới hạn số lần theo chính sách nhưng không nêu số cụ thể. Giá trị0
tắt quyền tạo pause; số âm, không phải số nguyên, JSON không phải object hoặc
thiếu field dùng fallback tương ứng. Giới hạn ngày được chặn tối đa30 vì schema
SQL đã duyệt có check constraint này. Muốn tăng trần30 cần thay schema theo quy
trình riêng, không chỉ sửa cấu hình.

Số lần đã pause đếm từ ChangeHistory `RecordType=Membership`, `Action=PauseMembership`,
đúng RecordId. Resume không xóa lịch sử pause. Trạng thái Suspended và audit
PauseMembership được ghi trong cùng SaveChanges, nên quan hệ trạng thái và số
lần không dựa vào ghi audit best-effort. Cơ chế rowversion hiện có bảo vệ hai
thao tác đồng thời trên cùng Membership trong SQL Server; không coi InMemory
test là bằng chứng cho concurrency/transaction relational.

Không tự cộng bù EndAt khi Resume; đây vẫn là chính sách cần cấu hình/chốt riêng
nếu trung tâm muốn thay đổi, đúng nhánh điều kiện trong §8.9.
