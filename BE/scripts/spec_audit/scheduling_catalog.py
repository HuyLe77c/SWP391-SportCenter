"""Candidate atomic catalog; unknown evidence stays NOT VERIFIED, never inferred PASS."""
from pathlib import Path
import json,re
from collections import Counter
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'reports/spec-audit'
blocks=json.loads((OUT/'source/blocks.json').read_text(encoding='utf-8'))
catalog=[]; review=[]; counts=Counter()
categories=['Happy Path','Negative Path','Boundary','Validation','Authorization','State Transition','Database','Exception','Cross-module','Concurrency']
support={'Cần phân biệt ba cấp dữ liệu:','Khi Session đã đủ sức chứa:','Khi Session bị hủy hoặc đổi lịch:','Quy trình:','Ví dụ:','Nếu Member không tham gia:','Attendance chỉ được sửa khi:','Khi sửa, cần lưu:','Khi khóa:','Nếu Membership sử dụng số lượt:','Coach có thể ghi nhận:'}
for b in blocks:
 if b['chapter'] not in range(9,14):continue
 text=b['text']; reason=None
 if b['kind']=='heading':reason='heading'
 elif text in support or (b.get('cells') and b['cells'][0] in {'Trường','Trạng thái','Mã'}):reason='supporting'
 elif text.startswith(('Ví dụ:', 'Buổi A:', 'Buổi B:')):reason='example'
 if reason:
  review.append({'sourceId':b['id'],'classification':reason,'requirementIds':[],'reason':'Tiêu đề/ngữ cảnh hoặc ví dụ; nội dung kiểm chứng nằm ở các dòng nghiệp vụ liên quan.'});continue
 fragments=re.split(r'(?<=\.)\s+(?=[A-ZĐÔÊƯÁÀ])',text) if not b.get('cells') else [text]
 reqids=[]
 for fragment in fragments:
  counts[b['chapter']]+=1;rid=f'SPEC-{b["chapter"]:02}-{counts[b["chapter"]]:04}';reqids.append(rid)
  module={9:'Sport/Class/Session',10:'Booking',11:'PT',12:'Attendance',13:'Workout'}[b['chapter']]
  assessment={c:{'applicable':True,'reason':f'Cần đánh giá {c} đối với quy tắc cụ thể: {fragment}'} for c in categories}
  if b.get('cells'):
   for c in ['Cross-module','Concurrency','State Transition']:
    assessment[c]={'applicable':False,'reason':'Dòng khai báo trường/schema; kiểm tra hành vi đồng thời và trạng thái ở yêu cầu nghiệp vụ riêng.'}
  scenarios=[{'id':rid+'-TC01','category':'Database' if b.get('cells') else 'Happy Path','given':f'Dữ liệu {module} đáp ứng các điều kiện tại §{b["section"]}.','when':'Thực hiện thao tác hoặc lưu/truy vấn trường mô tả trong yêu cầu.','expected':fragment,'oracle':'Đối chiếu response, dữ liệu lưu và side effect độc lập với source; chưa liên kết test chính xác.','executionStatus':'BLOCKED' if text=='Capacity B.Start\\]' else 'NOT TESTED','evidence':[]},
   {'id':rid+'-TC02','category':'Negative Path','given':f'Dữ liệu hoặc actor vi phạm điều kiện của yêu cầu §{b["section"]}.','when':'Thực hiện cùng thao tác với điều kiện không hợp lệ.','expected':'Từ chối/giữ nguyên dữ liệu theo quy tắc; mã lỗi phải khớp hợp đồng tương ứng, chưa giả định mã cụ thể.','oracle':'So sánh dữ liệu trước/sau, response lỗi và số side effect; cần hoàn thiện dữ liệu test cụ thể.','executionStatus':'NOT TESTED','evidence':[]}]
  catalog.append({'id':rid,'sourceIds':[b['id']],'section':b['section'],'requirement':fragment,'actor':'Theo vai trò/quyền tại mục nguồn; schema không có actor','preconditions':f'Theo điều kiện của §{b["section"]}; cần cụ thể hóa trước thực thi','input':b.get('cells',fragment),'expected':fragment,'businessRules':[f'§{b["section"]}'],'modules':[module],'impact':5 if re.search('quyền|credit|trùng|sức chứa',fragment,re.I) else 3,'probability':3,'implementationStatus':'NOT VERIFIED','codeEvidence':[],'scenarios':scenarios,'categoryAssessment':assessment,'notes':'Catalog sơ bộ đã đọc nguồn; scenario scaffold chưa đủ dữ liệu để tính test design hoàn tất. Không coi việc có file/class/test cùng tên là implementation đúng.'})
 review.append({'sourceId':b['id'],'classification':'requirement','requirementIds':reqids,'reason':'Giữ từng dòng nghiệp vụ/trường dữ liệu để không làm mất mẫu số; không gộp toàn mục.'})
