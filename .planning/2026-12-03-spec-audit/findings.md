# Findings & Decisions

## Requirements
-

## Research Findings
-

## Technical Decisions
| Decision | Rationale |
|----------|-----------|

## Issues Encountered
| Issue | Resolution |
|-------|------------|

## Resources
-
# Phát hiện ban đầu

- Nguồn DOCX SHA ae91fa1ab058c331eeddd9d0c9843885df5dbca5bd47d760003fe0dee19b3c5e; 3100 blocks, 75 bảng, 7 hình; không tracked insertions/deletions.
- Đọc trước: phần 9.5 nối lỗi sang 10.7; No_Refund vẫn có câu hoàn tiền tại 8.11; không tự khôi phục nội dung thiếu.
- TestApiFactory hiện dùng EF InMemory; không chứng minh FK, unique/check constraint, transaction hay SQL Server concurrency.
- sqlcmd có sẵn; cần probe local SQL bằng Windows auth, không dùng data nghiệp vụ thật.
- Snapshot nguồn được lưu reports/spec-audit/source, đọc theo chương và locator Sxxxxx.
