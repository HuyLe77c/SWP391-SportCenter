import dayjs from 'dayjs';
import { addPlanTerm, termOptions, termLabel, classLabel } from '@/utils/plan';
import { useState } from 'react';
import {
  Button,
  Card,
  Form,
  Input,
  InputNumber,
  Modal,
  Pagination,
  Segmented,
  Select,
  Space,
  Switch,
  Table,
  Tag,
} from 'antd';
import { Calendar, CheckCircle2, CreditCard, LayoutGrid, List, Pencil, Plus, Users } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { formatVND } from '@/utils/format';
import { notify } from '@/utils/notify';

export default function ManagerPackagesPage() {
  const { packages, savePackage, togglePackageStatus } = useData();
  const { user } = useAuth();

  const [viewMode, setViewMode] = useState('cards');
  const [page, setPage] = useState(1);
  const [modalOpen, setModalOpen] = useState(false);
  const [editingPkg, setEditingPkg] = useState(null);
  const [saving, setSaving] = useState(false);
  const [form] = Form.useForm();

  const openCreate = () => {
    setEditingPkg(null);
    form.resetFields();
    form.setFieldsValue({ term: 'Month', priority: 1, maxClassesPerWeek: 5, status: 'Active' });
    setModalOpen(true);
  };

  const openEdit = (pkg) => {
    setEditingPkg(pkg);
    form.setFieldsValue({ ...pkg, term: pkg.term ?? 'Legacy', priority: pkg.priority ?? 1 });
    setModalOpen(true);
  };

  const handleSave = async () => {
    try {
      const values = await form.validateFields();
      const today = dayjs().startOf('day');
      values.durationDays = values.term === 'Legacy' ? editingPkg.durationDays : addPlanTerm(today, values).diff(today, 'day');
      setSaving(true);
      const res = await savePackage(editingPkg ? { ...editingPkg, ...values } : values, `${user?.fullName} (${user?.role})`);
      if (res && !res.ok) {
        notify.error(res.message || 'Lưu gói thành viên thất bại.');
        return;
      }
      notify.success(editingPkg ? 'Đã cập nhật gói thành viên!' : 'Đã tạo gói thành viên mới!');
      setModalOpen(false);
    } catch {
      // validation error
    } finally {
      setSaving(false);
    }
  };

  const handleToggle = async (pkg) => {
    const res = await togglePackageStatus(pkg.id, `${user?.fullName} (${user?.role})`);
    if (res && !res.ok) {
      notify.error(res.message || 'Cập nhật trạng thái gói thất bại.');
      return;
    }
    notify.success(
      pkg.status === 'Active' ? `Đã tạm ngưng bán "${pkg.name}"` : `Đã mở bán lại "${pkg.name}"`
    );
  };

  const columns = [
    {
      title: 'Tên gói tập',
      dataIndex: 'name',
      key: 'name',
      render: (name, r) => (
        <div>
          <p className="font-semibold text-slate-900">{name}</p>
          <p className="max-w-xs truncate text-xs text-slate-500">{r.description}</p>
        </div>
      ),
    },
    {
      title: 'Giá gói',
      dataIndex: 'price',
      key: 'price',
      width: 135,
      render: (v) => <span className="font-bold text-emerald-600">{formatVND(v)}</span>,
    },
    {
      title: 'Thời hạn',
      dataIndex: 'durationDays',
      key: 'durationDays',
      width: 95,
      render: (_, pkg) => <Tag color="blue">{termLabel(pkg)}</Tag>,
    },
    {
      title: 'Bậc',
      dataIndex: 'priority',
      render: (priority) => priority ?? 1,
    },
    {
      title: 'Lớp/tuần',
      dataIndex: 'maxClassesPerWeek',
      key: 'maxClassesPerWeek',
      width: 115,
      render: classLabel,
    },
    {
      title: 'Hội viên',
      dataIndex: 'activeMembers',
      key: 'activeMembers',
      width: 85,
      render: (n) => <span className="font-semibold">{n}</span>,
    },
    {
      title: 'Mở bán',
      dataIndex: 'status',
      key: 'status',
      width: 80,
      render: (status, r) => (
        <Switch checked={status === 'Active'} onChange={() => handleToggle(r)} />
      ),
    },
    {
      title: 'Thao tác',
      key: 'actions',
      align: 'center',
      width: 110,
      render: (_, r) => (
        <Button size="small" icon={<Pencil className="h-3.5 w-3.5" />} onClick={() => openEdit(r)}>
          Sửa
        </Button>
      ),
    },
  ];

  return (
    <div>
      <PageHeader
        title="Quản lý Gói thành viên & Giá gói"
        subtitle="Thiết lập giá, bậc gói, thời hạn và quyền lợi hội viên"
        extra={
          <Space>
            <Segmented
              value={viewMode}
              onChange={setViewMode}
              options={[
                { value: 'cards', icon: <LayoutGrid className="h-4 w-4" />, label: 'Thẻ' },
                { value: 'table', icon: <List className="h-4 w-4" />, label: 'Bảng' },
              ]}
            />
            <Button type="primary" size="large" icon={<Plus className="h-4 w-4" />} onClick={openCreate}>
              Thêm gói mới
            </Button>
          </Space>
        }
      />

      {viewMode === 'cards' ? (
        <>
          <div className="grid grid-cols-1 gap-5 md:grid-cols-2 xl:grid-cols-3">
            {packages
              .slice(
                (Math.min(page, Math.max(1, Math.ceil(packages.length / 6))) - 1) * 6,
                Math.min(page, Math.max(1, Math.ceil(packages.length / 6))) * 6
              )
              .map((pkg) => {
            const isActive = pkg.status === 'Active';
            return (
              <Card
                key={pkg.id}
                styles={{ body: { display: 'flex', flexDirection: 'column', flex: 1 } }}
                className={`flex min-w-0 flex-col rounded-2xl border shadow-sm transition hover:shadow-md ${
                  isActive ? 'border-slate-200/90 bg-white' : 'border-dashed border-slate-300 bg-slate-50/70 opacity-85'
                }`}
              >
                <div className="flex-1">
                  <div className="flex items-start justify-between gap-2">
                    <div className="flex min-w-0 items-center gap-2.5">
                      <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-emerald-50 text-emerald-600">
                        <CreditCard className="h-5 w-5" />
                      </div>
                      <div className="min-w-0">
                        <h3 className="truncate text-base font-bold text-slate-900" title={pkg.name}>{pkg.name}</h3>
                        <Tag color={isActive ? 'green' : 'default'} className="mt-0.5 text-[11px]">
                          {isActive ? 'Đang mở bán' : 'Tạm ngưng'}
                        </Tag>
                      </div>
                    </div>
                    <Switch checked={isActive} onChange={() => handleToggle(pkg)} />
                  </div>

                  <div className="my-5 rounded-xl bg-slate-50 p-4">
                    <p className="text-3xl font-extrabold tracking-tight text-emerald-600">
                      {formatVND(pkg.price)}
                    </p>
                    <div className="mt-2 flex flex-col gap-2 text-xs text-slate-600">
                      <span className="flex items-center gap-1">
                        <Calendar className="h-3.5 w-3.5 text-sky-500" />
                        Bậc {pkg.priority ?? 1} · Thời hạn: <strong>{termLabel(pkg)}</strong>
                      </span>
                      <span className="flex items-center gap-1">
                        <CheckCircle2 className="h-3.5 w-3.5 text-emerald-500" />
                        {classLabel(pkg.maxClassesPerWeek, pkg)}
                      </span>
                    </div>
                  </div>

                  <p className="min-h-[44px] break-words text-sm text-slate-600">{pkg.description}</p>
                </div>

                <div className="mt-5 flex items-center justify-between gap-2 border-t border-slate-100 pt-4">
                  <span className="flex items-center gap-1.5 text-xs font-medium text-slate-500">
                    <Users className="h-4 w-4 text-slate-400" />
                    {pkg.activeMembers} hội viên đang sử dụng
                  </span>
                  <Button size="small" icon={<Pencil className="h-3.5 w-3.5" />} onClick={() => openEdit(pkg)}>
                    Sửa gói
                  </Button>
                </div>
              </Card>
            );
          })}
          </div>
          {packages.length > 0 && (
            <Pagination
              simple
              current={Math.min(page, Math.max(1, Math.ceil(packages.length / 6)))}
              pageSize={6}
              total={packages.length}
              showSizeChanger={false}
              onChange={setPage}
            />
          )}
        </>
      ) : (
        <Card className="rounded-2xl border-slate-200/80 shadow-sm">
          <Table
            rowKey="id"
            columns={columns}
            dataSource={packages}
            pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
            scroll={{ x: 'max-content' }}
          />
        </Card>
      )}

      <Modal
        open={modalOpen}
        title={editingPkg ? `Chỉnh sửa gói: ${editingPkg.name}` : 'Tạo gói thành viên mới'}
        onCancel={() => setModalOpen(false)}
        onOk={handleSave}
        confirmLoading={saving}
        okText="Lưu gói tập"
        cancelText="Hủy"
      >
        <Form form={form} layout="vertical" className="mt-4">
          <Form.Item
            name="name"
            label="Tên gói thành viên"
            rules={[{ required: true, message: 'Vui lòng nhập tên gói' }]}
          >
            <Input placeholder="VD: Gói Basic 1 tháng" />
          </Form.Item>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <Form.Item
              name="price"
              label="Giá gói (VNĐ)"
              rules={[{ required: true, message: 'Vui lòng nhập giá gói' }]}
            >
              <InputNumber
                className="w-full"
                min={0}
                step={50000}
                formatter={(v) => `${v}`.replace(/\B(?=(\d{3})+(?!\d))/g, ',')}
                parser={(v) => v.replace(/,/g, '')}
                placeholder="1,490,000"
              />
            </Form.Item>

            <Form.Item
              name="term"
              label="Thời hạn"
              rules={[{ required: true, message: 'Chọn thời hạn' }]}
            >
              <Select options={editingPkg && (!editingPkg.term || editingPkg.term === 'Legacy')
                ? [{ value: 'Legacy', label: termLabel(editingPkg) + ' (hiện tại)' }, ...termOptions]
                : termOptions} />
            </Form.Item>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <Form.Item
              name="maxClassesPerWeek"
              label="Số buổi học tối đa / tuần"
              rules={[{ required: !editingPkg?.totalClasses || editingPkg.maxClassesPerWeek != null }]}
              extra={editingPkg?.totalClasses ? 'Đổi hạn mức tuần vẫn giữ tổng lượt trong kỳ. 99 bỏ giới hạn tuần. 0 chuyển sang chỉ tập gym.' : '0 = chỉ tập gym · 99 = không giới hạn'}
            >
              <InputNumber className="w-full" min={0} max={Math.max(99, editingPkg?.maxClassesPerWeek ?? 0)} precision={0} />
            </Form.Item>

            <Form.Item name="status" label="Trạng thái mở bán">
              <Select
                options={[
                  { value: 'Active', label: 'Đang mở bán' },
                  { value: 'Inactive', label: 'Tạm ngưng' },
                ]}
              />
            </Form.Item>
          </div>

          <Form.Item
            name="priority"
            label="Bậc gói (Priority)"
            rules={[{ required: true, message: 'Nhập bậc gói' }]}
            extra="Số lớn hơn là bậc cao hơn. Chỉ được nâng cấp lên bậc cao hơn."
          >
            <InputNumber className="w-full" min={1} max={2147483647} precision={0} />
          </Form.Item>
          {packages.some((p) => p.id !== editingPkg?.id) && (
            <div className="mb-4 max-h-24 overflow-y-auto text-sm">
              {packages.filter((p) => p.id !== editingPkg?.id)
                .map((p) => <Tag key={p.id} className="mb-1">Bậc {p.priority ?? 1} · {p.name}</Tag>)}
            </div>
          )}

          <Form.Item
            name="description"
            label="Mô tả quyền lợi"
            rules={[{ required: true, message: 'Nhập mô tả gói tập' }]}
          >
            <Input.TextArea rows={3} placeholder="Mô tả các bộ môn, tiện ích đi kèm..." />
          </Form.Item>
        </Form>
      </Modal>
    </div>
  );
}