manual_evidence={
 'S01082':('Scheduling/SportService.cs','item.Code == code','CreateAsync','Kiểm tra code trùng bằng AnyAsync trước insert; cần kiểm chứng unique SQL và concurrency.'),
 'S01083':('Scheduling/SportService.cs','item.Name == name','CreateAsync','Kiểm tra tên đã trim; normalization/collation cần test SQL Server.'),
 'S01086':('Scheduling/ClassService.cs','!sport.IsActive','CreateAsync','Đã đọc guard Sport active; chưa gắn execution.'),
 'S01103':('Scheduling/ClassService.cs','capacity is <= 0','ShapeError','Guard capacity > 0 dùng cho create/update.'),
 'S01104':('Scheduling/ClassService.cs','durationMinutes is <= 0','ShapeError','Guard duration > 0.'),
 'S01105':('Scheduling/ClassService.cs','ClassErrorCodes.Incomplete','PublishAsync','Publish kiểm tra tên/capacity/duration.'),
 'S01107':('Scheduling/ClassSessionService.cs','ClassArchived','CreateAsync','Guard Archived trước tạo session.'),
 'S01124':('Scheduling/ClassSessionService.cs','if (!TryResolveWindow(','CreateAsync','Xác minh time window qua TryResolveWindow.'),
 'S01125':('Scheduling/ClassSessionService.cs','if (ScheduleRules.HasStarted(startAt, now))','CreateAsync','Từ chối quá khứ, chưa có ngoại lệ quản trị.'),
 'S01128':('Scheduling/ClassSessionService.cs','capacity <= 0 || capacity > sportClass.MaxMembers','CreateAsync','Capacity nằm trong [1,class.MaxMembers].'),
 'S01151':('Bookings/BookingService.cs','if (confirmedCount >= session.Capacity)','CreateAsync','Recount seat trong Serializable; chưa đủ chứng minh đồng thời nhiều tiến trình.'),
 'S01176':('Bookings/BookingService.cs','BookingErrorCodes.Duplicate','CreateAsync','Precheck duplicate và catch DbUpdateException requery.'),
 'S01178':('Bookings/BookingService.cs','item.SessionId == session.SessionId && item.Status == ScheduleRules.Confirmed','CreateAsync','Count seat lọc Confirmed.'),
 'S01181':('Bookings/BookingService.cs','private static BookingResult? SessionBookingError','SessionBookingError','Chỉ Open, chưa bắt đầu nhận booking.'),
 'S01192':('Bookings/BookingService.cs','!actor.IsStaff && !await OwnsMemberAsync','CancelAsync','Cancel ownership guard.'),
 'S01216':('PT/PtSessionService.cs','if (member.Status != "Active")','CreateAsync','Member Active guard.'),
 'S01221':('PT/PtSessionService.cs','&& !await HasPtAllowanceAsync','CreateAsync','Allowance trước transaction; không recheck credit trong transaction, concurrency chưa xác minh.'),
 'S01223':('PT/PtSessionService.cs','if (startAt <= now)','CreateAsync','Start tương lai guard.'),
 'S01350':('Attendances/AttendanceService.cs','if (booking is null)','RecordAsync','Tìm booking theo id và SessionId.'),
 'S01351':('Attendances/AttendanceService.cs','session.AttendanceLockedAt is not null','RecordAsync','Lock guard.'),
 'S01352':('Attendances/AttendanceService.cs','db.Attendances.AddRange(attendances)','RecordAsync','Tạo mark mới; duplicate phải đi update riêng.'),
 'S01444':('Workout/WorkoutPlanService.cs','public async Task<WorkoutPlanResult> CreateAsync','CreateAsync','Trước sửa: không có scope guard.'),
 'S01452':('Workout/WorkoutPlanService.cs','if (request.ItemsJson is not null)','CreateAsync','Trước sửa: chỉ parse JSON chưa validate Exercise.'),
 'S01461':('Workout/WorkoutPlanService.cs','CanRemoveUsedItemsAsync','UpdateAsync','Dựa trên ID item và WorkoutResult, chưa đủ bảo vệ item có kết quả không ID.'),
 'S01482':('Workout/WorkoutResultService.cs','if (ptSession.MemberId != memberId)','RecordAsync','Trước sửa: PT chỉ kiểm tra Member, chưa kiểm tra Coach.'),
}
for req in catalog:
 source=req['sourceIds'][0]
 if source in manual_evidence:
  suffix,needle,symbol,note=manual_evidence[source]
  path='src/SportsCenterManagement.Infrastructure/'+suffix
  lines=(ROOT/path).read_text(encoding='utf-8-sig').splitlines()
  hit=next((i for i,line in enumerate(lines,1) if needle in line),None)
  if hit:req['codeEvidence']=[{'path':path,'line':hit,'symbol':symbol,'note':note}]
