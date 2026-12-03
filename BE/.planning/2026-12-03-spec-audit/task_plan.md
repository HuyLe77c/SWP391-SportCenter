# Task Plan: Kiểm định toàn bộ backend theo DOCX v1.1

## Goal
Catalog nguyên tử toàn bộ yêu cầu, truy vết source/test/execution/evidence, thực thi kiểm thử khả thi, sửa lỗi xác minh được và báo cáo readiness trung thực.

## Next Step
Đóng các gap đã liệt kê: Member/pause, zero-price/idempotency/notification, lịch/credit SQL, EF migrations/restore, API contract/Postman, mutation và RTM.

## Current Phase
Phases 1–4 song song theo nhóm, build do parent điều phối.

## Phases

### Phase 1: Requirements & Discovery
- [x] Đọc yêu cầu exhaustive testing của người dùng
- [x] Trích xuất nguồn DOCX có locator, công thức, bảng, hình và hash
- [ ] Catalog yêu cầu theo chương, ghi nhận từng block được xem xét
- **Status:** in_progress

### Phase 2: Traceability & Test Design
- [ ] Đối chiếu mỗi yêu cầu với source và test hiện có
- [ ] Risk, scenario, oracle và ma trận 10 nhóm test cho mỗi yêu cầu
- **Status:** in_progress

### Phase 3: Tests & Fixes
- [x] Automated regression mới và sửa lỗi đã reproduce
- [x] SQL Server database riêng, constraint/schema/API/concurrency
- [ ] Security, performance, mutation bằng công cụ hiện có
- **Status:** pending

### Phase 4: Verification
- [x] Build và regression toàn bộ (verified-regression297/297)
- [ ] RTM tham chiếu execution thật, không tự nhận PASS từ tên test
- [ ] Chạy gate và công bố counts/status/blockers
- **Status:** pending

### Phase 5: Delivery
- [ ] Báo cáo readiness với bằng chứng và hạn chế
- [ ] Không tuyên bố fully verified khi còn blocked/not tested
- **Status:** pending

## Decisions Made
| Decision | Rationale |
|----------|-----------|
| DOCX là nguồn yêu cầu; README/schema hiện có là bằng chứng triển khai | Không thay nghiệp vụ để làm test xanh |
| Dùng source locator XML thay số trang chưa render | Truy vết xác minh được |
| User cho phép multi-agent, mỗi worker ghi catalog riêng | Tránh xung đột code; parent sở hữu SQL và tổng hợp |
| Không dùng Git thay đổi trạng thái; giữ code hiện có | Working tree đã có nhiều thay đổi người dùng |
| Không chạy npx/install npm; dùng .NET hiện có | Theo AGENTS.md |

## Errors Encountered
| Error | Resolution |
|-------|------------|
| Chưa đạt readiness ở lượt trước | Người dùng yêu cầu tiếp tục giải quyết toàn bộ; không coi297tests xanh là hoàn thành spec |
