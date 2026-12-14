import { useMemo, useState } from 'react';
import {
  Avatar,
  Button,
  Card,
  DatePicker,
  Descriptions,
  Drawer,
  Form,
  Input,
  Modal,
  Radio,
  Select,
  Space,
  Table,
  Tabs,
  Tag,
} from 'antd';
import dayjs from 'dayjs';
import { Bell, BookOpen, Eye, Search, Send, Sparkles, Target } from 'lucide-react';
import { useNavigate } from 'react-router-dom';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ENV } from '@/config/env';
import { formatDate } from '@/utils/format';
import { notify } from '@/utils/notify';

export default function CoachStudentsPage() {
  const {
    classes,
    bookings,
    users,
    attendanceRecords,
    trainingResults,
    workoutPlans,
    coachMessages,
    sendCoachMessage,
  } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  const [keyword, setKeyword] = useState('');
  const [classFilter, setClassFilter] = useState('ALL');
  const [detailStudent, setDetailStudent] = useState(null);
  const [msgModalOpen, setMsgModalOpen] = useState(false);
  const [form] = Form.useForm();
  const targetType = Form.useWatch('targetType', form);
  const msgCategory = Form.useWatch('category', form);

  const myClasses = useMemo(() => classes.filter((c) => c.coachId === user?.id), [classes, user]);

  // Danh sách học viên thuộc các lớp HLV phụ trách (và PT / /coaches/me/students ở chế độ Live)
  const studentsList = useMemo(() => {
    const myClassIds = myClasses.map((c) => c.id);
    const relevantBookings = bookings.filter(
      (b) => myClassIds.includes(b.classId) && b.status === 'Confirmed'
    );

    const memberMap = new Map();
    relevantBookings.forEach((b) => {
      const member = users.find((u) => u.id === b.memberId);
      const cls = myClasses.find((c) => c.id === b.classId);
      if (!member || !cls) return;
      if (!memberMap.has(member.id)) {
        memberMap.set(member.id, { ...member, enrolledClasses: [cls] });
      } else if (!memberMap.get(member.id).enrolledClasses.some((c) => c.id === cls.id)) {
        memberMap.get(member.id).enrolledClasses.push(cls);
      }
    });

    if (!ENV.USE_MOCK) {
      users.forEach((u) => {
        if (!memberMap.has(u.id)) {
          memberMap.set(u.id, { ...u, enrolledClasses: [] });
        }
      });
    }

    return Array.from(memberMap.values()).map((st) => {
      const beTotal = st.sessionCount ?? st.raw?.sessionCount ?? null;
      const beAttended = st.attendedCount ?? st.raw?.attendedCount ?? null;
      let attendanceRate = null;
      let totalSessions = 0;

      if (!ENV.USE_MOCK && beTotal != null) {
        totalSessions = Number(beTotal) || 0;
        const attendedNum = Number(beAttended) || 0;
        attendanceRate = totalSessions > 0 ? Math.round((attendedNum / totalSessions) * 100) : null;
      } else {
        const sessions = attendanceRecords.flatMap((s) =>
          (s.records || []).filter((r) => r.memberId === st.id)
        );
        const attended = sessions.filter((r) => r.status === 'Present' || r.status === 'Late').length;
        totalSessions = sessions.length;
        attendanceRate = sessions.length > 0 ? Math.round((attended / sessions.length) * 100) : null;
      }

      const latestResult = trainingResults.find((r) => r.memberId === st.id);
      return {
        ...st,
        attendanceRate,
        attendedSessions: beAttended != null ? Number(beAttended) : null,
        totalSessions,
        latestProgress: latestResult?.progressStatus || 'Chưa đánh giá',
      };
    });
  }, [myClasses, bookings, users, attendanceRecords, trainingResults]);

  const filteredStudents = useMemo(() => {
    return studentsList.filter((st) => {
      if (classFilter !== 'ALL' && !st.enrolledClasses.some((c) => c.id === classFilter)) return false;
      if (keyword.trim()) {
        const q = keyword.trim().toLowerCase();
        const hit =
          st.fullName?.toLowerCase().includes(q) ||
          st.phone?.toLowerCase().includes(q) ||
          st.goal?.toLowerCase().includes(q);
        if (!hit) return false;
      }
      return true;
    });
  }, [studentsList, classFilter, keyword]);

  const myMessages = useMemo(
    () => coachMessages.filter((m) => m.coachId === user?.id),
    [coachMessages, user]
  );

  const openSendModal = (student = null) => {
    form.resetFields();
    form.setFieldsValue({
      category: 'Homework',
      targetType: student ? 'Individual' : 'Class',
      targetId: student ? student.id : myClasses[0]?.id,
      dueDate: dayjs().add(3, 'day'),
    });
    setMsgModalOpen(true);
  };

  const handleSendMessage = async () => {
    try {
      const values = await form.validateFields();
      const targetName =
        values.targetType === 'Class'
          ? myClasses.find((c) => c.id === values.targetId)?.name || 'Cả lớp'
          : studentsList.find((s) => s.id === values.targetId)?.fullName || 'Học viên';

      const res = await sendCoachMessage(
        {
          coachId: user.id,
          coachName: user.fullName,
          targetType: values.targetType,
          targetId: values.targetId,
          targetName,
          category: values.category,
          title: values.title,
          content: values.content,
          dueDate: values.dueDate ? values.dueDate.format('YYYY-MM-DD') : '',
        },
        `${user.fullName} (Coach)`
      );

      if (res && res.ok === false) {
        notify.error(res.message || 'Gửi thông báo tới học viên thất bại.');
        return;
      }

      if (res?.warning) {
        notify.warning(res.warning);
      } else {
        notify.success(
          values.category === 'Homework'
            ? `Đã giao bài tập về nhà cho ${targetName}!`
            : `Đã gửi thông báo đến ${targetName}!`
        );
      }
      setMsgModalOpen(false);
    } catch {
      // validation error
    }
  };

  const studentColumns = [
    {
      title: 'Học viên & Lớp',
      dataIndex: 'fullName',
      key: 'fullName',
      render: (name, r) => (
        <div className="flex items-start gap-3">
          <Avatar style={{ backgroundColor: '#0ea5e9' }} className="shrink-0">
            {r.avatar}
          </Avatar>
          <div className="min-w-0">
            <p className="font-semibold text-slate-900">{name}</p>
            <p className="text-xs text-slate-500">{r.phone}</p>
            <div className="mt-1 flex flex-wrap gap-1">
              {r.enrolledClasses.map((c) => (
                <Tag key={c.id} color="cyan" className="m-0 text-[11px]">
                  {c.name}
                </Tag>
              ))}
            </div>
          </div>
        </div>
      ),
    },
    {
      title: 'Mục tiêu tập luyện',
      dataIndex: 'goal',
      key: 'goal',
      render: (g) => (
        <span className="flex items-center gap-1.5 text-sm text-slate-700">
          <Target className="h-3.5 w-3.5 shrink-0 text-emerald-500" />
          {g || 'Chưa cập nhật'}
        </span>
      ),
    },
    {
      title: 'Chuyên cần / Tiến độ',
      key: 'progress',
      width: 155,
      render: (_, r) => (
        <div className="space-y-1">
          {r.attendanceRate == null ? (
            <Tag color="default" className="m-0">
              Chưa có dữ liệu điểm danh
            </Tag>
          ) : (
            <Tag color={r.attendanceRate >= 80 ? 'green' : 'orange'} className="m-0">
              Chuyên cần: {r.attendanceRate}%
              {r.attendedSessions != null ? ` (${r.attendedSessions}/${r.totalSessions})` : ''}
            </Tag>
          )}
          <div>
            <Tag
              color={
                r.latestProgress === 'Vượt mục tiêu'
                  ? 'green'
                  : r.latestProgress === 'Đúng tiến độ'
                  ? 'blue'
                  : 'default'
              }
              className="m-0 text-[11px]"
            >
              {r.latestProgress}
            </Tag>
          </div>
        </div>
      ),
    },
    {
      title: 'Thao tác',
      key: 'actions',
      align: 'center',
      width: 185,
      render: (_, r) => (
        <Space size="small">
          <Button size="small" icon={<Eye className="h-3.5 w-3.5" />} onClick={() => setDetailStudent(r)}>
            Hồ sơ
          </Button>
          <Button
            size="small"
            type="primary"
            ghost
            icon={<Send className="h-3.5 w-3.5" />}
            onClick={() => openSendModal(r)}
          >
            Giao bài
          </Button>
        </Space>
      ),
    },
  ];

  const msgColumns = [
    {
      title: 'Loại',
      dataIndex: 'category',
      key: 'category',
      width: 135,
      render: (c) => (
        <Tag color={c === 'Homework' ? 'purple' : 'blue'}>
          {c === 'Homework' ? 'Bài tập về nhà' : 'Thông báo'}
        </Tag>
      ),
    },
    {
      title: 'Đối tượng nhận',
      dataIndex: 'targetName',
      key: 'targetName',
      render: (name, r) => (
        <span>
          <strong>{name}</strong>{' '}
          <Tag className="ml-1 text-[11px]">{r.targetType === 'Class' ? 'Cả lớp' : 'Cá nhân'}</Tag>
        </span>
      ),
    },
    {
      title: 'Tiêu đề & Nội dung',
      dataIndex: 'title',
      key: 'title',
      render: (t, r) => (
        <div>
          <p className="font-semibold text-slate-900">{t}</p>
          <p className="text-xs text-slate-500">{r.content}</p>
        </div>
      ),
    },
    {
      title: 'Hạn hoàn thành',
      dataIndex: 'dueDate',
      key: 'dueDate',
      width: 120,
      render: (d) => (d ? formatDate(d) : '—'),
    },
    {
      title: 'Ngày gửi',
      dataIndex: 'createdAt',
      key: 'createdAt',
      width: 135,
      render: (t) => <span className="font-mono text-xs text-slate-500">{t}</span>,
    },
  ];

  const studentPlans = detailStudent
    ? workoutPlans.filter(
        (p) =>
          (p.scope === 'Individual' && p.targetId === detailStudent.id) ||
          (p.scope === 'Class' && detailStudent.enrolledClasses.some((c) => c.id === p.targetId))
      )
    : [];

  return (
    <div>
      <PageHeader
        title="Học viên, Mục tiêu & Bài tập về nhà"
        subtitle="Xem thông tin cơ bản, mục tiêu tập luyện của học viên và gửi thông báo hoặc bài tập về nhà"
        extra={
          <Button type="primary" size="large" icon={<Send className="h-4 w-4" />} onClick={() => openSendModal(null)}>
            Gửi thông báo / Bài tập về nhà
          </Button>
        }
      />

      <Card className="rounded-2xl border-slate-200/80 shadow-sm">
        <Tabs
          items={[
            {
              key: 'students',
              label: (
                <span className="flex items-center gap-2">
                  <BookOpen className="h-4 w-4" /> Danh sách học viên ({studentsList.length})
                </span>
              ),
              children: (
                <>
                  <div className="mb-4 flex flex-col gap-3 sm:flex-row">
                    <Input
                      allowClear
                      prefix={<Search className="h-4 w-4 text-slate-400" />}
                      placeholder="Tìm theo tên học viên, SĐT hoặc mục tiêu..."
                      value={keyword}
                      onChange={(e) => setKeyword(e.target.value)}
                      className="flex-1"
                    />
                    <Select
                      value={classFilter}
                      onChange={setClassFilter}
                      style={{ width: 230 }}
                      options={[
                        { value: 'ALL', label: 'Tất cả lớp phụ trách' },
                        ...myClasses.map((c) => ({ value: c.id, label: c.name })),
                      ]}
                    />
                  </div>
                  <Table
                    rowKey="id"
                    columns={studentColumns}
                    dataSource={filteredStudents}
                    pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
                    scroll={{ x: 'max-content' }}
                  />
                </>
              ),
            },
            {
              key: 'messages',
              label: (
                <span className="flex items-center gap-2">
                  <Bell className="h-4 w-4" /> Thông báo & Bài tập đã gửi ({myMessages.length})
                </span>
              ),
              children: (
                <Table
                  rowKey="id"
                  columns={msgColumns}
                  dataSource={myMessages}
                  pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
                  scroll={{ x: 'max-content' }}
                />
              ),
            },
          ]}
        />
      </Card>

      {/* Drawer hồ sơ học viên */}
      <Drawer
        open={Boolean(detailStudent)}
        onClose={() => setDetailStudent(null)}
        title="Hồ sơ & Mục tiêu học viên"
        width={480}
        extra={
          <Button
            type="primary"
            size="small"
            icon={<Sparkles className="h-3.5 w-3.5" />}
            onClick={() => navigate('/coach/ai-recommend')}
          >
            AI Gợi ý bài tập
          </Button>
        }
      >
        {detailStudent && (
          <div className="space-y-5">
            <div className="flex items-center gap-4 rounded-2xl bg-slate-50 p-4">
              <Avatar size={56} style={{ backgroundColor: '#0ea5e9' }}>
                {detailStudent.avatar}
              </Avatar>
              <div>
                <h3 className="text-lg font-bold text-slate-900">{detailStudent.fullName}</h3>
                <p className="text-xs text-slate-500">{detailStudent.membershipPackage || 'Hội viên trung tâm'}</p>
              </div>
            </div>

            <Descriptions column={1} bordered size="small">
              <Descriptions.Item label="Email">{detailStudent.email}</Descriptions.Item>
              <Descriptions.Item label="Số điện thoại">{detailStudent.phone}</Descriptions.Item>
              <Descriptions.Item label="Hạn gói tập">{formatDate(detailStudent.membershipExpiry)}</Descriptions.Item>
              <Descriptions.Item label="Mục tiêu tập luyện">
                <strong className="text-emerald-700">{detailStudent.goal || 'Chưa cập nhật'}</strong>
              </Descriptions.Item>
              <Descriptions.Item label="Tỷ lệ chuyên cần">
                {detailStudent.attendanceRate == null ? (
                  <Tag color="default">Chưa có dữ liệu điểm danh</Tag>
                ) : (
                  <Tag color={detailStudent.attendanceRate >= 80 ? 'green' : 'orange'}>
                    {detailStudent.attendanceRate}%
                    {detailStudent.attendedSessions != null
                      ? ` (${detailStudent.attendedSessions}/${detailStudent.totalSessions} buổi)`
                      : ''}
                  </Tag>
                )}
              </Descriptions.Item>
            </Descriptions>

            <div>
              <h4 className="mb-2 text-sm font-bold text-slate-900">
                Kế hoạch tập đang áp dụng ({studentPlans.length})
              </h4>
              {studentPlans.length === 0 ? (
                <p className="text-xs text-slate-500">Chưa có kế hoạch tập luyện nào được gán.</p>
              ) : (
                <div className="space-y-2">
                  {studentPlans.map((p) => (
                    <div key={p.id} className="rounded-xl border border-slate-200 p-3">
                      <p className="text-sm font-bold text-slate-900">{p.title}</p>
                      <p className="text-xs text-slate-500">
                        {p.durationWeeks} tuần · {p.level} · {p.exercises?.length || 0} bài tập
                      </p>
                    </div>
                  ))}
                </div>
              )}
            </div>
          </div>
        )}
      </Drawer>

      {/* Modal Gửi thông báo / Bài tập về nhà */}
      <Modal
        open={msgModalOpen}
        title="Gửi thông báo hoặc Bài tập về nhà"
        onCancel={() => setMsgModalOpen(false)}
        onOk={handleSendMessage}
        okText="Gửi ngay"
        cancelText="Hủy"
        width={560}
      >
        <Form form={form} layout="vertical" className="mt-4">
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <Form.Item name="category" label="Loại nội dung" rules={[{ required: true }]}>
              <Radio.Group optionType="button" buttonStyle="solid">
                <Radio.Button value="Homework">Bài tập về nhà</Radio.Button>
                <Radio.Button value="Notice">Thông báo lớp</Radio.Button>
              </Radio.Group>
            </Form.Item>

            <Form.Item name="targetType" label="Phạm vi gửi" rules={[{ required: true }]}>
              <Radio.Group
                optionType="button"
                onChange={(e) => {
                  const nextType = e.target.value;
                  form.setFieldValue(
                    'targetId',
                    nextType === 'Class' ? myClasses[0]?.id : studentsList[0]?.id
                  );
                }}
              >
                <Radio.Button value="Individual">Cá nhân</Radio.Button>
                <Radio.Button value="Class">Cả lớp</Radio.Button>
              </Radio.Group>
            </Form.Item>
          </div>

          <Form.Item
            name="targetId"
            label={targetType === 'Class' ? 'Chọn lớp nhận' : 'Chọn học viên nhận'}
            rules={[{ required: true, message: 'Vui lòng chọn đối tượng nhận' }]}
          >
            <Select
              options={
                targetType === 'Class'
                  ? myClasses.map((c) => ({ value: c.id, label: c.name }))
                  : studentsList.map((s) => ({ value: s.id, label: `${s.fullName} — ${s.phone}` }))
              }
            />
          </Form.Item>

          <Form.Item
            name="title"
            label="Tiêu đề"
            rules={[{ required: true, message: 'Vui lòng nhập tiêu đề' }]}
          >
            <Input
              placeholder={
                msgCategory === 'Homework'
                  ? 'VD: Bài tập giãn cơ & Core 15 phút tại nhà'
                  : 'VD: Lưu ý chuẩn bị găng tay buổi tập Thứ 6'
              }
            />
          </Form.Item>

          <Form.Item
            name="content"
            label="Nội dung chi tiết"
            rules={[{ required: true, message: 'Vui lòng nhập nội dung' }]}
          >
            <Input.TextArea rows={3} placeholder="Mô tả chi tiết bài tập, số hiệp/lần hoặc lời nhắn..." />
          </Form.Item>

          {msgCategory === 'Homework' && (
            <Form.Item name="dueDate" label="Hạn hoàn thành">
              <DatePicker format="DD/MM/YYYY" className="w-full" />
            </Form.Item>
          )}
        </Form>
      </Modal>
    </div>
  );
}
