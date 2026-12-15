import ProfilePayment from '@/components/payment/ProfilePayment';
import { addPlanTerm, termLabel } from '@/utils/plan';
import { useMemo, useState } from 'react';
import dayjs from 'dayjs';
import {
  Alert,
  Avatar,
  Button,
  Card,
  Descriptions,
  Drawer,
  Form,
  Input,
  Modal,
  Popconfirm,
  Select,
  Space,
  Table,
  Tabs,
  Tag,
  Tooltip,
} from 'antd';
import { Eye, Lock, Pencil, Plus, Search, Unlock, UserCheck, UserX, Users } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import StatCard from '@/components/common/StatCard';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ROLES, ROLE_META } from '@/constants/roles';
import { exportToCsv, formatDate, formatVND } from '@/utils/format';
import { notify } from '@/utils/notify';

export default function ManagerUsersPage() {
  const { collectionErrors = [], refreshFromApi, users, packages, saveUser, toggleUserStatus } = useData();
  const { user: currentUser } = useAuth();

  const [roleFilter, setRoleFilter] = useState('ALL');
  const [statusFilter, setStatusFilter] = useState('ALL');
  const [keyword, setKeyword] = useState('');
  const [modalOpen, setModalOpen] = useState(false);
  const [editingUser, setEditingUser] = useState(null);
  const [detailUser, setDetailUser] = useState(null);
  const [payment, setPayment] = useState(null);
  const [saving, setSaving] = useState(false);
  const [form] = Form.useForm();

  const selectedRole = Form.useWatch('role', form);
  const selectedPlanId = Form.useWatch('membershipPlanId', form);

  const selectedPlan = useMemo(
    () => packages.find((p) => p.id === selectedPlanId) || null,
    [packages, selectedPlanId]
  );

  const computedExpiryText = useMemo(() => {
    if (editingUser?.membershipExpiry && editingUser?.membershipPlanId === selectedPlanId) {
      return dayjs(editingUser.membershipExpiry).utcOffset(420).format('HH:mm DD/MM/YYYY');
    }
    if (!selectedPlan) return 'Tự động tính khi chọn gói';
    return addPlanTerm(dayjs(), selectedPlan).format('HH:mm DD/MM/YYYY');
  }, [editingUser, selectedPlanId, selectedPlan]);

  // Không cho phép Manager tạo thêm Manager khác hoặc nâng role người khác lên Manager
  const assignableRoles = useMemo(
    () => [ROLES.MEMBER, ROLES.COACH, ROLES.RECEPTIONIST],
    []
  );

  const filteredUsers = useMemo(() => {
    return users.filter((u) => {
      if (roleFilter !== 'ALL' && u.role !== roleFilter) return false;
      if (statusFilter !== 'ALL' && u.status !== statusFilter) return false;
      if (keyword.trim()) {
        const q = keyword.trim().toLowerCase();
        const hit =
          u.fullName?.toLowerCase().includes(q) ||
          u.email?.toLowerCase().includes(q) ||
          u.phone?.toLowerCase().includes(q);
        if (!hit) return false;
      }
      return true;
    });
  }, [users, roleFilter, statusFilter, keyword]);

  const counts = useMemo(
    () => ({
      total: users.length,
      members: users.filter((u) => u.role === ROLES.MEMBER).length,
      coaches: users.filter((u) => u.role === ROLES.COACH).length,
      locked: users.filter((u) => u.status === 'Locked').length,
    }),
    [users]
  );

  const openCreateModal = () => {
    setEditingUser(null);
    form.resetFields();
    form.setFieldsValue({ role: ROLES.MEMBER, status: 'Active' });
    setModalOpen(true);
  };

  const openEditModal = (record) => {
    setEditingUser(record);
    form.setFieldsValue({
      ...record,
      membershipPlanId: ['Active', 'Suspended', 'Scheduled'].includes(record.membershipStatus) ? record.membershipPlanId : undefined,
    });
    setModalOpen(true);
  };

  const handleSubmit = async () => {
    try {
      const values = await form.validateFields();
      const { membershipPlanId, ...profile } = values;
      const matchedPlan = packages.find((p) => p.id === membershipPlanId);
      const submitPayload = { ...(editingUser || {}), ...profile };
      setSaving(true);
      const res = await saveUser(submitPayload, `${currentUser?.fullName} (${currentUser?.role})`);
      if (res && !res.ok) {
        notify.error(res.message || 'Lưu tài khoản thất bại.');
        return;
      }
      if (res?.warning) {
        notify.warning(res.warning);
      } else {
        notify.success(editingUser ? 'Đã cập nhật thông tin tài khoản!' : 'Đã thêm tài khoản mới thành công!');
      }
      const memberId = res?.data?.memberId || editingUser?.memberId || res?.data?.id;
      if (matchedPlan && values.role === ROLES.MEMBER && memberId &&
          !['Active', 'Suspended', 'Scheduled'].includes(editingUser?.membershipStatus)) {
        setPayment({ memberId, name: values.fullName, plan: matchedPlan });
      }
      setModalOpen(false);
      form.resetFields();
    } catch {
      // form validation error
    } finally {
      setSaving(false);
    }
  };

  const isSelfUser = (record) =>
    Boolean(record) &&
    (record.id === currentUser?.id || (record.userId && record.userId === currentUser?.userId));

  const isProtectedManager = (record) => record?.role === ROLES.MANAGER;

  const handleToggleLock = async (record) => {
    if (isSelfUser(record)) {
      notify.warning('Không thể tự khóa tài khoản đang đăng nhập.');
      return;
    }
    if (isProtectedManager(record)) {
      notify.warning('Không được phép khóa tài khoản Quản lý Trung tâm khác.');
      return;
    }
    const res = await toggleUserStatus(record.id, `${currentUser?.fullName} (${currentUser?.role})`);
    if (res && !res.ok) {
      notify.error(res.message || 'Cập nhật trạng thái thất bại.');
      return;
    }
    notify.success(
      record.status === 'Active'
        ? `Đã khóa tài khoản ${record.fullName}`
        : `Đã mở khóa tài khoản ${record.fullName}`
    );
  };

  const columns = [
    {
      title: 'Họ và tên',
      dataIndex: 'fullName',
      key: 'fullName',
      render: (name, record) => (
        <div className="flex items-center gap-3">
          <Avatar style={{ backgroundColor: ROLE_META[record.role]?.color || '#10b981' }}>
            {record.avatar || name?.charAt(0)}
          </Avatar>
          <div>
            <p className="font-semibold text-slate-900">{name}</p>
            <p className="text-xs text-slate-500">{record.email}</p>
          </div>
        </div>
      ),
    },
    {
      title: 'Số điện thoại',
      dataIndex: 'phone',
      key: 'phone',
    },
    {
      title: 'Vai trò',
      dataIndex: 'role',
      key: 'role',
      render: (role) => (
        <Tag color={ROLE_META[role]?.tagColor || 'default'} className="font-medium">
          {ROLE_META[role]?.label || role}
        </Tag>
      ),
    },
    {
      title: 'Gói tập / Chuyên môn',
      key: 'info',
      render: (_, record) => {
        if (record.role === ROLES.MEMBER) {
          return record.membershipPackage ? (
            <div>
              <p className="text-sm font-medium text-slate-800">{record.membershipPackage}</p>
              <p className="text-xs text-slate-500">{record.membershipExpiry ? 'Hết hiệu lực lúc ' + dayjs(record.membershipExpiry).utcOffset(420).format('HH:mm DD/MM/YYYY') : 'Chưa rõ hạn gói'}</p>
            </div>
          ) : (
            <span className="text-xs text-slate-400">Chưa đăng ký gói</span>
          );
        }
        if (record.role === ROLES.COACH) {
          return <Tag color="cyan">{record.specialty || 'Huấn luyện chung'}</Tag>;
        }
        return <span className="text-xs text-slate-400">Nhân sự trung tâm</span>;
      },
    },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      key: 'status',
      render: (status) => (
        <Tag color={status === 'Active' ? 'green' : 'red'}>
          {status === 'Active' ? 'Đang hoạt động' : 'Đã khóa'}
        </Tag>
      ),
    },
    {
      title: 'Thao tác',
      key: 'actions',
      align: 'center',
      width: 230,
      render: (_, record) => (
        <Space size="small">
          <Button
            size="small"
            icon={<Eye className="h-3.5 w-3.5" />}
            onClick={() => setDetailUser(record)}
          >
            Xem
          </Button>
          <Button
            size="small"
            icon={<Pencil className="h-3.5 w-3.5" />}
            onClick={() => openEditModal(record)}
          >
            Sửa
          </Button>
          {isProtectedManager(record) || isSelfUser(record) ? (
            <Tooltip
              title={
                isSelfUser(record)
                  ? 'Không thể tự khóa tài khoản đang đăng nhập'
                  : 'Không được phép khóa tài khoản Quản lý Trung tâm'
              }
            >
              <Button size="small" disabled icon={<Lock className="h-3.5 w-3.5" />}>
                Khóa
              </Button>
            </Tooltip>
          ) : (
            <Popconfirm
              title={record.status === 'Active' ? 'Khóa tài khoản này?' : 'Mở khóa tài khoản này?'}
              description="Tài khoản bị khóa sẽ không thể đăng nhập hệ thống."
              onConfirm={() => handleToggleLock(record)}
              okText="Xác nhận"
              cancelText="Hủy"
              okButtonProps={{ danger: record.status === 'Active' }}
            >
              <Button
                size="small"
                danger={record.status === 'Active'}
                icon={record.status === 'Active' ? <Lock className="h-3.5 w-3.5" /> : <Unlock className="h-3.5 w-3.5" />}
              >
                {record.status === 'Active' ? 'Khóa' : 'Mở'}
              </Button>
            </Popconfirm>
          )}
        </Space>
      ),
    },
  ];

  const tabItems = [
    { key: 'ALL', label: `Tất cả (${users.length})` },
    { key: ROLES.MEMBER, label: `Thành viên (${counts.members})` },
    { key: ROLES.COACH, label: `Huấn luyện viên (${counts.coaches})` },
    {
      key: ROLES.RECEPTIONIST,
      label: `Lễ tân (${users.filter((u) => u.role === ROLES.RECEPTIONIST).length})`,
    },
    {
      key: ROLES.MANAGER,
      label: `Quản lý (${users.filter((u) => u.role === ROLES.MANAGER).length})`,
    },
  ];

  if (["users","employees","memberships"].some(key => collectionErrors.includes(key))) {
    return <div role="alert">Không tải đủ dữ liệu. <Button onClick={() => refreshFromApi()}>Thử lại</Button></div>;
  }

  return (
    <div>
      <PageHeader
        title="Quản lý Thành viên, HLV & Nhân viên"
        subtitle="Quản lý toàn bộ tài khoản thành viên, huấn luyện viên và nhân sự trung tâm"
        extra={
          <div className="flex gap-2">
          <Button size="large" disabled={!filteredUsers.length} onClick={() => exportToCsv(
            'SportHub_Tai-khoan_' + dayjs().format('YYYY-MM-DD_HHmm') + '.csv',
            ['STT', 'Họ tên', 'Vai trò', 'Trạng thái', 'Gói thành viên', 'Hạn gói'],
            filteredUsers.map((u, i) => [i + 1, u.fullName, ROLE_META[u.role]?.label || u.role,
              u.status === 'Active' ? 'Hoạt động' : 'Đã khóa', u.membershipPackage || '', formatDate(u.membershipExpiry)])
          )}>Xuất CSV</Button>
          <Button type="primary" size="large" icon={<Plus className="h-4 w-4" />} onClick={openCreateModal}>
            Thêm tài khoản
          </Button>
          </div>
        }
      />

      <div className="mb-6 grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <StatCard title="Tổng tài khoản" value={counts.total} subtitle="Tất cả 4 vai trò" icon={Users} accent="indigo" />
        <StatCard title="Hội viên / Học viên" value={counts.members} subtitle="Đang tham gia trung tâm" icon={UserCheck} accent="blue" />
        <StatCard title="Huấn luyện viên" value={counts.coaches} subtitle="Phụ trách các bộ môn" icon={Users} accent="emerald" />
        <StatCard title="Tài khoản bị khóa" value={counts.locked} subtitle="Cần kiểm tra / mở khóa" icon={UserX} accent="rose" />
      </div>

      <Card className="rounded-2xl border-slate-200/80 shadow-sm">
        <Tabs activeKey={roleFilter} onChange={setRoleFilter} items={tabItems} className="mb-2" />

        <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <Input
            allowClear
            prefix={<Search className="h-4 w-4 text-slate-400" />}
            placeholder="Tìm theo họ tên, email hoặc số điện thoại..."
            value={keyword}
            onChange={(e) => setKeyword(e.target.value)}
            className="sm:max-w-sm"
          />
          <Select
            value={statusFilter}
            onChange={setStatusFilter}
            style={{ width: 180 }}
            options={[
              { value: 'ALL', label: 'Tất cả trạng thái' },
              { value: 'Active', label: 'Đang hoạt động' },
              { value: 'Locked', label: 'Đã khóa' },
            ]}
          />
        </div>

        <Table
          rowKey="id"
          columns={columns}
          dataSource={filteredUsers}
          pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
          scroll={{ x: 760 }}
        />
      </Card>

      {/* Modal Thêm / Sửa tài khoản */}
      <Modal
        open={modalOpen}
        title={editingUser ? `Chỉnh sửa: ${editingUser.fullName}` : 'Thêm tài khoản mới'}
        onCancel={() => setModalOpen(false)}
        onOk={handleSubmit}
        confirmLoading={saving}
        okText={editingUser ? 'Lưu thay đổi' : 'Tạo tài khoản'}
        cancelText="Hủy"
        width={560}
      >
        <Form form={form} layout="vertical" className="mt-4">
          {!editingUser && (
            <Alert
              type="info"
              showIcon
              className="mb-4 rounded-xl text-xs"
              message="Cơ chế mật khẩu ban đầu (theo API Backend hiện tại)"
              description="Backend hiện tự sinh mật khẩu ngẫu nhiên và gửi link đặt mật khẩu qua email cho tài khoản mới (API tạo nhân viên/hội viên chưa hỗ trợ truyền mật khẩu trực tiếp)."
            />
          )}

          <Form.Item
            name="fullName"
            label="Họ và tên"
            rules={[
              { required: !editingUser, message: 'Vui lòng nhập họ tên' },
              { min: 2, message: 'Họ và tên tối thiểu 2 ký tự' },
            ]}
          >
            <Input placeholder="Nguyễn Văn A" />
          </Form.Item>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <Form.Item
              name="email"
              label="Email"
              rules={[
                { required: !editingUser, message: 'Vui lòng nhập email' },
                { type: 'email', message: 'Email không hợp lệ' },
              ]}
            >
              <Input placeholder="email@sporthub.vn" />
            </Form.Item>

            <Form.Item
              name="phone"
              label="Số điện thoại"
              rules={[
                { required: !editingUser, message: 'Vui lòng nhập số điện thoại' },
                {
                  pattern: /^(0|\+84)\d{9}$/,
                  message: 'SĐT gồm 10 chữ số bắt đầu bằng 0 (VD: 0901234567)',
                },
              ]}
            >
              <Input placeholder="0901234567" maxLength={12} />
            </Form.Item>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <Form.Item
              name="role"
              label="Vai trò hệ thống"
              rules={[{ required: !editingUser, message: 'Chọn vai trò' }]}
              tooltip={
                editingUser && !editingUser.userId
                  ? 'Hội viên vãng lai chưa có tài khoản đăng nhập nên chưa thể đổi vai trò'
                  : undefined
              }
            >
              <Select
                disabled={
                  isSelfUser(editingUser) ||
                  isProtectedManager(editingUser) ||
                  Boolean(editingUser && !editingUser.userId)
                }
                options={(editingUser?.role === ROLES.MANAGER ? [ROLES.MANAGER] : assignableRoles).map((r) => ({
                  value: r,
                  label: ROLE_META[r].label,
                }))}
              />
            </Form.Item>

            <Form.Item name="status" label="Trạng thái">
              <Select
                disabled={isSelfUser(editingUser) || isProtectedManager(editingUser)}
                options={[
                  { value: 'Active', label: 'Đang hoạt động' },
                  { value: 'Locked', label: 'Đã khóa' },
                ]}
              />
            </Form.Item>
          </div>

          {selectedRole === ROLES.COACH && (
            <Form.Item name="specialty" label="Chuyên môn huấn luyện">
              <Input placeholder="VD: Gym & CrossFit, Yoga & Pilates..." />
            </Form.Item>
          )}

          {selectedRole === ROLES.MEMBER && (
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <Form.Item name="membershipPlanId" label="Gói thành viên" extra="Lưu hồ sơ không thu tiền. Gói mới cần xác nhận riêng.">
                <Select
                  allowClear
                  disabled={Boolean(editingUser?.membershipPlanId && ['Active', 'Suspended', 'Scheduled'].includes(editingUser?.membershipStatus))}
                  placeholder="Chọn gói thành viên (tùy chọn)"
                  options={packages
                    .filter((p) => p.status === 'Active' || p.id === editingUser?.membershipPlanId)
                    .map((p) => ({
                      value: p.id,
                      label: `${p.name} · ${termLabel(p)} · ${formatVND(p.price)}`,
                    }))}
                />
              </Form.Item>
              <Form.Item label="Ngày hết hạn dự kiến (tự động)">
                <Input value={computedExpiryText} readOnly disabled />
              </Form.Item>
              <Form.Item name="goal" label="Mục tiêu tập luyện" className="sm:col-span-2">
                <Input.TextArea rows={2} placeholder="VD: Giảm cân, tăng cơ, phục hồi thể lực..." />
              </Form.Item>
            </div>
          )}
        </Form>
      </Modal>

      {payment && <ProfilePayment intent={payment} onClose={() => setPayment(null)} />}

      {/* Drawer xem chi tiết */}
      <Drawer
        open={Boolean(detailUser)}
        onClose={() => setDetailUser(null)}
        title="Chi tiết tài khoản"
        width={480}
      >
        {detailUser && (
          <div className="space-y-5">
            <div className="flex items-center gap-4 rounded-2xl bg-slate-50 p-4 dark:bg-[#141822]">
              <Avatar size={56} style={{ backgroundColor: ROLE_META[detailUser.role]?.color || '#10b981' }}>
                {detailUser.avatar}
              </Avatar>
              <div>
                <h3 className="text-lg font-bold text-slate-900 dark:text-white">{detailUser.fullName}</h3>
                <Tag color={ROLE_META[detailUser.role]?.tagColor} className="mt-1">
                  {ROLE_META[detailUser.role]?.label}
                </Tag>
              </div>
            </div>

            <Descriptions column={1} bordered size="small" labelStyle={{ width: 145, whiteSpace: 'nowrap' }}>
              <Descriptions.Item label="Email">
                <span className="break-all">{detailUser.email}</span>
              </Descriptions.Item>
              <Descriptions.Item label="Số điện thoại">{detailUser.phone}</Descriptions.Item>
              <Descriptions.Item label="Trạng thái">
                <Tag color={detailUser.status === 'Active' ? 'green' : 'red'}>
                  {detailUser.status === 'Active' ? 'Đang hoạt động' : 'Đã khóa'}
                </Tag>
              </Descriptions.Item>
              {detailUser.role === ROLES.COACH && (
                <Descriptions.Item label="Chuyên môn">{detailUser.specialty || '—'}</Descriptions.Item>
              )}
              {detailUser.role === ROLES.MEMBER && (
                <>
                  <Descriptions.Item label="Gói thành viên">
                    {detailUser.membershipPackage || 'Chưa đăng ký'}
                  </Descriptions.Item>
                  <Descriptions.Item label="Hạn sử dụng">
                    {formatDate(detailUser.membershipExpiry)}
                  </Descriptions.Item>
                  <Descriptions.Item label="Mục tiêu tập luyện">
                    {detailUser.goal || 'Chưa cập nhật'}
                  </Descriptions.Item>
                </>
              )}
            </Descriptions>
          </div>
        )}
      </Drawer>
    </div>
  );
}
