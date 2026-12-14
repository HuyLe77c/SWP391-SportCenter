import { useMemo, useState } from 'react';
import {
  Button,
  Card,
  Drawer,
  Empty,
  Form,
  Input,
  InputNumber,
  Modal,
  Pagination,
  Popconfirm,
  Radio,
  Segmented,
  Select,
  Space,
  Tag,
} from 'antd';
import {
  Calendar,
  ClipboardList,
  Dumbbell,
  Eye,
  MinusCircle,
  Pencil,
  Plus,
  Search,
  Sparkles,
  Trash2,
  User,
  Users,
} from 'lucide-react';
import { useNavigate } from 'react-router-dom';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ENV } from '@/config/env';
import { notify } from '@/utils/notify';

export default function CoachPlansPage() {
  const { workoutPlans, classes, bookings, users, saveWorkoutPlan, deleteWorkoutPlan } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  const [scopeFilter, setScopeFilter] = useState('ALL');
  const [keyword, setKeyword] = useState('');
  const [page, setPage] = useState(1);
  const [modalOpen, setModalOpen] = useState(false);
  const [editingPlan, setEditingPlan] = useState(null);
  const [detailPlan, setDetailPlan] = useState(null);
  const [saving, setSaving] = useState(false);
  const [form] = Form.useForm();
  const scopeWatch = Form.useWatch('scope', form);

  const myClasses = useMemo(() => classes.filter((c) => c.coachId === user?.id), [classes, user]);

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

  const myPlans = useMemo(() => {
    return workoutPlans.filter((p) => {
      if (p.coachId && user?.id && p.coachId !== user.id && p.coachId !== user?.employeeId) return false;
      if (scopeFilter !== 'ALL' && p.scope !== scopeFilter) return false;
      if (keyword.trim()) {
        const q = keyword.trim().toLowerCase();
        const hit =
          p.title?.toLowerCase().includes(q) ||
          p.targetName?.toLowerCase().includes(q) ||
          p.goal?.toLowerCase().includes(q);
        if (!hit) return false;
      }
      return true;
    });
  }, [workoutPlans, user, scopeFilter, keyword]);

  const openCreateModal = () => {
    setEditingPlan(null);
    form.resetFields();
    form.setFieldsValue({
      scope: 'Individual',
      targetId: myStudents[0]?.id,
      level: 'Trung bình',
      durationWeeks: 4,
      exercises: [{ name: '', sets: 3, reps: '12 lần', note: '' }],
    });
    setModalOpen(true);
  };

  const openEditModal = (plan) => {
    setEditingPlan(plan);
    form.setFieldsValue({
      ...plan,
      exercises: plan.exercises?.length ? plan.exercises : [{ name: '', sets: 3, reps: '12 lần', note: '' }],
    });
    setModalOpen(true);
  };

  const handleSave = async () => {
    try {
      const values = await form.validateFields();
      const targetName =
        values.scope === 'Class'
          ? myClasses.find((c) => c.id === values.targetId)?.name || 'Cả lớp'
          : myStudents.find((s) => s.id === values.targetId)?.fullName || 'Học viên';

      setSaving(true);
      const res = await saveWorkoutPlan(
        {
          ...(editingPlan || {}),
          ...values,
          coachId: user.id,
          coachName: user.fullName,
          targetName,
        },
        `${user.fullName} (Coach)`
      );
      if (res && !res.ok) {
        notify.error(res.message || 'Lưu kế hoạch tập luyện thất bại.');
        return;
      }
      if (res?.warning) {
        notify.warning(res.warning);
      } else {
        notify.success(
          editingPlan ? 'Đã cập nhật kế hoạch tập luyện!' : `Đã tạo kế hoạch tập cho ${targetName}!`
        );
      }
      setModalOpen(false);
    } catch {
      // form validation
    } finally {
      setSaving(false);
    }
  };

  return (
    <div>
      <PageHeader
        title="Kế hoạch tập luyện (Workout Plans)"
        subtitle="Thiết kế giáo án bài tập chi tiết cho từng học viên cá nhân hoặc cho cả lớp phụ trách"
        extra={
          <Space>
            <Button icon={<Sparkles className="h-4 w-4" />} onClick={() => navigate('/coach/ai-recommend')}>
              Dùng AI gợi ý
            </Button>
            <Button type="primary" size="large" icon={<Plus className="h-4 w-4" />} onClick={openCreateModal}>
              Tạo kế hoạch mới
            </Button>
          </Space>
        }
      />

      {/* Filter Bar */}
      <Card className="mb-6 rounded-2xl border-slate-200/80 shadow-sm">
        <div className="flex flex-col gap-3 md:flex-row md:items-center md:justify-between">
          <Input
            allowClear
            prefix={<Search className="h-4 w-4 text-slate-400" />}
            placeholder="Tìm theo tên kế hoạch, học viên, lớp hoặc mục tiêu..."
            value={keyword}
            onChange={(e) => setKeyword(e.target.value)}
            className="md:max-w-md"
          />
          <Segmented
            value={scopeFilter}
            onChange={setScopeFilter}
            options={[
              { value: 'ALL', label: 'Tất cả' },
              { value: 'Individual', label: 'Cá nhân' },
              { value: 'Class', label: 'Cả lớp' },
            ]}
          />
        </div>
      </Card>

      {/* Plans Grid */}
      {myPlans.length === 0 ? (
        <Card className="rounded-2xl py-12">
          <Empty description="Chưa có kế hoạch tập luyện nào phù hợp">
            <Button type="primary" onClick={openCreateModal}>
              Tạo kế hoạch đầu tiên
            </Button>
          </Empty>
        </Card>
      ) : (
        <>
          <div className="grid grid-cols-1 gap-5 md:grid-cols-2">
            {myPlans
              .slice((Math.min(page, Math.max(1, Math.ceil(myPlans.length / 6))) - 1) * 6, Math.min(page, Math.max(1, Math.ceil(myPlans.length / 6))) * 6)
              .map((plan) => (
            <Card
              key={plan.id}
              className="flex flex-col justify-between rounded-2xl border-slate-200/90 shadow-sm transition hover:shadow-md"
            >
              <div>
                <div className="mb-3 flex items-center justify-between gap-2">
                  <Tag
                    color={plan.scope === 'Class' ? 'purple' : 'blue'}
                    className="m-0 flex items-center gap-1 font-semibold"
                  >
                    {plan.scope === 'Class' ? (
                      <>
                        <Users className="h-3.5 w-3.5" /> Cả lớp: {plan.targetName}
                      </>
                    ) : (
                      <>
                        <User className="h-3.5 w-3.5" /> Cá nhân: {plan.targetName}
                      </>
                    )}
                  </Tag>
                  <Tag color="green" className="m-0">
                    {plan.level}
                  </Tag>
                </div>

                <h3 className="text-lg font-bold text-slate-900">{plan.title}</h3>
                <p className="mt-1 text-sm text-slate-600">{plan.goal}</p>

                <div className="mt-3 flex flex-wrap gap-3 text-xs text-slate-500">
                  <span className="flex items-center gap-1">
                    <Calendar className="h-3.5 w-3.5 text-sky-500" /> Thời lượng: <strong>{plan.durationWeeks} tuần</strong>
                  </span>
                  <span className="flex items-center gap-1">
                    <Dumbbell className="h-3.5 w-3.5 text-emerald-500" /> <strong>{plan.exercises?.length || 0} bài tập</strong>
                  </span>
                </div>

                {/* Preview top 3 exercises */}
                <div className="mt-4 space-y-1.5 rounded-xl bg-slate-50 p-3">
                  {(plan.exercises || []).slice(0, 3).map((ex, idx) => (
                    <div key={idx} className="flex items-center justify-between text-xs">
                      <span className="font-medium text-slate-800">
                        {idx + 1}. {ex.name}
                      </span>
                      <span className="shrink-0 font-semibold text-emerald-600">
                        {ex.sets} hiệp × {ex.reps}
                      </span>
                    </div>
                  ))}
                  {(plan.exercises?.length || 0) > 3 && (
                    <p className="text-[11px] text-slate-400">
                      + {plan.exercises.length - 3} bài tập khác...
                    </p>
                  )}
                </div>
              </div>

              <div className="mt-4 flex items-center justify-between border-t border-slate-100 pt-3">
                <span className="text-xs text-slate-400">Ngày tạo: {plan.createdAt}</span>
                <Space size="small">
                  <Button size="small" icon={<Eye className="h-3.5 w-3.5" />} onClick={() => setDetailPlan(plan)}>
                    Chi tiết
                  </Button>
                  <Button size="small" icon={<Pencil className="h-3.5 w-3.5" />} onClick={() => openEditModal(plan)}>
                    Sửa
                  </Button>
                  <Popconfirm
                    title="Xóa kế hoạch tập luyện này?"
                    onConfirm={async () => {
                      const res = await deleteWorkoutPlan(plan.id, `${user.fullName} (Coach)`);
                      if (res?.ok !== false) {
                        notify.success(`Đã xóa kế hoạch "${plan.title}"`);
                      }
                    }}
                    okText="Xóa"
                    cancelText="Hủy"
                    okButtonProps={{ danger: true }}
                  >
                    <Button size="small" type="primary" danger icon={<Trash2 className="h-3.5 w-3.5" />} />
                  </Popconfirm>
                </Space>
              </div>
            </Card>
          ))}
          </div>
          <Pagination
            simple
            current={Math.min(page, Math.max(1, Math.ceil(myPlans.length / 6)))}
            pageSize={6}
            total={myPlans.length}
            showSizeChanger={false}
            onChange={setPage}
          />
        </>
      )}

      {/* Modal Tạo / Sửa kế hoạch */}
      <Modal
        open={modalOpen}
        destroyOnHidden
        title={editingPlan ? `Chỉnh sửa kế hoạch: ${editingPlan.title}` : 'Tạo kế hoạch tập luyện mới'}
        onCancel={() => setModalOpen(false)}
        onOk={handleSave}
        confirmLoading={saving}
        okText="Lưu kế hoạch"
        cancelText="Hủy"
        width={720}
      >
        <Form form={form} layout="vertical" className="mt-4">
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <Form.Item name="scope" label="Phạm vi áp dụng" rules={[{ required: true }]}>
              <Radio.Group
                optionType="button"
                buttonStyle="solid"
                disabled={Boolean(editingPlan && !ENV.USE_MOCK)}
                onChange={(e) => {
                  const val = e.target.value;
                  form.setFieldValue('targetId', val === 'Class' ? myClasses[0]?.id : myStudents[0]?.id);
                }}
              >
                <Radio.Button value="Individual">Cá nhân học viên</Radio.Button>
                <Radio.Button value="Class">Cho cả lớp học</Radio.Button>
              </Radio.Group>
            </Form.Item>

            <Form.Item
              name="targetId"
              label={scopeWatch === 'Class' ? 'Chọn lớp học (sẽ gán cho từng học viên đã ghi danh)' : 'Chọn học viên'}
              rules={[{ required: true, message: 'Vui lòng chọn đối tượng' }]}
            >
              <Select
                options={
                  scopeWatch === 'Class'
                    ? myClasses.map((c) => ({ value: c.id, label: c.name }))
                    : myStudents.map((s) => ({ value: s.id, label: `${s.fullName} — ${s.goal || 'Học viên'}` }))
                }
              />
            </Form.Item>
          </div>

          <Form.Item
            name="title"
            label="Tên kế hoạch tập luyện"
            rules={[{ required: true, message: 'Nhập tên kế hoạch' }]}
          >
            <Input placeholder="VD: Lộ trình Tăng Sức Mạnh & Core 6 Tuần" />
          </Form.Item>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <Form.Item name="level" label="Trình độ" rules={[{ required: true }]}>
              <Select
                options={[
                  { value: 'Cơ bản', label: 'Cơ bản' },
                  { value: 'Trung bình', label: 'Trung bình' },
                  { value: 'Nâng cao', label: 'Nâng cao' },
                ]}
              />
            </Form.Item>

            <Form.Item name="durationWeeks" label="Thời lượng (tuần)" rules={[{ required: true }]}>
              <InputNumber className="w-full" min={1} max={52} />
            </Form.Item>

            <Form.Item name="goal" label="Mục tiêu chính" rules={[{ required: true, message: 'Nhập mục tiêu' }]}>
              <Input placeholder="Giảm mỡ / Tăng cơ / Bền bỉ" />
            </Form.Item>
          </div>

          {/* Danh sách bài tập động */}
          <div className="mb-2 flex items-center justify-between">
            <span className="flex items-center gap-1.5 text-sm font-bold text-slate-800">
              <ClipboardList className="h-4 w-4 text-emerald-500" /> Danh sách bài tập chi tiết
            </span>
          </div>

          <Form.List name="exercises">
            {(fields, { add, remove }) => (
              <div className="space-y-2.5">
                {fields.map(({ key, name, ...restField }) => (
                  <div
                    key={key}
                    className="grid grid-cols-1 gap-2 rounded-xl border border-slate-200 bg-slate-50 p-3 sm:grid-cols-12 sm:items-center"
                  >
                    <Form.Item
                      {...restField}
                      name={[name, 'name']}
                      className="mb-0 sm:col-span-4"
                      rules={[{ required: true, message: 'Tên bài tập' }]}
                    >
                      <Input placeholder="Tên bài tập (VD: Squat)" />
                    </Form.Item>
                    <Form.Item
                      {...restField}
                      name={[name, 'sets']}
                      className="mb-0 sm:col-span-2"
                      rules={[{ required: true, message: 'Hiệp' }]}
                    >
                      <InputNumber className="w-full" min={1} max={20} placeholder="Hiệp" />
                    </Form.Item>
                    <Form.Item
                      {...restField}
                      name={[name, 'reps']}
                      className="mb-0 sm:col-span-2"
                      rules={[{ required: true, message: 'Lần/TG' }]}
                    >
                      <Input placeholder="12 lần / 60s" />
                    </Form.Item>
                    <Form.Item {...restField} name={[name, 'note']} className="mb-0 sm:col-span-3">
                      <Input placeholder="Lưu ý kỹ thuật" />
                    </Form.Item>
                    <div className="flex justify-end sm:col-span-1">
                      {fields.length > 1 && (
                        <Button
                          type="text"
                          danger
                          icon={<MinusCircle className="h-4 w-4" />}
                          onClick={() => remove(name)}
                        />
                      )}
                    </div>
                  </div>
                ))}
                <Button type="dashed" block icon={<Plus className="h-4 w-4" />} onClick={() => add({ sets: 3, reps: '12 lần' })}>
                  Thêm bài tập
                </Button>
              </div>
            )}
          </Form.List>
        </Form>
      </Modal>

      {/* Drawer xem chi tiết kế hoạch */}
      <Drawer
        open={Boolean(detailPlan)}
        onClose={() => setDetailPlan(null)}
        title={detailPlan?.title || 'Chi tiết kế hoạch tập'}
        width={520}
      >
        {detailPlan && (
          <div className="space-y-4">
            <div className="rounded-xl bg-slate-50 p-4 text-sm space-y-1.5">
              <p>
                <strong>Áp dụng cho:</strong> {detailPlan.targetName} (
                {detailPlan.scope === 'Class' ? 'Cả lớp' : 'Cá nhân'})
              </p>
              <p><strong>Mục tiêu:</strong> {detailPlan.goal}</p>
              <p><strong>Trình độ:</strong> {detailPlan.level} · <strong>Thời lượng:</strong> {detailPlan.durationWeeks} tuần</p>
            </div>

            <h4 className="font-bold text-slate-900">Danh sách bài tập ({detailPlan.exercises?.length || 0})</h4>
            <div className="space-y-2.5">
              {(detailPlan.exercises || []).map((ex, idx) => (
                <div key={idx} className="rounded-xl border border-slate-200 p-3.5">
                  <div className="flex items-center justify-between">
                    <span className="font-bold text-slate-900">
                      {idx + 1}. {ex.name}
                    </span>
                    <Tag color="green" className="m-0 font-semibold">
                      {ex.sets} hiệp × {ex.reps}
                    </Tag>
                  </div>
                  {ex.note && <p className="mt-1.5 text-xs text-slate-500">Lưu ý: {ex.note}</p>}
                </div>
              ))}
            </div>
          </div>
        )}
      </Drawer>
    </div>
  );
}
