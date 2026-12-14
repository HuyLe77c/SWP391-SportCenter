import { useEffect, useMemo, useRef, useState } from 'react';
import {
  Alert,
  Avatar,
  Button,
  Card,
  Descriptions,
  Drawer,
  Form,
  Input,
  InputNumber,
  Modal,
  Select,
  Space,
  Table,
  Tag,
} from 'antd';
import {
  AlertTriangle,
  CreditCard,
  Eye,
  Search,
  UserCheck,
  UserPlus,
  Users,
} from 'lucide-react';
import UpgradeNotice from '@/components/payment/UpgradeNotice';
import PageHeader from '@/components/common/PageHeader';
import StatCard from '@/components/common/StatCard';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ROLES } from '@/constants/roles';
import { formatMembershipTime, formatDate, formatVND } from '@/utils/format';
import { ENV } from '@/config/env';
import { membershipColors, membershipLabels, membershipName, membershipBlockReason, canUpgrade, matchesPlan, planName } from '@/utils/membership';
import { classesApi } from '@/api/classesApi';
import { createIdempotencyKey } from '@/api/axiosClient';
import { notify } from '@/utils/notify';

const cashAmountRules = [{ required: true, message: 'Nhập số tiền thực nhận.' }, {
  validator: (_, value) => value == null || /^\d{1,16}(\.\d{1,2})?$/.test(value)
    ? Promise.resolve()
    : Promise.reject(new Error('Số tiền phải hợp lệ và có tối đa hai chữ số thập phân.')),
}];

