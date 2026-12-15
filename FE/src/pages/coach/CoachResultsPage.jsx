import { useMemo, useState } from 'react';
import {
  Button,
  Card,
  DatePicker,
  Form,
  Input,
  InputNumber,
  Modal,
  Progress,
  Rate,
  Select,
  Slider,
  Table,
  Tag,
} from 'antd';
import dayjs from 'dayjs';
import { Award, Flame, Pencil, Plus, Search, TrendingUp } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import StatCard from '@/components/common/StatCard';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ENV } from '@/config/env';
import { buildResultRoster, resultOptions } from '@/utils/resultRoster';
import { formatDate } from '@/utils/format';
import { notify } from '@/utils/notify';

const PROGRESS_COLORS = {
  'Vượt mục tiêu': 'green',
  'Đúng tiến độ': 'blue',
  'Cần cố gắng': 'orange',
};

export default function CoachResultsPage() {
  const { trainingResults, classes, bookings, users, saveTrainingResult } = useData();
  const { user } = useAuth();

  const [keyword, setKeyword] = useState('');
  const [studentFilter, setStudentFilter] = useState('ALL');
  const [modalOpen, setModalOpen] = useState(false);
  const [editingResult, setEditingResult] = useState(null);
  const [saving, setSaving] = useState(false);
  const [form] = Form.useForm();

  const memberId = Form.useWatch('memberId', form);
  const classId = Form.useWatch('classId', form);
  const myClasses = useMemo(() => {
    const coachId = user?.employeeId ?? user?.id;
    return classes.filter((c) => coachId != null && (c.coachId === coachId ||
      c.raw?.coaches?.some((coach) => (coach.coachId ?? coach.employeeId) === coachId)));
  }, [classes, user]);
  const roster = useMemo(() => buildResultRoster(myClasses, bookings, users), [myClasses, bookings, users]);
  const options = useMemo(() => resultOptions(roster, memberId, classId), [roster, memberId, classId]);

  const myStudents = useMemo(() => {
    const myClassIds = myClasses.map((c) => c.id);
    const memberIds = new Set(
      bookings
        .filter((b) => myClassIds.includes(b.classId) && b.status === 'Confirmed')
        .map((b) => b.memberId)
    );
    if (!ENV.USE_MOCK) {
      return users.filter((u) => u.role === 'Member' || memberIds.has(u.id));
    }
    return users.filter((u) => memberIds.has(u.id));
  }, [myClasses, bookings, users]);

  const myResults = useMemo(() => {
    return trainingResults.filter((r) => {
      if (ENV.USE_MOCK) {
        if (r.coachId !== user?.id) return false;
      } else if (r.coachId && user?.id && r.coachId !== user.id && r.coachId !== user?.employeeId) {
        return false;
      }
      if (studentFilter !== 'ALL' && r.memberId !== studentFilter) return false;
      if (keyword.trim()) {
        const q = keyword.trim().toLowerCase();
        const hit =
          r.memberName?.toLowerCase().includes(q) ||
          r.className?.toLowerCase().includes(q) ||
          r.metrics?.toLowerCase().includes(q) ||
          r.feedback?.toLowerCase().includes(q);
        if (!hit) return false;
      }
      return true;
    });
  }, [trainingResults, user, studentFilter, keyword]);

  const avgCompletion = useMemo(() => {
    if (myResults.length === 0) return 0;
    return Math.round(myResults.reduce((s, r) => s + (r.completionRate || 0), 0) / myResults.length);
  }, [myResults]);

  const avgCalories = useMemo(() => {
    if (myResults.length === 0) return 0;
    return Math.round(myResults.reduce((s, r) => s + (r.caloriesBurned || 0), 0) / myResults.length);
  }, [myResults]);

  const openCreate = () => {
    setEditingResult(null);
    form.resetFields();
    form.setFieldsValue({
      date: dayjs(),
      durationMins: 60,
      caloriesBurned: 450,
      completionRate: 90,
      progressStatus: 'Đúng tiến độ',
      rating: 4,
    });
    setModalOpen(true);
  };

  const openEdit = (record) => {
    setEditingResult(record);
    form.setFieldsValue({
      ...record,
      date: record.date ? dayjs(record.date) : dayjs(),
    });
    setModalOpen(true);
  };

  const handleSave = async () => {
    try {
      const values = await form.validateFields();
      const member = roster.members.get(values.memberId);
      const cls = roster.classes.get(values.classId);
      if (!member || !cls?.members.has(values.memberId)) {
        form.setFields([{ name: 'classId', errors: ['Học viên không có đăng ký hợp lệ trong lớp này. Vui lòng chọn lại.'] }]);
        return;
      }

      setSaving(true);
      const res = await saveTrainingResult(
        {
          ...(editingResult || {}),
          ...values,
          date: values.date ? values.date.format('YYYY-MM-DD') : dayjs().format('YYYY-MM-DD'),
          coachId: user.id,
          coachName: user.fullName,
          memberName: member?.fullName || editingResult?.memberName || 'Học viên',
          className: cls?.name || editingResult?.className || 'Lớp tập',
        },
        `${user.fullName} (Coach)`
      );
      if (res && !res.ok) {
        notify.error(res.message || 'Lưu kết quả buổi tập thất bại.');
        return;
      }
      notify.success(
        editingResult
          ? 'Đã cập nhật kết quả & nhận xét!'
          : `Đã ghi nhận kết quả buổi tập cho ${member?.fullName || 'học viên'}!`
      );
      setModalOpen(false);
    } catch {
      // validation error
    } finally {
      setSaving(false);
    }
  };

  const columns = [
    {
      title: 'Ngày & Học viên',
      key: 'student',
      width: 175,
      render: (_, r) => (
        <div>
          <p className="font-semibold text-slate-900">{r.memberName}</p>
          <p className="text-xs text-slate-500">{formatDate(r.date)}</p>
          <Tag color="cyan" className="mt-1 m-0 text-[11px]">
            {r.className}
          </Tag>
        </div>
      ),
    },
    {
      title: 'Kết quả & Hoàn thành',
      key: 'metrics',
      render: (_, r) => (
        <div>
          <p className="text-sm font-medium text-slate-800">{r.metrics}</p>
          <p className="mt-0.5 text-xs text-slate-500">
            <strong>{r.durationMins} phút</strong> ·{' '}
            <strong className="text-amber-600">{r.caloriesBurned} kcal</strong> · Hoàn thành{' '}
            <strong className="text-emerald-600">{r.completionRate}%</strong>
          </p>
          <Progress percent={r.completionRate} size="small" showInfo={false} strokeColor="#10b981" className="max-w-[180px]" />
        </div>
      ),
    },
    {
      title: 'Đánh giá & Nhận xét của HLV',
      key: 'feedback',
      render: (_, r) => (
        <div>
          <div className="mb-1 flex flex-wrap items-center gap-2">
            <Tag color={PROGRESS_COLORS[r.progressStatus] || 'blue'} className="m-0">
              {r.progressStatus}
            </Tag>
            <Rate disabled value={r.rating} className="text-xs" />
          </div>
          <p className="text-xs text-slate-600">{r.feedback}</p>
        </div>
      ),
    },
    ...(ENV.USE_MOCK
      ? [
          {
            title: 'Sửa',
            key: 'actions',
            align: 'right',
            width: 75,
            render: (_, r) => (
              <Button size="small" icon={<Pencil className="h-3.5 w-3.5" />} onClick={() => openEdit(r)} />
            ),
          },
        ]
      : []),
  ];

  return (
    <div>
      <PageHeader
        title="Kết quả tập luyện & Đánh giá tiến độ"
        subtitle="Ghi nhận kết quả sau mỗi buổi tập, đánh giá tiến độ và gửi nhận xét chi tiết tới học viên"
        extra={
          <Button type="primary" size="large" icon={<Plus className="h-4 w-4" />} onClick={openCreate}>
            Ghi nhận kết quả buổi tập
          </Button>
        }
      />

      <div className="mb-6 grid grid-cols-1 gap-4 sm:grid-cols-3">
        <StatCard
          title="Số buổi đã ghi nhận"
          value={myResults.length}
          subtitle="Có nhận xét gửi tới học viên"
          icon={Award}
          accent="indigo"
        />
        <StatCard
          title="Mức hoàn thành trung bình"
          value={`${avgCompletion}%`}
          subtitle="Tỷ lệ hoàn thành giáo án buổi tập"
          icon={TrendingUp}
          accent="emerald"
        />
        <StatCard
          title="Calo tiêu thụ TB / buổi"
          value={`${avgCalories} kcal`}
          subtitle="Dựa trên các buổi đã ghi nhận"
          icon={Flame}
          accent="amber"
        />
      </div>

      <Card className="rounded-2xl border-slate-200/80 shadow-sm">
        <div className="mb-4 flex flex-col gap-3 sm:flex-row">
          <Input
            allowClear
            prefix={<Search className="h-4 w-4 text-slate-400" />}
            placeholder="Tìm theo học viên, chỉ số hoặc nhận xét..."
            value={keyword}
            onChange={(e) => setKeyword(e.target.value)}
            className="flex-1"
          />
          <Select
            value={studentFilter}
            onChange={setStudentFilter}
            style={{ width: 220 }}
            options={[
              { value: 'ALL', label: 'Tất cả học viên' },
              ...myStudents.map((s) => ({ value: s.id, label: s.fullName })),
            ]}
          />
        </div>

        <Table
          rowKey="id"
          columns={columns}
          dataSource={myResults}
          pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
          scroll={{ x: 'max-content' }}
        />
      </Card>

      <Modal
        open={modalOpen}
        title={editingResult ? 'Chỉnh sửa kết quả & đánh giá' : 'Ghi nhận kết quả buổi tập & Đánh giá tiến độ'}
        onCancel={() => setModalOpen(false)}
        onOk={handleSave}
        confirmLoading={saving}
        okText="Lưu kết quả & Gửi nhận xét"
        cancelText="Hủy"
        width={620}
      >
        <Form form={form} layout="vertical" className="mt-4">
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <Form.Item name="memberId" label="Học viên" rules={[{ required: true, message: 'Chọn học viên' }]}>
              <Select
                allowClear showSearch optionFilterProp="label"
                placeholder="Chọn học viên"
                notFoundContent="Không có học viên phù hợp"
                options={options.students.map((s) => ({ value: s.id, label: s.fullName }))}
              />
            </Form.Item>
            <Form.Item name="classId" label="Lớp học" rules={[{ required: true, message: 'Chọn lớp' }]}>
              <Select
                allowClear showSearch optionFilterProp="label"
                placeholder="Chọn lớp học"
                notFoundContent="Không có lớp phù hợp"
                options={options.classes.map((c) => ({
                  value: c.id,
                  label: c.code ? c.name + ' · ' + c.code : c.name,
                }))}
              />
            </Form.Item>
            <Form.Item name="date" label="Ngày tập" rules={[{ required: true }]}>
              <DatePicker format="DD/MM/YYYY" className="w-full" />
            </Form.Item>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <Form.Item name="durationMins" label="Thời lượng tập (phút)" rules={[{ required: true }]}>
              <InputNumber className="w-full" min={10} max={240} />
            </Form.Item>
            <Form.Item name="caloriesBurned" label="Calo tiêu thụ ước tính (kcal)" rules={[{ required: true }]}>
              <InputNumber className="w-full" min={50} max={2500} step={20} />
            </Form.Item>
          </div>

          <Form.Item name="completionRate" label="Mức độ hoàn thành giáo án buổi tập (%)">
            <Slider marks={{ 0: '0%', 50: '50%', 80: '80%', 100: '100%' }} />
          </Form.Item>

          <Form.Item
            name="metrics"
            label="Chỉ số đạt được sau buổi tập"
            rules={[{ required: true, message: 'Nhập kết quả / chỉ số buổi tập' }]}
          >
            <Input placeholder="VD: Squat 50kg x 10, Plank 75 giây, nhịp tim hồi phục tốt" />
          </Form.Item>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <Form.Item name="progressStatus" label="Đánh giá tiến độ" rules={[{ required: true }]}>
              <Select
                options={[
                  { value: 'Vượt mục tiêu', label: 'Vượt mục tiêu' },
                  { value: 'Đúng tiến độ', label: 'Đúng tiến độ' },
                  { value: 'Cần cố gắng', label: 'Cần cố gắng' },
                ]}
              />
            </Form.Item>
            <Form.Item name="rating" label="Chấm điểm buổi tập">
              <Rate />
            </Form.Item>
          </div>

          <Form.Item
            name="feedback"
            label="Nhận xét chi tiết của HLV (sẽ gửi thông báo cho học viên)"
            rules={[{ required: true, message: 'Nhập nhận xét cho học viên' }]}
          >
            <Input.TextArea rows={3} placeholder="Ghi nhận điểm mạnh, kỹ thuật cần cải thiện cho buổi tiếp theo..." />
          </Form.Item>
        </Form>
      </Modal>
    </div>
  );
}
