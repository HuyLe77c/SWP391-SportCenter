# Database lifecycle và khôi phục

Không chạy migrate khi API khởi động. Schema gốc trong `database/ApprovedSchema.sql`
giữ làm baseline đối chiếu; EF migrations versioned nằm Infrastructure/Persistence/Migrations.
Các thử nghiệm chỉ ghi lên database riêng, không chỉnh database nghiệp vụ hiện có.

## Database mới

Chọn rõ tên database test hoặc môi trường mới trước khi chạy:

```powershell
dotnet ef database update --project src/SportsCenterManagement.Infrastructure --startup-project src/SportsCenterManagement.Api --connection 'Server=localhost;Database=SportsCenterIntegration;Integrated Security=true;TrustServerCertificate=true'
```

Migrations tạo schema hiện tại và unique index notification. Thiếu permission hoặc
trùng sự kiện cũ phải dừng; không tự xóa lịch sử để migration thành công.
Tạo seed bằng cấu hình Development/Secret Manager của project; không đặt mật khẩu
quản trị thật trong source/Postman. Test fixtures tạo tài khoản giả riêng.

## Database đã tạo từ SQL thủ công

Không chạy initial migration trực tiếp lên database đã có bảng. Backup và so
sánh schema/model trước khi baseline migration history. Script
`database/WorkoutResults.sql` và `database/NotificationIdempotency.sql` là patch
additive chạy lặp an toàn; notification patch dừng nếu dữ liệu cũ bị trùng.
Việc baseline database có dữ liệu thật cần review riêng, không được tự ghi
`__EFMigrationsHistory` để che schema drift.

## Rollback và forward-fix

Migration notification có Down chỉ bỏ index, giữ dòng nghiệp vụ. Test SQL thật
đã chạy initial→upgrade→downgrade1bước→upgrade và xác nhận Member vẫn còn.
Rollback initial về0xóa bảng: chỉ dùng DB dùng một lần; production ưu tiên
forward-fix hoặc phục hồi backup, không reset initial migration với dữ liệu thật.
Đọc SQL trước triển khai bằng `dotnet ef migrations script --idempotent`.

## Backup/restore

Trước thay đổi schema, backup SQL với CHECKSUM. Chạy RESTORE VERIFYONLY chưa đủ:
phải restore vào database riêng, đối chiếu dòng dữ liệu/khóa/ràng buộc và smoke API.
`SqlBackupCanRestoreIntoAnotherIsolatedDatabase` đã chạy BACKUP CHECKSUM,
VERIFYONLY, RESTORE với MOVE tới file riêng và xác nhận Member synthetic còn nguyên.

Baseline vận hành local: backup trước migration và hằng ngày bằng Windows Task
Scheduler/SQLExpress-compatible job; giữ7bản gần nhất tại vùng chỉ quản trị/SQLservice
được truy cập, thêm bản ngoại tuyến theo quy định chủ hệ thống. Đây là cấu hình
đề xuất để triển khai, chưa cài lịch backup trên máy người dùng hay môi trường production.
Kiểm tra restore định kỳ trước release; thời gian phục hồi/RPO production phải
được chủ môi trường chốt theo tải và yêu cầu vận hành thực tế.


## SePay additive upgrade

Migration `20261207045249_AddSePayPayments` widens payment methods, adds immutable online checkout metadata and a provider transaction journal, and permits successful BankTransfer without a cashier. It preserves existing Cash data. Review [SePay operations](sepay-operations.md) before enabling provider configuration.

For legacy SQL-only deployments, `database/SePayPayments.sql` is an atomic conditional patch for the current database. It separates column additions from dependent indexes/constraints so SQL Server compiles each phase against the correct schema. It does not write EF migration history. Do not apply both migration and SQL patch as independent upgrades without reconciling history. Down migration refuses to discard online financial records and restores Cash-only payment policy only when rollback is safe.
