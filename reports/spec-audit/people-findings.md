# Rà soát nguồn chương0–8

Ngày03/12/2026. Đối chiếu1061 block với toàn chương0–8, catalog cũ và các thay đổi readiness. Giữ locator DOCX/sourceId. Catalog hiện859 yêu cầu; source accounting:148 heading,171 supporting,661 requirement,28 duplicate,41 example,12 out-of-core. Một block có thể chứa nhiều nghĩa vụ.

Loại JSON request/response minh họa khỏi requirement bắt buộc và loại scenario mẫu sinh hàng loạt theo category. Danh sách cấm đã bổ sung actor/phủ định từ tiêu đề cha; filter Member và trường pause đã bổ sung ngữ cảnh. Nguồn trùng nghĩa giữ sourceIds; ApprovedBy tách khỏi quyền phê duyệt vì đây là hai nghĩa vụ.

`extractionReviewStatus=REVIEWED` xác nhận rà soát nguồn, không xác nhận implementation/execution. Có781 yêu cầu design DRAFT chưa có oracle riêng,78 PARTIAL; không có COMPLETE. Các category chưa đánh giá ghi applicable=null. Không được báo100% design/verification từ source accounting.

## Bằng chứng

Giữ87 scenario mapping có testMethod/oracle cụ thể; đối chiếu chính xác method qua TestDefinitions/TestMethod và từng UnitTestResult trong `executions/full/readiness-complete-regression.trx`:87 mapping có result Passed. Nhiều requirement dùng cùng method;87 không phải số test độc lập. Mỗi theory giữ từng result/testName/executionId. Không lấy baseline cũ thay regression mới. PASS chỉ áp dụng scenario/oracle, không áp dụng toàn yêu cầu. Công việc catalog không chạy build/test, không sửa source.

- S00614: JWT thật có sub/jti/exp/iat numeric trong thời gian phát hành; `PeopleSpecificationTests.LoginTokenContainsRequiredIssuedAtClaim`.
- S00668/S00678: provision không gắn user đã liên kết sang Member thứ2; kiểm hai hồ sơ và không có audit thành công giả.
- S00703/S00704: `PeopleReadinessTests` kiểm3 hồ sơ, ngày tạo [from,to), current membership true/false/omitted, ID/totalCount; Active hết hạn không current. Source `Members/MemberService.cs:32`.
- S00997/S00998: maxPauseDays=1 từ chối2ngày không đổi trạng thái/audit; maxPauses=1 giữ count qua Resume và từ chối lần2. Source `Memberships/MembershipService.cs:665`, history cùng SaveChanges. Test service không chứng minh permission HTTP.
- Owner-only test không dùng chứng minh Receptionist/Manager sửa Address; test Disabled không dùng chứng minh Locked refresh. Không suy quyền phê duyệt từ string actor của service test.

## Khoảng trống thực tế

- GAP §6.5 S00727–S00730: Member đổi FullName/DateOfBirth cần quy trình xác minh, Email/Phone cần xác minh. `MemberService.UpdateAsync:465` chỉ cho owner sửa Address trực tiếp; chưa có verified change workflow. `OwnerCanOnlyUpdateAddress` chứng minh hạn chế hiện tại, không chứng minh quy trình đã tồn tại. Giữ4 requirement GAP.
- GAP §1.3 S00147–S00149: phân chia trách nhiệm Application Service/Domain/Infrastructure chưa khớp. MembershipService ở Infrastructure quyết định policy/trạng thái nghiệp vụ. Giữ3 requirement GAP; cần quyết định kiến trúc hoặc refactor, không bỏ qua như metadata.
- 781 requirement chưa có oracle độc lập; mapping khác chỉ kiểm một số nhánh. Không có codeEvidence vẫn NOT VERIFIED. Giữ cả kiến trúc/nonfunctional; không thu hẹp inventory để tăng tỷ lệ thực thi.

## Quyết định đã chốt

`docs/spec-readiness-decisions.md`: Booking thiếu nguồn dùng17/20/23 và NoRefund. S01036 diễn giải thành không hoàn tiền theo quyết định này, giữ locator ban đầu; không còn BLOCKED refund. Pause mặc định30ngày/2lần là policy vận hành có cấu hình, không phải số DOCX quy định.

## Kiểm tra artifact

JSON parse thành công; ID requirement duy nhất; đủ1061 sourceId; mọi requirement/duplicate trỏ ID tồn tại; sourceId yêu cầu nằm0–8. Không còn scenario boilerplate category. CodeEvidence có symbol được cập nhật line theo source hiện có.