for req in catalog:
 b=next(b for b in blocks if b['id']==req['sourceIds'][0])
 if not b.get('cells'):continue
 section=b['section']
 entity = ('Activity' if section=='9.2.1' else 'SportClass' if section=='9.3.1' else 'ClassSession' if section=='9.4.1'
           else 'PTSession' if section=='11.2' else 'Attendance' if section=='12.3' else 'WorkoutPlan' if section=='13.2'
           else 'WorkoutResult' if section=='13.4' else None)
 if entity is None:continue
 field=b['cells'][0]
 aliases={'SportId':'ActivityId','SportCode':'Code','SportName':'Name','ClassCode':'ClassNumber','DefaultCapacity':'MaxMembers',
          'DefaultDurationMinutes':'DurationMinutes','PTSessionCode':'PTNumber','BookingAt':'BookedAt','RowVersion':'Version','PlanName':'Name'}
 if entity!='Activity' and field=='SportId': actual='SportId'
 elif entity=='Attendance' and field=='ClassSessionId':actual='BookingId'
 else:actual=aliases.get(field,field)
 path=f'src/SportsCenterManagement.Domain/Entities/{entity}.cs'
 lines=(ROOT/path).read_text(encoding='utf-8-sig').splitlines()
 hit=next((i for i,line in enumerate(lines,1) if re.search(r'\b'+actual+r'\s*\{',line)),None)
 if hit:req['codeEvidence']=[{'path':path,'line':hit,'symbol':actual,'note':f'Khai báo đã đối chiếu: {field} → {actual}. Kiểu, nullable, constraint SQL và DTO cần được kiểm chứng riêng; đây không phải PASS.'}]
 if entity=='Attendance' and field=='ClassSessionId':req['notes']+=' Attendance liên kết ClassSession gián tiếp qua BookingId; khác schema đề xuất, cần quyết định chấp nhận mapping.'
 req['categoryAssessment']['Boundary']={'applicable':True,'reason':f'Kiểm tra giới hạn kiểu/độ dài/null của trường {field} trên DTO và SQL thật.'}
 req['categoryAssessment']['Authorization']={'applicable':False,'reason':'Dòng khai báo thuộc tính; quyền đọc/ghi được kiểm tra ở yêu cầu API nghiệp vụ riêng.'}
 req['categoryAssessment']['Exception']={'applicable':True,'reason':f'Lưu dữ liệu sai loại/ràng buộc {field} phải bị từ chối và không lưu một phần.'}

import xml.etree.ElementTree as ET
ns={'t':'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'}
executed={}
for name in ['scheduling-green.trx','scheduling-extra.trx','verified-regression.trx']:
 path=OUT/'executions'/name
 if path.exists():
  for result in ET.parse(path).findall('.//t:UnitTestResult',ns):
   if result.attrib.get('outcome')=='Passed':executed[result.attrib['testName']]=str(path.relative_to(ROOT))
mapped={
 'S01444':['CoachCannotCreatePlanForUnassignedMember','AssignedCoachCanCreatePlanWithActiveExercise'],
 'S01484':['CoachCannotCreatePlanForUnassignedMember','AssignedCoachCanCreatePlanWithActiveExercise'],
 'S01452':['PlanRejectsInvalidExerciseItemsWithoutPersistence','AssignedCoachCanCreatePlanWithActiveExercise'],
 'S01219':['ClassBookingRejectsAnExistingOverlappingPtSessionOnSql'],
 'S01221':['ConcurrentPtBookingsCannotSpendTheSameLastCreditOnSql'],
 'S01189':['ConcurrentLastSeatNeverCreatesTwoConfirmedBookings'],
 'S01309':['TwoMembersCannotBookTheSameCoachSlotConcurrentlyOnSql'],
 'S01392':['InvalidAttendanceBatchRollsBackAndConcurrentRetryWritesOneMarkOnSql'],
}
for req in catalog:
 methods=mapped.get(req['sourceIds'][0],[])
 if not methods:continue
 req['scenarios']=[]
 for method in methods:
  matches=[(name,evidence) for name,evidence in executed.items() if method in name]
  for index,(name,evidence) in enumerate(matches,1):
   req['scenarios'].append({'id':req['id']+f'-EX{len(req["scenarios"])+1:02}','category':'Concurrency' if 'Concurrent' in method or 'Concurrently' in method else 'Authorization' if 'Unassigned' in method else 'Validation',
    'given':'Dữ liệu synthetic và fixture độc lập được setup trong test method liên kết.', 'when':method,'expected':req['expected'],
    'oracle':'Assertions cụ thể trong method, kiểm tra kết quả và DB; xem source test cùng TRX.', 'testMethod':name,'executionStatus':'PASS','evidence':[evidence]})
 if req['scenarios']:
  req['implementationStatus']='PARTIALLY IMPLEMENTED' if req['sourceIds'][0]=='S01452' else 'NOT VERIFIED'
  req['notes']+=' Có thực thi liên quan nhưng không tự coi mọi điều kiện của yêu cầu đã đủ bằng chứng. Chỉ các scenario ghi PASS là đã chạy.'
(OUT/'scheduling-catalog.json').write_text(json.dumps(catalog,ensure_ascii=False,indent=2),encoding='utf-8')
(OUT/'scheduling-source-review.json').write_text(json.dumps(review,ensure_ascii=False,indent=2),encoding='utf-8')
print(f'{len(catalog)} candidate requirements; {len(review)} source blocks considered')
