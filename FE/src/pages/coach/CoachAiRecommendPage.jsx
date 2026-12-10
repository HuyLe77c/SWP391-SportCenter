import { useEffect, useMemo, useState } from 'react';
import {
  Alert,
  Button,
  Card,
  Col,
  Divider,
  Empty,
  Form,
  Input,
  InputNumber,
  Row,
  Select,
  Spin,
  Tag,
} from 'antd';
import ReactMarkdown from 'react-markdown';
import { useNavigate } from 'react-router-dom';
import { CheckCircle2, ClipboardCheck, Dumbbell, Sparkles, Target, Wand2 } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ENV } from '@/config/env';
import axiosClient from '@/api/axiosClient';
import { notify } from '@/utils/notify';

/**
 * Bộ sinh gợi ý bài tập thông minh cá nhân hóa khi chạy Mock Mode
 * (Khi nối BE thật chỉ cần đổi VITE_USE_MOCK=false để gọi POST /api/ai/workout-recommendation)
 */
function buildSmartRecommendation({ studentName, goal, level, durationMins, sessionsPerWeek, healthNotes, historySummary }) {
  const goalLower = (goal || '').toLowerCase();
  const isFatLoss = goalLower.includes('giảm') || goalLower.includes('mỡ') || goalLower.includes('bền');
  const isMuscle = goalLower.includes('cơ') || goalLower.includes('mạnh') || goalLower.includes('tăng');
  const isRecovery = goalLower.includes('lưng') || goalLower.includes('phục hồi') || goalLower.includes('văn phòng');

  const mult = level === 'Nâng cao' ? 4 : level === 'Trung bình' ? 4 : 3;

  let title = `Lộ trình AI cá nhân hóa — ${studentName}`;
  let exercises = [];
  let focusSummary = '';

  if (isFatLoss) {
    title = `AI Lộ trình Đốt Mỡ & Sức Bền (${level}) — ${studentName}`;
    focusSummary = 'Kết hợp HIIT tim mạch và bài tập đa khớp toàn thân nhằm tối ưu hiệu ứng đốt calo sau tập (EPOC).';
    exercises = [
      { name: 'Khởi động động & Jumping Jacks', sets: 2, reps: '3 phút', note: 'Làm nóng khớp vai, hông và cổ chân' },
      { name: 'Chạy bộ biến tốc HIIT / Đạp xe', sets: mult, reps: '2 phút nhanh / 1 phút chậm', note: 'Duy trì vùng nhịp tim 70–80% HRmax' },
      { name: 'Goblet Squat kết hợp Press', sets: mult, reps: '15 lần', note: 'Giữ lưng thẳng, thở ra khi đẩy tạ lên' },
      { name: 'Kettlebell Swing / Mountain Climber', sets: mult, reps: '40 giây', note: 'Nghỉ 30 giây giữa mỗi hiệp' },
      { name: 'Plank luân phiên chạm vai', sets: 3, reps: '45 giây', note: 'Cố định hông, siết cơ bụng sâu' },
    ];
  } else if (isMuscle) {
    title = `AI Lộ trình Tăng Cơ Nạc (${level}) — ${studentName}`;
    focusSummary = 'Ưu tiên các bài tập phức hợp (Compound) tăng tiến tải trọng theo tuần, kết hợp cô lập nhóm cơ chính.';
    exercises = [
      { name: 'Khởi động dây kháng lực & Mobility', sets: 2, reps: '5 phút', note: 'Kích hoạt cơ vai sau và cơ mông' },
      { name: 'Barbell Squat / Leg Press', sets: mult, reps: '8–10 lần', note: 'RPE 8/10, nghỉ 90 giây giữa hiệp' },
      { name: 'Incline Dumbbell Press', sets: mult, reps: '10 lần', note: 'Hạ tạ chậm 3 giây kiểm soát lực' },
      { name: 'Lat Pulldown / Pull-up hỗ trợ', sets: mult, reps: '10–12 lần', note: 'Ép chặt bả vai xuống khi kéo' },
      { name: 'Romanian Deadlift (RDL)', sets: 3, reps: '10 lần', note: 'Cảm nhận căng cơ đùi sau, không gù lưng' },
    ];
  } else if (isRecovery) {
    title = `AI Lộ trình Phục Hồi Cột Sống & Core (${level}) — ${studentName}`;
    focusSummary = 'Tập trung giải phóng áp lực vùng thắt lưng, mở rộng biên độ khớp vai–hông và tăng sức bền cơ lõi.';
    exercises = [
      { name: 'Cat-Cow & Child Pose giãn cột sống', sets: 3, reps: '10 nhịp thở', note: 'Chuyển động chậm theo nhịp hít thở sâu' },
      { name: 'Bird-Dog giữ thăng bằng', sets: 3, reps: '12 lần mỗi bên', note: 'Siết nhẹ bụng, không lệch hông' },
      { name: 'Glute Bridge nâng hông', sets: mult, reps: '15 lần', note: 'Giữ đỉnh 2 giây để giảm tải lưng dưới' },
      { name: 'Dead Bug ổn định Core', sets: 3, reps: '12 lần', note: 'Ép sát thắt lưng xuống thảm tập' },
    ];
  } else {
    title = `AI Giáo án Thể Lực Toàn Diện (${level}) — ${studentName}`;
    focusSummary = 'Cân bằng sức mạnh cơ bắp, sức bền tim mạch và độ linh hoạt khớp theo tần suất tập hàng tuần.';
    exercises = [
      { name: 'Bodyweight Squat & Lunges', sets: mult, reps: '14 lần', note: 'Kiểm soát trục đầu gối thẳng hàng mũi chân' },
      { name: 'Push-up chuẩn kỹ thuật', sets: mult, reps: '12 lần', note: 'Khép khuỷu tay góc 45 độ' },
      { name: 'Dumbbell Row một tay', sets: mult, reps: '12 lần mỗi tay', note: 'Giữ thân người song song ổn định' },
      { name: 'Rowing / Jump Rope Cardio', sets: 3, reps: '4 phút', note: 'Nhịp độ vừa phải giúp tăng sức bền' },
    ];
  }

  const markdown = `### Phân tích lộ trình cho **${studentName}**
- **Mục tiêu:** ${goal || 'Cải thiện thể lực toàn diện'}
- **Trình độ & Tần suất:** ${level} · ${sessionsPerWeek} buổi/tuần · ${durationMins} phút/buổi
- **Dựa trên lịch sử tập:** ${historySummary}
${healthNotes ? `- **Lưu ý thể trạng / chấn thương:** ${healthNotes}` : ''}

**Chiến lược đề xuất:** ${focusSummary}

**Khuyến nghị dinh dưỡng & hồi phục:** Bổ sung đủ 1.6g–2g protein/kg thể trọng mỗi ngày, uống 500ml nước trước buổi tập 45 phút và ngủ tối thiểu 7 tiếng để cơ bắp hồi phục tối ưu.`;

  return { title, level, durationWeeks: 4, goal, exercises, markdown };
}

