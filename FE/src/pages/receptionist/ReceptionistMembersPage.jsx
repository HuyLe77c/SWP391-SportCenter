import { useMemo, useState } from 'react';
import {
  Avatar,
  Button,
  Card,
  Descriptions,
  Drawer,
  Form,
  Input,
  Modal,
  Select,
  Space,
  Table,
  Tag,
} from 'antd';
import dayjs from 'dayjs';
import {
  AlertTriangle,
  CreditCard,
  Eye,
  Search,
  UserCheck,
  UserPlus,
  Users,
} from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import StatCard from '@/components/common/StatCard';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ROLES } from '@/constants/roles';
import { formatDate, formatVND } from '@/utils/format';
import { notify } from '@/utils/notify';

const PAY_METHODS = [
  { value: 'Tiền mặt', label: 'Tiền mặt tại quầy' },
  { value: 'Chuyển khoản QR', label: 'Chuyển khoản VietQR' },
  { value: 'VNPay', label: 'VNPay / Quẹt thẻ POS' },
  { value: 'Ví MoMo', label: 'Ví MoMo' },
];

export default function ReceptionistMembersPage() {
  const { users, packages, bookings, classes, transactions, saveUser, createTransaction } = useData();
  const { user: staff } = useAuth();
  const actorName = `${staff?.fullName || 'Lễ tân'} (${staff?.role || 'Receptionist'})`;

  const [keyword, setKeyword] = useState('');
  const [statusFilter, setStatusFilter] = useState('ALL');
  const [detailMember, setDetailMember] = useState(null);

  const [createOpen, setCreateOpen] = useState(false);
  const [renewMember, setRenewMember] = useState(null);
  const [createForm] = Form.useForm();
  const [renewForm] = Form.useForm();

  const activePackages = useMemo(
    () => packages.filter((p) => p.status === 'Active'),
    [packages]
  );

  const members = useMemo(() => {
    return users
      .filter((u) => u.role === ROLES.MEMBER)
      .map((m) => {
        const daysLeft = m.membershipExpiry
          ? dayjs(m.membershipExpiry).diff(dayjs().startOf('day'), 'day')
          : -1;
        return {
          ...m,
          daysLeft,
          isExpired: daysLeft < 0,
        };
      });
  }, [users]);

  const filteredMembers = useMemo(() => {
    return members.filter((m) => {
      if (statusFilter === 'ACTIVE' && m.isExpired) return false;
      if (statusFilter === 'EXPIRED' && !m.isExpired) return false;
      if (keyword.trim()) {
        const q = keyword.trim().toLowerCase();
        const hit =
          m.fullName?.toLowerCase().includes(q) ||
          m.phone?.toLowerCase().includes(q) ||
          m.email?.toLowerCase().includes(q) ||
          `hv-${String(m.id).padStart(3, '0')}`.includes(q);
        if (!hit) return false;
      }
      return true;
    });
  }, [members, statusFilter, keyword]);

  const stats = useMemo(
    () => ({
      total: members.length,
      valid: members.filter((m) => !m.isExpired).length,
      expired: members.filter((m) => m.isExpired).length,
    }),
    [members]
  );

  const openCreateModal = () => {
    createForm.resetFields();
    createForm.setFieldsValue({
      packageId: activePackages[1]?.id || activePackages[0]?.id,
      method: 'Chuyển khoản QR',
    });
    setCreateOpen(true);
  };

  const handleCreateMember = async () => {
    try {
      const values = await createForm.validateFields();
      const pkg = activePackages.find((p) => p.id === values.packageId);
      const savedRes = await saveUser(
        {
          fullName: values.fullName.trim(),
          email: values.email.trim(),
          phone: values.phone.trim(),
          goal: values.goal?.trim() || 'Cải thiện sức khỏe & thể lực',
          role: ROLES.MEMBER,
          status: 'Active',
        },
        actorName
      );

      if (savedRes && savedRes.ok === false) {
        notify.error(savedRes.message || 'Đăng ký hội viên thất bại.');
        return;
      }

      const created = savedRes?.data || savedRes;
      const createdMemberId = created?.memberId || created?.id;

      if (pkg && createdMemberId) {
        const txRes = await createTransaction(
          {
            memberId: createdMemberId,
            memberName: created?.fullName || values.fullName.trim(),
            packageId: pkg.id,
            itemName: `Đăng ký mới tại quầy: ${pkg.name}`,
            amount: pkg.price,
            method: values.method || 'Tiền mặt',
            status: 'Paid',
          },
          actorName
        );
        if (txRes && txRes.ok === false) {
          notify.warning(txRes.message || 'Đã tạo hội viên nhưng xuất hóa đơn gói chưa thành công.');
          setCreateOpen(false);
          return;
        }
      }

      notify.success(`Đã đăng ký hội viên "${values.fullName}" và kích hoạt gói tập thành công!`);
      setCreateOpen(false);
    } catch {
      // form validation
    }
  };

  const openRenewModal = (member) => {
    setRenewMember(member);
    renewForm.resetFields();
    const matchedPkg = activePackages.find((p) => p.name === member.membershipPackage);
    renewForm.setFieldsValue({
      packageId: matchedPkg?.id || activePackages[0]?.id,
      method: 'Chuyển khoản QR',
    });
  };

  const handleRenewSubmit = async () => {
    try {
      const values = await renewForm.validateFields();
      const pkg = activePackages.find((p) => p.id === values.packageId);
      if (!pkg || !renewMember) return;

      const txRes = await createTransaction(
        {
          memberId: renewMember.id,
          memberName: renewMember.fullName,
          packageId: pkg.id,
          itemName: `Gia hạn tại quầy: ${pkg.name}`,
          amount: pkg.price,
          method: values.method,
          status: 'Paid',
        },
        actorName
      );

      if (txRes && txRes.ok === false) {
        notify.error(txRes.message || 'Gia hạn gói tập thất bại.');
        return;
      }

      notify.success(
        `Đã gia hạn "${pkg.name}" cho ${renewMember.fullName} và xuất hóa đơn thành công!`
      );
      setRenewMember(null);
    } catch {
      // form validation
    }
  };

  const drawerClasses = useMemo(() => {
    if (!detailMember) return [];
    const bookedIds = bookings
      .filter((b) => b.memberId === detailMember.id && b.status === 'Confirmed')
      .map((b) => b.classId);
    return classes.filter((c) => bookedIds.includes(c.id));
  }, [detailMember, bookings, classes]);

  const drawerTxs = useMemo(() => {
    if (!detailMember) return [];
    return transactions.filter((t) => t.memberId === detailMember.id).slice(0, 5);
  }, [detailMember, transactions]);

  const columns = [
    {
      title: 'Hội viên',
      dataIndex: 'fullName',
      key: 'fullName',
      render: (name, r) => (
        <div className="flex items-center gap-3">
          <Avatar style={{ backgroundColor: r.isExpired ? '#BE123C' : '#0F766E' }}>
            {r.avatar || name?.charAt(0)}
          </Avatar>
          <div>
            <p className="font-semibold text-[#111827] dark:text-white">{name}</p>
            <p className="font-mono text-xs text-[#6B7280] dark:text-[#9CA3AF]">
              HV-{String(r.id).padStart(3, '0')} · {r.email}
            </p>
          </div>
        </div>
      ),
    },
    {
      title: 'Số điện thoại',
      dataIndex: 'phone',
      key: 'phone',
      width: 130,
      render: (p) => <span className="font-mono text-xs">{p || '—'}</span>,
    },
    {
      title: 'Gói tập & Ngày hết hạn',
      key: 'pkg',
      render: (_, r) => (
        <div>
          <p className="text-sm font-medium text-[#111827] dark:text-white">
            {r.membershipPackage || 'Chưa đăng ký gói'}
          </p>
          <p
            className={`text-xs ${
              r.isExpired
                ? 'font-semibold text-[#BE123C] dark:text-[#FB7185]'
                : 'text-[#6B7280] dark:text-[#9CA3AF]'
            }`}
          >
            Hạn: {formatDate(r.membershipExpiry)}
          </p>
        </div>
      ),
    },
    {
      title: 'Trạng thái gói',
      key: 'status',
      width: 145,
      render: (_, r) =>
        r.isExpired ? (
          <Tag color="red" className="font-semibold">
            Đã hết hạn
          </Tag>
        ) : r.daysLeft <= 7 ? (
          <Tag color="gold" className="font-semibold">
            Sắp hết ({r.daysLeft} ngày)
          </Tag>
        ) : (
          <Tag color="green" className="font-semibold">
            Còn {r.daysLeft} ngày
          </Tag>
        ),
    },
    {
      title: 'Thao tác tại quầy',
      key: 'actions',
      align: 'center',
      width: 210,
      render: (_, r) => (
        <Space size="small">
          <Button
            size="small"
            icon={<Eye className="h-3.5 w-3.5" />}
            onClick={() => setDetailMember(r)}
          >
            Chi tiết
          </Button>
          <Button
            size="small"
            type="primary"
            icon={<CreditCard className="h-3.5 w-3.5" />}
            onClick={() => openRenewModal(r)}
          >
            Gia hạn
          </Button>
        </Space>
      ),
    },
  ];

  return (
    <div>
      <PageHeader
        title="Quản lý & Đăng ký hội viên tại quầy"
        subtitle="Tra cứu nhanh hồ sơ, kiểm tra hạn sử dụng gói tập, tạo hội viên mới và gia hạn gói trực tiếp"
        extra={
          <Button
            type="primary"
            size="large"
            icon={<UserPlus className="h-4 w-4" />}
            onClick={openCreateModal}
          >
            Đăng ký hội viên mới
          </Button>
        }
      />

      <div className="mb-6 grid grid-cols-1 gap-4 sm:grid-cols-3">
        <StatCard
          title="Tổng số hội viên"
          value={stats.total}
          subtitle="Đang lưu trên hệ thống"
          icon={Users}
          accent="indigo"
        />
        <StatCard
          title="Gói đang còn hạn"
          value={stats.valid}
          subtitle="Đủ điều kiện check-in & đặt lớp"
          icon={UserCheck}
          accent="emerald"
        />
        <StatCard
          title="Gói đã hết hạn"
          value={stats.expired}
          subtitle="Cần nhắc & hỗ trợ gia hạn"
          icon={AlertTriangle}
          accent="rose"
        />
      </div>

      <Card className="rounded-xl">
        <div className="mb-4 flex flex-col gap-3 md:flex-row md:items-center">
          <Input
            allowClear
            prefix={<Search className="h-4 w-4 text-[#9CA3AF]" />}
            placeholder="Tìm hội viên theo tên, SĐT, email hoặc mã HV-003..."
            value={keyword}
            onChange={(e) => setKeyword(e.target.value)}
            className="flex-1"
          />
          <div className="flex flex-wrap gap-2">
            {[
              { k: 'ALL', label: `Tất cả (${stats.total})` },
              { k: 'ACTIVE', label: `Còn hạn (${stats.valid})` },
              { k: 'EXPIRED', label: `Hết hạn (${stats.expired})` },
            ].map((opt) => (
              <button
                key={opt.k}
                type="button"
                onClick={() => setStatusFilter(opt.k)}
                className={`rounded-lg border px-3 py-1.5 text-xs font-semibold transition ${
                  statusFilter === opt.k
                    ? 'border-[#0F766E] bg-[#0F766E] text-white dark:border-[#2DD4BF] dark:bg-[#2DD4BF] dark:text-[#080B12]'
                    : 'border-[#E5E7EB] bg-white text-[#4B5563] hover:border-[#0F766E] dark:border-[#242938] dark:bg-[#141822] dark:text-[#9CA3AF]'
                }`}
              >
                {opt.label}
              </button>
            ))}
          </div>
        </div>

        <Table
          rowKey="id"
          columns={columns}
          dataSource={filteredMembers}
          scroll={{ x: 'max-content' }}
          pagination={{ pageSize: 8 }}
        />
      </Card>

      {/* Member Detail Drawer */}
      <Drawer
        open={Boolean(detailMember)}
        onClose={() => setDetailMember(null)}
        title={detailMember ? `Hồ sơ hội viên: ${detailMember.fullName}` : ''}
        width={480}
        extra={
          detailMember && (
            <Button
              type="primary"
              size="small"
              onClick={() => {
                const target = detailMember;
                setDetailMember(null);
                openRenewModal(target);
              }}
            >
              Gia hạn gói
            </Button>
          )
        }
      >
        {detailMember && (
          <div className="space-y-5">
            <Descriptions bordered column={1} size="small">
              <Descriptions.Item label="Mã thẻ">
                <span className="font-mono font-bold">
                  HV-{String(detailMember.id).padStart(3, '0')}
                </span>
              </Descriptions.Item>
              <Descriptions.Item label="Họ và tên">{detailMember.fullName}</Descriptions.Item>
              <Descriptions.Item label="Số điện thoại">{detailMember.phone}</Descriptions.Item>
              <Descriptions.Item label="Email">{detailMember.email}</Descriptions.Item>
              <Descriptions.Item label="Gói hiện tại">
                {detailMember.membershipPackage || 'Chưa đăng ký'}
              </Descriptions.Item>
              <Descriptions.Item label="Ngày hết hạn">
                <Tag color={detailMember.isExpired ? 'red' : 'green'}>
                  {formatDate(detailMember.membershipExpiry)}
                </Tag>
              </Descriptions.Item>
              <Descriptions.Item label="Mục tiêu tập luyện">
                {detailMember.goal || '—'}
              </Descriptions.Item>
            </Descriptions>

            <div>
              <h4 className="mb-2 text-xs font-bold uppercase tracking-wider text-[#6B7280]">
                Lớp đang theo học ({drawerClasses.length})
              </h4>
              {drawerClasses.length === 0 ? (
                <p className="text-xs text-[#9CA3AF]">Chưa đăng ký lớp học nào.</p>
              ) : (
                <div className="space-y-2">
                  {drawerClasses.map((cls) => (
                    <div
                      key={cls.id}
                      className="rounded-lg border border-[#E5E7EB] p-3 text-xs dark:border-[#242938]"
                    >
                      <p className="font-bold">{cls.name}</p>
                      <p className="mt-0.5 text-[#6B7280]">
                        {cls.dayOfWeek} · {cls.startTime}–{cls.endTime} · {cls.roomName}
                      </p>
                    </div>
                  ))}
                </div>
              )}
            </div>

            <div>
              <h4 className="mb-2 text-xs font-bold uppercase tracking-wider text-[#6B7280]">
                Giao dịch gần đây ({drawerTxs.length})
              </h4>
              {drawerTxs.length === 0 ? (
                <p className="text-xs text-[#9CA3AF]">Chưa có giao dịch nào.</p>
              ) : (
                <div className="space-y-2">
                  {drawerTxs.map((tx) => (
                    <div
                      key={tx.id}
                      className="flex items-center justify-between rounded-lg border border-[#E5E7EB] p-3 text-xs dark:border-[#242938]"
                    >
                      <div>
                        <p className="font-semibold">{tx.itemName}</p>
                        <p className="font-mono text-[11px] text-[#6B7280]">
                          {tx.id} · {tx.createdAt}
                        </p>
                      </div>
                      <span className="font-bold text-[#0F766E] dark:text-[#2DD4BF]">
                        {formatVND(tx.amount)}
                      </span>
                    </div>
                  ))}
                </div>
              )}
            </div>
          </div>
        )}
      </Drawer>

      {/* Register New Member Modal */}
      <Modal
        open={createOpen}
        onCancel={() => setCreateOpen(false)}
        onOk={handleCreateMember}
        title="Đăng ký hội viên mới tại quầy"
        okText="Tạo hội viên & Thu phí"
        cancelText="Hủy"
      >
        <Form form={createForm} layout="vertical" requiredMark={false}>
          <Form.Item
            name="fullName"
            label="Họ và tên hội viên"
            rules={[{ required: true, message: 'Vui lòng nhập họ và tên' }]}
          >
            <Input placeholder="Nguyễn Minh Anh" />
          </Form.Item>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Form.Item
              name="phone"
              label="Số điện thoại"
              rules={[{ required: true, message: 'Vui lòng nhập SĐT' }]}
            >
              <Input placeholder="0909 888 777" />
            </Form.Item>
            <Form.Item
              name="email"
              label="Email"
              rules={[
                { required: true, message: 'Vui lòng nhập email' },
                { type: 'email', message: 'Email không đúng định dạng' },
              ]}
            >
              <Input placeholder="anh.nguyen@gmail.com" />
            </Form.Item>
          </div>
          <Form.Item name="goal" label="Mục tiêu tập luyện">
            <Input placeholder="VD: Giảm 4kg mỡ, tăng sức bền..." />
          </Form.Item>
          <Form.Item
            name="packageId"
            label="Chọn gói thành viên đăng ký kèm"
            rules={[{ required: true, message: 'Vui lòng chọn gói tập' }]}
          >
            <Select
              options={activePackages.map((p) => ({
                value: p.id,
                label: `${p.name} — ${formatVND(p.price)} (${p.durationDays} ngày)`,
              }))}
            />
          </Form.Item>
          <Form.Item name="method" label="Hình thức thanh toán">
            <Select options={PAY_METHODS} />
          </Form.Item>
        </Form>
      </Modal>

      {/* Renew Package at Desk Modal */}
      <Modal
        open={Boolean(renewMember)}
        onCancel={() => setRenewMember(null)}
        onOk={handleRenewSubmit}
        title={renewMember ? `Gia hạn gói tại quầy — ${renewMember.fullName}` : ''}
        okText="Xác nhận thu phí & Gia hạn"
        cancelText="Hủy"
      >
        {renewMember && (
          <Form form={renewForm} layout="vertical" requiredMark={false}>
            <div className="mb-4 rounded-xl border border-[#E5E7EB] bg-[#F9FAFB] p-3 text-xs dark:border-[#242938] dark:bg-[#141822]">
              <p>
                <strong>Gói hiện tại:</strong> {renewMember.membershipPackage || 'Chưa có'}
              </p>
              <p className="mt-1">
                <strong>Hạn hiện tại:</strong> {formatDate(renewMember.membershipExpiry)}
              </p>
            </div>
            <Form.Item
              name="packageId"
              label="Chọn gói tập cần gia hạn / nâng cấp"
              rules={[{ required: true, message: 'Vui lòng chọn gói tập' }]}
            >
              <Select
                options={activePackages.map((p) => ({
                  value: p.id,
                  label: `${p.name} — ${formatVND(p.price)} (${p.durationDays} ngày)`,
                }))}
              />
            </Form.Item>
            <Form.Item name="method" label="Phương thức thanh toán">
              <Select options={PAY_METHODS} />
            </Form.Item>
          </Form>
        )}
      </Modal>
    </div>
  );
}