export default function ReceptionistMembersPage() {
  const { users, packages, bookings, classes, transactions, saveUser, createTransaction, saveMembershipAtCounter, getMemberMembership, membershipSnapshot } = useData();
  const { user: staff } = useAuth();
  const actorName = `${staff?.fullName || 'Lễ tân'} (${staff?.role || 'Receptionist'})`;

  const [keyword, setKeyword] = useState('');
  const [statusFilter, setStatusFilter] = useState('ALL');
  const [detailId, setDetailId] = useState(null);

  const [createOpen, setCreateOpen] = useState(false);
  const [renewMember, setRenewMember] = useState(null);
  const [createForm] = Form.useForm();
  const [savingMembership, setSavingMembership] = useState(false);
  const [renewForm] = Form.useForm();
  const [creating, setCreating] = useState(false);
  const [pendingCash, setPendingCash] = useState(null);
  const [drawerBookings, setDrawerBookings] = useState(null);
  const cashBusy = useRef(false);
  const selectedCreatePlan = Form.useWatch('packageId', createForm);
  const cashStorageKey = staff?.userId && `sportcenter:receptionist:cash:${staff.userId}`;

  useEffect(() => {
    if (!cashStorageKey || ENV.USE_MOCK) return;
    try {
      setPendingCash(JSON.parse(localStorage.getItem(cashStorageKey) || 'null'));
    } catch {
      notify.error('Không đọc được giao dịch thu tiền đang chờ xác minh.');
    }
  }, [cashStorageKey]);

  const activePackages = useMemo(
    () => packages.filter((p) => p.status === 'Active'),
    [packages]
  );

  const members = useMemo(
    () => users.filter((u) => u.role === ROLES.MEMBER)
      .map((member) => ({ ...member, membership: getMemberMembership(member) })),
    [users, getMemberMembership],
  );
  const detailMember = members.find((member) => member.id === detailId);
  const detailMemberId = detailMember?.memberId;

  useEffect(() => {
    if (ENV.USE_MOCK || !detailMemberId) return;
    const controller = new AbortController();
    setDrawerBookings(null);
    classesApi.getMemberBookings(detailMemberId, controller.signal).then(
      (rows) => {
        if (!controller.signal.aborted) setDrawerBookings({ memberId: detailMemberId, rows });
      },
      (error) => {
        if (!controller.signal.aborted) setDrawerBookings({ memberId: detailMemberId, error: error.message });
      },
    );
    return () => controller.abort();
  }, [detailMemberId]);

  const currentPlan = renewMember?.membership.selected;
  const purchase = !currentPlan;
  const targetId = Form.useWatch('packageId', renewForm);
  const targetPlan = activePackages.find((plan) => plan.id === targetId);
  const upgrading = canUpgrade(currentPlan, targetPlan);
  const memberAction = (member) => membershipBlockReason(member.membership) ||
    (member.membership.selected ? 'Gia hạn / Nâng cấp' : 'Đăng ký gói');

  const searchedMembers = useMemo(() => {
    const query = keyword.trim().toLowerCase();
    if (!query) return members;
    return members.filter((member) => [
      member.fullName, member.phone, member.email,
      member.memberNumber, `hv-${String(member.id).padStart(3, '0')}`,
    ].some((field) => field?.toLowerCase().includes(query)));
  }, [members, keyword]);
  const filteredMembers = searchedMembers.filter((member) => {
    if (statusFilter === 'ALL') return true;
    if (statusFilter === 'Locked') return member.status === 'Locked';
    return member.membership.status === statusFilter;
  });

  const stats = {
    total: searchedMembers.length,
    valid: searchedMembers.filter((m) => m.membership.status === 'Active').length,
    expired: searchedMembers.filter((m) => m.membership.status === 'Expired').length,
    none: searchedMembers.filter((m) => m.membership.status === 'None').length,
    locked: searchedMembers.filter((m) => m.status === 'Locked').length,
  };
  const statusCountsAvailable = ENV.USE_MOCK ||
    (membershipSnapshot?.status === 'Ready' && !membershipSnapshot.memberError);

  const openCreateModal = () => {
    createForm.resetFields();
    setCreateOpen(true);
  };

  const collectCash = async (operation) => {
    if (!cashStorageKey) return { ok: false, message: 'Không xác định được tài khoản thu tiền.' };
    let retry = false;
    try {
      const stored = JSON.parse(localStorage.getItem(cashStorageKey) || 'null');
      if (stored && stored.key !== operation.key) {
        setPendingCash(stored);
        return { ok: false, message: 'Vui lòng xác minh giao dịch thu tiền đang chờ.' };
      }
      retry = Boolean(stored);
      localStorage.setItem(cashStorageKey, JSON.stringify(operation));
    } catch {
      return { ok: false, message: 'Không lưu được thông tin để khôi phục giao dịch thu tiền.' };
    }
    setPendingCash(operation);
    const result = await saveMembershipAtCounter(operation);
    const rejected = result.status >= 400 && result.status < 500 &&
      ![408, 429].includes(result.status) && !(retry && [401, 403].includes(result.status)) &&
      !['IDEMPOTENCY_KEY_REUSED', 'IDEMPOTENCY_IN_PROGRESS'].includes(result.code);
    if (result.ok || rejected) {
      localStorage.removeItem(cashStorageKey);
      setPendingCash(null);
    }
    return result;
  };

  const resumeCash = async () => {
    if (!pendingCash || cashBusy.current) return;
    cashBusy.current = true;
    setSavingMembership(true);
    try {
      const result = await collectCash(pendingCash);
      if (result.ok) {
        notify.success('Đã xác minh giao dịch thu tiền.');
        setRenewMember(null);
      } else {
        notify.error(result.message);
      }
    } finally {
      cashBusy.current = false;
      setSavingMembership(false);
    }
  };

  const handleCreateMember = async () => {
    if (cashBusy.current) return;
    cashBusy.current = true;
    setCreating(true);
    try {
      const values = await createForm.validateFields();
      if (!ENV.USE_MOCK && values.packageId && pendingCash) {
        notify.error('Vui lòng xác minh giao dịch thu tiền đang chờ.');
        return;
      }
      const pkg = activePackages.find((p) => p.id === values.packageId);
      if (values.packageId && !pkg) {
        notify.error('Gói đã chọn hiện không còn khả dụng.');
        return;
      }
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
      const createdMemberId = ENV.USE_MOCK ? created?.id : created?.memberId;

      if (pkg && !createdMemberId) {
        notify.warning('Đã tạo hồ sơ nhưng chưa xác định được mã hội viên để thu tiền.');
        setCreateOpen(false);
        return;
      }

      if (pkg && createdMemberId) {
        const txRes = ENV.USE_MOCK
          ? await createTransaction({
              memberId: createdMemberId, packageId: pkg.id, amount: pkg.price, status: 'Paid',
            }, actorName)
          : await collectCash({
            memberId: createdMemberId,
            memberName: values.fullName.trim(),
            planId: pkg.id,
            receivedAmount: values.receivedAmount,
            key: createIdempotencyKey('counter-membership'),
          });
        if (txRes && txRes.ok === false) {
          notify.warning(`Đã tạo hội viên. Thu tiền: ${txRes.message || 'chưa xác nhận được kết quả.'}`);
          setCreateOpen(false);
          return;
        }
      }

      notify.success(`Đã đăng ký hội viên "${values.fullName}"${pkg && createdMemberId ? ' và đăng ký gói tập' : ''} thành công!`);
      setCreateOpen(false);
    } catch {
      // Form validation displays field errors.
    } finally {
      cashBusy.current = false;
      setCreating(false);
    }
  };

  const openRenewModal = (member) => {
    if (membershipBlockReason(member.membership)) return;
    setRenewMember(member);
    renewForm.resetFields();
    renewForm.setFieldsValue({
      packageId: (member.membership.selected
        ? activePackages.find((pkg) => matchesPlan(member.membership.selected, pkg))
        : activePackages[0])?.id,
    });
  };

  const handleRenewSubmit = async () => {
    const values = await renewForm.validateFields().catch(() => null);
    if (!values || !renewMember || cashBusy.current) return;
    if (!targetPlan || targetPlan.id !== values.packageId ||
        (!purchase && !matchesPlan(currentPlan, targetPlan) && !upgrading)) {
      notify.error('Vui lòng chọn lại gói tập.');
      return;
    }
    if (upgrading && Number(values.receivedAmount) !== targetPlan.price) {
      notify.error('Số tiền thực nhận phải bằng toàn bộ giá gói mới.');
      return;
    }
    const latest = members.find((m) => m.id === renewMember.id);
    const membershipId = renewMember.membership.selected?.membershipId;
    if (!latest || membershipBlockReason(latest.membership) ||
        latest.membership.selected?.membershipId !== membershipId) {
      notify.error('Trạng thái gói đã thay đổi. Vui lòng mở lại hồ sơ hội viên.');
      return;
    }
    if (!ENV.USE_MOCK && (!renewMember.memberId || (!purchase && !membershipId))) {
      notify.error('Chưa xác định được hội viên hoặc gói cần gia hạn.');
      return;
    }
    if (!ENV.USE_MOCK && pendingCash) {
      notify.error('Vui lòng xác minh giao dịch thu tiền đang chờ.');
      return;
    }
    cashBusy.current = true;

    setSavingMembership(true);
    try {
      const result = ENV.USE_MOCK
        ? await createTransaction({
            memberId: renewMember.id,
            packageId: values.packageId,
            amount: activePackages.find((pkg) => pkg.id === values.packageId)?.price,
            status: 'Paid',
          }, actorName)
        : await collectCash({
            memberId: renewMember.memberId,
            memberName: renewMember.fullName,
            membershipId: purchase ? undefined : membershipId,
            upgradePrice: upgrading ? targetPlan.price : undefined,
            planId: values.packageId,
            receivedAmount: values.receivedAmount,
            key: createIdempotencyKey('counter-membership'),
          });
      if (!result?.ok) {
        notify.error(result?.message || 'Không lưu được gói tập.');
        return;
      }

      notify.success(upgrading ? 'Đã nâng cấp. Gói mới có hiệu lực ngay.' : purchase ? 'Đã đăng ký gói tập.' : 'Đã gia hạn gói tập.');
      setRenewMember(null);
    } finally {
      cashBusy.current = false;
      setSavingMembership(false);
    }
  };

  const drawerClasses = useMemo(() => {
    if (!detailMember) return [];
    const bookedIds = bookings
      .filter((b) => b.memberId === detailMember.id && b.status === 'Confirmed')
      .map((b) => b.classId);
    return classes.filter((c) => bookedIds.includes(c.id));
  }, [detailMember, bookings, classes]);

  const drawerResult = drawerBookings?.memberId === detailMemberId ? drawerBookings : null;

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
          <Avatar style={{ backgroundColor: r.status === 'Locked' || r.membership.status === 'Expired' ? '#BE123C' : '#0F766E' }}>
            {r.avatar || name?.charAt(0)}
          </Avatar>
          <div>
            <div className="flex flex-wrap items-center gap-1.5">
              <p className="font-semibold text-[#111827] dark:text-white">{name}</p>
              {r.status === 'Locked' && (
                <Tag color="red" className="m-0 text-[11px] font-semibold">
                  Tài khoản bị khóa
                </Tag>
              )}
            </div>
            <p className="font-mono text-xs text-[#6B7280] dark:text-[#9CA3AF]">
              {r.memberNumber || `HV-${String(r.id).padStart(3, '0')}`} · {r.email}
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
            {membershipName(r.membership)}
          </p>
          <p
            className={`text-xs ${
              r.membership.status === 'Expired'
                ? 'font-semibold text-[#BE123C] dark:text-[#FB7185]'
                : 'text-[#6B7280] dark:text-[#9CA3AF]'
            }`}
          >
            Hạn: {formatDate(r.membership.selected?.endAt)}
          </p>
          {r.membership.scheduled && (
            <p className="text-xs text-blue-600 dark:text-blue-300">
              Chờ kích hoạt · {planName(r.membership.scheduled)} · {formatMembershipTime(r.membership.scheduled.startAt)}
            </p>
          )}
        </div>
      ),
    },
    {
      title: 'Trạng thái gói',
      key: 'status',
      width: 145,
      render: (_, { membership }) => (
        <Tag color={membershipColors[membership.status]} className="font-semibold">
          {membershipLabels[membership.status]}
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
            onClick={() => setDetailId(r.id)}
          >
            Chi tiết
          </Button>
          {r.membership.status !== 'Loading' && (
            <Button
              size="small"
              type="primary"
              disabled={r.status === 'Locked' || Boolean(membershipBlockReason(r.membership))}
              icon={<CreditCard className="h-3.5 w-3.5" />}
              onClick={() => openRenewModal(r)}
            >
              {memberAction(r)}
            </Button>
          )}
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

      <div className="mb-6 grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          title="Tổng số hội viên"
          value={ENV.USE_MOCK || (membershipSnapshot && !membershipSnapshot.memberError) ? stats.total : '—'}
          subtitle={keyword.trim() ? "Khớp tìm kiếm" : "Đang lưu trên hệ thống"}
          icon={Users}
          accent="indigo"
        />
        <StatCard
          title="Gói đang còn hạn"
          value={statusCountsAvailable ? stats.valid : '—'}
          subtitle="Gói có trạng thái Còn hạn"
          icon={UserCheck}
          accent="emerald"
        />
        <StatCard
          title="Gói đã hết hạn"
          value={statusCountsAvailable ? stats.expired : '—'}
          subtitle="Cần nhắc & hỗ trợ gia hạn"
          icon={AlertTriangle}
          accent="rose"
        />
        <StatCard
          title="Chưa đăng ký gói"
          value={statusCountsAvailable ? stats.none : '—'}
          subtitle="Chưa có bản ghi gói tập"
          icon={CreditCard}
          accent="indigo"
        />
      </div>

      {(membershipSnapshot?.status === 'Error' || membershipSnapshot?.memberError) && (
        <Alert
          type="error"
          showIcon
          className="mb-4"
          message={membershipSnapshot.memberError || 'Không tải được dữ liệu gói tập'}
          description={membershipSnapshot.error}
        />
      )}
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
              { k: 'Active', label: `Còn hạn (${statusCountsAvailable ? stats.valid : '—'})` },
              { k: 'Expired', label: `Hết hạn (${statusCountsAvailable ? stats.expired : '—'})` },
              { k: 'None', label: `Chưa đăng ký (${statusCountsAvailable ? stats.none : '—'})` },
              { k: 'Locked', label: `Bị khóa (${stats.locked})` },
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
          loading={!ENV.USE_MOCK && !membershipSnapshot}
          scroll={{ x: 'max-content' }}
          pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
        />
      </Card>

      {/* Member Detail Drawer */}
      <Drawer
        open={Boolean(detailMember)}
        onClose={() => setDetailId(null)}
        title={detailMember ? `Hồ sơ hội viên: ${detailMember.fullName}` : ''}
        width={480}
        extra={
          detailMember && (
            <Button
              type="primary"
              size="small"
              disabled={
                detailMember.status === 'Locked' ||
                Boolean(membershipBlockReason(detailMember.membership))
              }
              onClick={() => {
                const target = detailMember;
                setDetailId(null);
                openRenewModal(target);
              }}
            >
              {memberAction(detailMember)}
            </Button>
          )
        }
      >
        {detailMember && (
          <div className="space-y-5">
            {detailMember.status === 'Locked' && (
              <Alert
                type="error"
                showIcon
                message="Tài khoản hội viên đang bị khóa"
                description="Không thể đăng ký hoặc gia hạn gói tại quầy khi tài khoản đang bị khóa. Vui lòng liên hệ Quản lý trung tâm để mở khóa."
              />
            )}
            <Descriptions bordered column={1} size="small">
              <Descriptions.Item label="Mã thẻ">
                <span className="font-mono font-bold">
                  {detailMember.memberNumber || `HV-${String(detailMember.id).padStart(3, '0')}`}
                </span>
              </Descriptions.Item>
              <Descriptions.Item label="Họ và tên">{detailMember.fullName}</Descriptions.Item>
              <Descriptions.Item label="Số điện thoại">{detailMember.phone}</Descriptions.Item>
              <Descriptions.Item label="Email">{detailMember.email}</Descriptions.Item>
              <Descriptions.Item label="Gói hiện tại">
                {membershipName(detailMember.membership)}
              </Descriptions.Item>
              <Descriptions.Item label="Ngày hết hạn">
                <Tag color={membershipColors[detailMember.membership.status]}>
                  {formatDate(detailMember.membership.selected?.endAt)}
                </Tag>
              </Descriptions.Item>
              <Descriptions.Item label="Mục tiêu tập luyện">
                {detailMember.goal || '—'}
              </Descriptions.Item>
              {detailMember.membership.records.length > 1 && (
                <Descriptions.Item label="Lịch sử gói">
                  <ul>
                    {detailMember.membership.records.map((record) => (
                      <li key={record.membershipId}>
                        {record.planName} · {membershipLabels[record.status]} · {formatDate(record.endAt)}
                      </li>
                    ))}
                  </ul>
                </Descriptions.Item>
              )}
            </Descriptions>

            <div>
              <h4 className="mb-2 text-xs font-bold uppercase tracking-wider text-[#6B7280]">
                Lớp đang theo học
              </h4>
              {!ENV.USE_MOCK ? (
                !detailMemberId ? <Alert type="warning" message="Chưa xác định được mã hội viên." />
                  : !drawerResult ? <p>Đang tải lượt đặt lớp…</p>
                    : drawerResult.error ? <Alert type="error" message={drawerResult.error} />
                      : drawerResult.rows.length === 0 ? <p>Chưa đăng ký lớp học nào.</p>
                        : <ul>{drawerResult.rows.map((row) => (
                          <li key={row.bookingId}>
                            {row.className || 'Chưa có tên lớp'} · {row.startAt ? formatDate(row.startAt) : 'Chưa có ngày học'}
                          </li>
                        ))}</ul>
              ) : drawerClasses.length === 0 ? (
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

      {pendingCash && (
        <Alert
          showIcon
          type="warning"
          message={`Chưa xác minh thu tiền của ${pendingCash.memberName} · ${pendingCash.receivedAmount} VND`}
          action={<Button loading={savingMembership} onClick={resumeCash}>Xác minh giao dịch</Button>}
        />
      )}

      {/* Register New Member Modal */}
      <Modal
        open={createOpen}
        onCancel={creating ? undefined : () => setCreateOpen(false)}
        confirmLoading={creating}
        onOk={handleCreateMember}
        title="Đăng ký hội viên mới tại quầy"
        okText="Tạo hội viên"
        cancelText="Hủy"
      >
        <Form
          form={createForm}
          layout="vertical"
          requiredMark={false}
          onValuesChange={(changed) => {
            if ('packageId' in changed) createForm.setFieldValue('receivedAmount', undefined);
          }}
        >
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
          >
            <Select
              options={activePackages.map((p) => ({
                value: p.id,
                label: `${p.name} — ${formatVND(p.price)} (${p.durationDays} ngày)`,
              }))}
            />
          </Form.Item>
          {!ENV.USE_MOCK && selectedCreatePlan && (
              <Form.Item name="receivedAmount" label="Số tiền thực nhận (VND)" rules={cashAmountRules} preserve={false}>
                <InputNumber className="w-full" min={0} stringMode />
              </Form.Item>
            )}
            <Form.Item label="Hình thức thanh toán nếu chọn gói">
            <span>Tiền mặt tại quầy</span>
          </Form.Item>
        </Form>
      </Modal>

      {/* Renew Package at Desk Modal */}
      <Modal
        open={Boolean(renewMember)}
        onCancel={savingMembership ? undefined : () => setRenewMember(null)}
        onOk={handleRenewSubmit}
        title={renewMember ? `${purchase ? 'Đăng ký' : upgrading ? 'Nâng cấp' : 'Gia hạn'} gói tại quầy — ${renewMember.fullName}` : ''}
        okText={upgrading ? 'Xác nhận thu tiền và nâng cấp ngay' : 'Xác nhận thu tiền mặt'}
        okButtonProps={{ disabled: !targetPlan || Boolean(pendingCash) }}
        confirmLoading={savingMembership}
        cancelText="Hủy"
      >
        {renewMember && (
          <Form
            form={renewForm}
            layout="vertical"
            requiredMark={false}
            onValuesChange={(changed) => {
              if ('packageId' in changed) {
                renewForm.setFieldValue('receivedAmount', undefined);
              }
            }}
          >
            <div className="mb-4 rounded-xl border border-[#E5E7EB] bg-[#F9FAFB] p-3 text-xs dark:border-[#242938] dark:bg-[#141822]">
              <p>
                <strong>Gói hiện tại:</strong> {membershipName(renewMember.membership)}
              </p>
              <p className="mt-1">
                <strong>Hạn hiện tại:</strong> {formatDate(renewMember.membership.selected?.endAt)}
              </p>
            </div>
            <Form.Item
              name="packageId"
              label="Chọn gói tập"
              rules={[{ required: true, message: 'Vui lòng chọn gói tập' }]}
            >
              <Select
                options={activePackages.map((p) => ({
                  value: p.id,
                  disabled: !purchase && !matchesPlan(currentPlan, p) && !canUpgrade(currentPlan, p),
                  label: `${p.name} — ${formatVND(p.price)} (${p.durationDays} ngày)`,
                }))}
              />
            </Form.Item>
            {upgrading && <UpgradeNotice current={currentPlan} target={targetPlan} />}
            {!ENV.USE_MOCK && (
              <Form.Item name="receivedAmount" label="Số tiền thực nhận (VND)" rules={cashAmountRules} preserve={false}>
                <InputNumber className="w-full" min={0} stringMode />
              </Form.Item>
            )}
            <Form.Item label="Phương thức thanh toán">
              <span>Tiền mặt tại quầy</span>
            </Form.Item>
          </Form>
        )}
      </Modal>
    </div>
  );
}