export default function CoachAiRecommendPage() {
  const { classes, bookings, users, attendanceRecords, trainingResults, saveWorkoutPlan } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  const [form] = Form.useForm();
  const [loading, setLoading] = useState(false);
  const [suggestion, setSuggestion] = useState(null);
  const [applied, setApplied] = useState(false);

  const myClasses = useMemo(() => classes.filter((c) => c.coachId === user?.id), [classes, user]);

  const myStudents = useMemo(() => {
    const myClassIds = myClasses.map((c) => c.id);
    const memberIds = new Set(
      bookings
        .filter((b) => myClassIds.includes(b.classId) && b.status === 'Confirmed')
        .map((b) => b.memberId)
    );
    return users.filter((u) => memberIds.has(u.id));
  }, [myClasses, bookings, users]);

  const selectedStudentId = Form.useWatch('studentId', form);

  const selectedStudent = useMemo(
    () => myStudents.find((s) => s.id === selectedStudentId) || myStudents[0] || null,
    [myStudents, selectedStudentId]
  );

  const studentHistorySummary = useMemo(() => {
    if (!selectedStudent) return 'Chưa có lịch sử tập luyện.';
    const att = attendanceRecords.flatMap((a) =>
      (a.records || []).filter((r) => r.memberId === selectedStudent.id)
    );
    const present = att.filter((x) => x.status === 'Present' || x.status === 'Late').length;
    const latestRes = trainingResults.find((r) => r.memberId === selectedStudent.id);
    const attStr = att.length > 0 ? `Chuyên cần ${present}/${att.length} buổi gần nhất` : 'Học viên mới';
    const resStr = latestRes
      ? `Buổi gần nhất hoàn thành ${latestRes.completionRate}% (${latestRes.progressStatus}, ${latestRes.caloriesBurned} kcal)`
      : 'Chưa có dữ liệu chỉ số buổi tập';
    return `${attStr}; ${resStr}.`;
  }, [selectedStudent, attendanceRecords, trainingResults]);

  // Tự động điền thông tin khi chọn học viên
  useEffect(() => {
    if (myStudents.length > 0 && !form.getFieldValue('studentId')) {
      form.setFieldsValue({
        studentId: myStudents[0].id,
        goal: myStudents[0].goal || 'Tăng cường thể lực toàn thân',
        level: 'Trung bình',
        durationMins: 60,
        sessionsPerWeek: 3,
      });
    }
  }, [myStudents, form]);

  const handleStudentChange = (studentId) => {
    const st = myStudents.find((s) => s.id === studentId);
    if (st) {
      form.setFieldsValue({ goal: st.goal || 'Cải thiện thể lực toàn diện' });
    }
    setApplied(false);
  };

  const handleGenerate = async () => {
    try {
      const values = await form.validateFields();
      const student = myStudents.find((s) => s.id === values.studentId);
      setLoading(true);
      setApplied(false);

      if (!ENV.USE_MOCK) {
        try {
          const res = await axiosClient.post(
            '/ai/workout-recommendation',
            { ...values, historySummary: studentHistorySummary },
            { timeout: 30000 }
          );
          setSuggestion({
            ...(res?.data || res),
            targetId: student?.id,
            targetName: student?.fullName,
          });
          setLoading(false);
          notify.success('AI đã tạo xong gợi ý bài tập cá nhân hóa!');
          return;
        } catch (apiErr) {
          // Nếu BE chưa triển khai /api/v1/ai/workout-recommendation (404), fallback sang bộ gợi ý thông minh dùng dữ liệu thật từ DB
          if (apiErr?.status && apiErr.status !== 404 && apiErr.status !== 503) {
            setLoading(false);
            notify.error(apiErr.message || 'Không thể kết nối dịch vụ AI.');
            return;
          }
        }
      }

      // Tạo gợi ý bài tập cá nhân hóa từ mục tiêu, trình độ và lịch sử thật của học viên
      const generated = buildSmartRecommendation({
        studentName: student?.fullName || 'Học viên',
        goal: values.goal,
        level: values.level,
        durationMins: values.durationMins,
        sessionsPerWeek: values.sessionsPerWeek,
        healthNotes: values.healthNotes,
        historySummary: studentHistorySummary,
      });
      setSuggestion({ ...generated, targetId: student?.id, targetName: student?.fullName });
      setLoading(false);
      notify.success('AI đã tạo xong gợi ý bài tập cá nhân hóa!');
    } catch {
      setLoading(false);
    }
  };

  const handleApplyToPlan = async () => {
    if (!suggestion) return;
    const res = await saveWorkoutPlan(
      {
        coachId: user.id,
        coachName: user.fullName,
        title: suggestion.title,
        scope: 'Individual',
        targetId: suggestion.targetId,
        targetName: suggestion.targetName,
        level: suggestion.level,
        durationWeeks: suggestion.durationWeeks || 4,
        goal: suggestion.goal,
        exercises: suggestion.exercises,
      },
      `${user.fullName} (Coach + AI)`
    );
    if (res && res.ok === false) {
      notify.error(res.message || 'Lưu giáo án AI thất bại.');
      return;
    }
    setApplied(true);
    notify.success(`Đã áp dụng giáo án AI vào Kế hoạch tập luyện của ${suggestion.targetName}!`);
  };

  return (
    <div>
      <PageHeader
        title="AI Gợi ý bài tập cho học viên"
        subtitle="Phân tích tự động mục tiêu, trình độ và lịch sử tập luyện để đề xuất giáo án phù hợp nhất"
      />

      <Row gutter={[20, 20]}>
        {/* Cột trái: Form cấu hình đầu vào AI */}
        <Col xs={24} lg={10}>
          <Card
            title={
              <span className="flex items-center gap-2 font-bold text-slate-900">
                <Target className="h-5 w-5 text-emerald-500" />
                Hồ sơ đầu vào cho AI
              </span>
            }
            className="rounded-2xl border-slate-200/80 shadow-sm"
          >
            <Form form={form} layout="vertical">
              <Form.Item
                name="studentId"
                label="Chọn học viên"
                rules={[{ required: true, message: 'Chọn học viên cần gợi ý' }]}
              >
                <Select
                  onChange={handleStudentChange}
                  options={myStudents.map((s) => ({
                    value: s.id,
                    label: `${s.fullName} (${s.phone})`,
                  }))}
                />
              </Form.Item>

              {selectedStudent && (
                <Alert
                  type="info"
                  showIcon
                  className="mb-4 rounded-xl text-xs"
                  message="Lịch sử tập luyện tự động trích xuất"
                  description={studentHistorySummary}
                />
              )}

              <Form.Item
                name="goal"
                label="Mục tiêu tập luyện"
                rules={[{ required: true, message: 'Nhập mục tiêu tập luyện' }]}
              >
                <Input.TextArea rows={2} placeholder="VD: Giảm 5kg mỡ, tăng sức bền, phục hồi đau lưng..." />
              </Form.Item>

              <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
                <Form.Item name="level" label="Trình độ" rules={[{ required: true }]}>
                  <Select
                    options={[
                      { value: 'Cơ bản', label: 'Cơ bản' },
                      { value: 'Trung bình', label: 'Trung bình' },
                      { value: 'Nâng cao', label: 'Nâng cao' },
                    ]}
                  />
                </Form.Item>
                <Form.Item name="sessionsPerWeek" label="Buổi / tuần" rules={[{ required: true }]}>
                  <InputNumber className="w-full" min={1} max={7} />
                </Form.Item>
                <Form.Item name="durationMins" label="Phút / buổi" rules={[{ required: true }]}>
                  <InputNumber className="w-full" min={20} max={150} step={15} />
                </Form.Item>
              </div>

              <Form.Item name="healthNotes" label="Lưu ý chấn thương / thiết bị (tùy chọn)">
                <Input placeholder="VD: Tránh nhảy cao do đau gối nhẹ, có sẵn tạ đơn..." />
              </Form.Item>

              <Button
                type="primary"
                size="large"
                block
                loading={loading}
                icon={<Wand2 className="h-4 w-4" />}
                onClick={handleGenerate}
                className="h-11 font-semibold"
              >
                {loading ? 'AI đang phân tích dữ liệu học viên...' : 'Tạo gợi ý bài tập bằng AI'}
              </Button>
            </Form>
          </Card>
        </Col>

        {/* Cột phải: Kết quả AI gợi ý */}
        <Col xs={24} lg={14}>
          <Card
            title={
              <span className="flex items-center gap-2 font-bold text-slate-900">
                <Sparkles className="h-5 w-5 text-emerald-500" />
                Giáo án AI đề xuất
              </span>
            }
            extra={
              suggestion && (
                <div className="flex items-center gap-2">
                  {applied ? (
                    <Button
                      type="primary"
                      ghost
                      icon={<CheckCircle2 className="h-4 w-4" />}
                      onClick={() => navigate('/coach/plans')}
                    >
                      Xem trong Kế hoạch tập
                    </Button>
                  ) : (
                    <Button
                      type="primary"
                      icon={<ClipboardCheck className="h-4 w-4" />}
                      onClick={handleApplyToPlan}
                    >
                      Áp dụng vào Kế hoạch tập
                    </Button>
                  )}
                </div>
              )
            }
            className="min-h-[460px] rounded-2xl border-slate-200/80 shadow-sm"
          >
            {loading ? (
              <div className="flex h-80 flex-col items-center justify-center gap-3 text-slate-500">
                <Spin size="large" />
                <p className="text-sm font-medium">Đang tổng hợp mục tiêu, trình độ và lịch sử tập luyện...</p>
              </div>
            ) : !suggestion ? (
              <div className="flex h-80 items-center justify-center">
                <Empty description="Chọn học viên bên trái và bấm 'Tạo gợi ý bài tập bằng AI' để xem lộ trình đề xuất" />
              </div>
            ) : (
              <div className="space-y-4">
                <div className="prose prose-sm max-w-none rounded-xl bg-emerald-50/50 p-4 text-slate-700">
                  <ReactMarkdown>{suggestion.markdown}</ReactMarkdown>
                </div>

                <Divider className="my-3" />

                <div>
                  <h4 className="mb-3 flex items-center gap-2 text-sm font-bold text-slate-900">
                    <Dumbbell className="h-4 w-4 text-emerald-500" />
                    Chi tiết bài tập trong buổi ({suggestion.exercises.length} bài)
                  </h4>
                  <div className="space-y-2.5">
                    {suggestion.exercises.map((ex, idx) => (
                      <div
                        key={idx}
                        className="flex flex-col justify-between gap-2 rounded-xl border border-slate-200 bg-white p-3.5 sm:flex-row sm:items-center"
                      >
                        <div>
                          <p className="font-bold text-slate-900">
                            {idx + 1}. {ex.name}
                          </p>
                          <p className="mt-0.5 text-xs text-slate-500">{ex.note}</p>
                        </div>
                        <Tag color="green" className="m-0 self-start font-semibold sm:self-center">
                          {ex.sets} hiệp × {ex.reps}
                        </Tag>
                      </div>
                    ))}
                  </div>
                </div>
              </div>
            )}
          </Card>
        </Col>
      </Row>
    </div>
  );
}
