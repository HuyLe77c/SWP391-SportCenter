import { useMemo, useState } from 'react';
import { Button, Card, Form, Input, Modal, Select, Table, Tag } from 'antd';
import dayjs from 'dayjs';
import {
  AlertTriangle,
  CheckCircle2,
  CreditCard,
  ScanLine,
  Search,
  Users,
} from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import StatCard from '@/components/common/StatCard';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ENV } from '@/config/env';
import { ROLES } from '@/constants/roles';
import { formatDate, formatVND } from '@/utils/format';
import { notify } from '@/utils/notify';

export default function ReceptionistCheckinPage() {
  const { users, packages, checkins, todayCheckinBookings, recordCheckin, createTransaction } = useData();
  const { user: staff } = useAuth();
  const actorName = `${staff?.fullName || 'Lễ tân'} (${staff?.role || 'Receptionist'})`;

  const [query, setQuery] = useState('');
  const [bookingCodeInput, setBookingCodeInput] = useState('');
  const [checkingIn, setCheckingIn] = useState(false);
  const [selectedId, setSelectedId] = useState(null);
  const [renewOpen, setRenewOpen] = useState(false);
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
          code: `HV-${String(m.id).padStart(3, '0')}`,
          daysLeft,
          isExpired: daysLeft < 0,
        };
      });
  }, [users]);

  const matchedMembers = useMemo(() => {
    if (!query.trim()) return members;
    const q = query.trim().toLowerCase();
    return members.filter(
      (m) =>
        m.fullName?.toLowerCase().includes(q) ||
        m.phone?.toLowerCase().includes(q) ||
        m.code.toLowerCase().includes(q)
    );
  }, [members, query]);

  const selectedMember = useMemo(() => {
    const byId = members.find((m) => m.id === selectedId);
    return byId || matchedMembers[0] || members[0] || null;
  }, [members, matchedMembers, selectedId]);

  const todayStr = dayjs().format('YYYY-MM-DD');
  const todayCheckins = useMemo(
    () =>
      (checkins || []).filter(
        (c) => (c.checkedInAt || '').startsWith(todayStr) || c.date === todayStr
      ),
    [checkins, todayStr]
  );

  const handleCheckin = async () => {
    if (!selectedMember) return;
    setCheckingIn(true);
    try {
      const res = await recordCheckin(selectedMember.id, actorName);
      if (!res?.ok) {
        notify.error(res?.message || 'Check-in thất bại.');
        return;
      }
      notify.success(res.message);
    } finally {
      setCheckingIn(false);
    }
  };

  const handleBookingCheckin = async (bookingPayload) => {
    setCheckingIn(true);
    try {
      const res = await recordCheckin(bookingPayload, actorName);
      if (!res?.ok) {
        notify.error(res?.message || 'Check-in theo mã booking thất bại.');
        return;
      }
      notify.success(res.message);
      setBookingCodeInput('');
    } finally {
      setCheckingIn(false);
    }
  };

  const openQuickRenew = () => {
    if (!selectedMember) return;
    renewForm.resetFields();
    renewForm.setFieldsValue({
      packageId: activePackages[1]?.id || activePackages[0]?.id,
      method: 'Chuyển khoản QR',
    });
    setRenewOpen(true);
  };

  const handleQuickRenew = async () => {
    try {
      const values = await renewForm.validateFields();
      const pkg = activePackages.find((p) => p.id === values.packageId);
      if (!pkg || !selectedMember) return;
      const txRes = await createTransaction(
        {
          memberId: selectedMember.id,
          memberName: selectedMember.fullName,
          packageId: pkg.id,
          itemName: `Gia hạn nhanh tại quầy Check-in: ${pkg.name}`,
          amount: pkg.price,
          method: values.method,
          status: 'Paid',
        },
        actorName
      );
      if (txRes && txRes.ok === false) {
        notify.error(txRes.message || 'Gia hạn nhanh thất bại.');
        return;
      }
      notify.success(
        `Đã gia hạn "${pkg.name}" cho ${selectedMember.fullName}. Bạn có thể bấm Check-in ngay!`
      );
      setRenewOpen(false);
    } catch {
      // validation
    }
  };

  const checkinColumns = [
    {
      title: 'Thời gian',
      dataIndex: 'checkedInAt',
      key: 'checkedInAt',
      width: 150,
      render: (t) => (
        <span className="font-mono text-xs font-bold text-[#0F766E] dark:text-[#2DD4BF]">
          {t}
        </span>
      ),
    },
    {
      title: 'Hội viên',
      dataIndex: 'memberName',
      key: 'memberName',
      render: (name, r) => (
        <div>
          <p className="font-semibold text-[#111827] dark:text-white">{name}</p>
          <p className="font-mono text-xs text-[#6B7280] dark:text-[#9CA3AF]">
            HV-{String(r.memberId).padStart(3, '0')} · {r.phone}
          </p>
        </div>
      ),
    },
    {
      title: 'Gói tập',
      dataIndex: 'membershipPackage',
      key: 'membershipPackage',
    },
    {
      title: 'Xác nhận bởi',
      dataIndex: 'staffName',
      key: 'staffName',
      render: (v) => <span className="text-xs text-[#6B7280]">{v}</span>,
    },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      key: 'status',
      width: 115,
      render: () => (
        <Tag color="green" className="font-semibold">
          Hợp lệ
        </Tag>
      ),
    },
  ];

  return (
    <div>
      <PageHeader
        title="Điểm danh (Check-in) thành viên tại quầy"
        subtitle="Tìm nhanh theo SĐT / mã thẻ, kiểm tra hạn gói tức thì và xác nhận vào tập trong 1 chạm"
      />

      <div className="mb-6 grid grid-cols-1 gap-4 sm:grid-cols-3">
        <StatCard
          title="Lượt Check-in hôm nay"
          value={todayCheckins.length}
          subtitle={`Ngày ${dayjs().format('DD/MM/YYYY')}`}
          icon={ScanLine}
          accent="emerald"
        />
        <StatCard
          title="Hội viên hợp lệ"
          value={members.filter((m) => !m.isExpired).length}
          subtitle="Sẵn sàng vào tập"
          icon={Users}
          accent="blue"
        />
        <StatCard
          title="Hội viên hết hạn gói"
          value={members.filter((m) => m.isExpired).length}
          subtitle="Cần cảnh báo & gia hạn tại quầy"
          icon={AlertTriangle}
          accent="rose"
        />
      </div>

      {/* Live BE Today Bookings & Booking Number Check-in Panel */}
      {(!ENV.USE_MOCK || (todayCheckinBookings || []).length > 0) && (
        <Card
          className="mb-6 rounded-xl"
          title={
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="font-bold">
                Lịch đặt lớp hôm nay — Check-in trực tiếp ({(todayCheckinBookings || []).length} lượt)
              </span>
              <div className="flex items-center gap-2">
                <Input
                  size="small"
                  allowClear
                  placeholder="Nhập mã Booking (VD: BK-...)"
                  value={bookingCodeInput}
                  onChange={(e) => setBookingCodeInput(e.target.value)}
                  onPressEnter={() =>
                    bookingCodeInput.trim() &&
                    handleBookingCheckin({ bookingNumber: bookingCodeInput.trim() })
                  }
                  style={{ width: 220 }}
                />
                <Button
                  size="small"
                  type="primary"
                  loading={checkingIn}
                  disabled={!bookingCodeInput.trim()}
                  icon={<ScanLine className="h-3.5 w-3.5" />}
                  onClick={() => handleBookingCheckin({ bookingNumber: bookingCodeInput.trim() })}
                >
                  Check-in mã
                </Button>
              </div>
            </div>
          }
        >
          {(todayCheckinBookings || []).length === 0 ? (
            <p className="py-2 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
              Chưa có lịch đặt lớp nào trong ngày hôm nay trên hệ thống BE. Bạn vẫn có thể nhập mã Booking trực tiếp ở góc trên bên phải hoặc tìm hội viên bên dưới.
            </p>
          ) : (
            <div className="grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-3">
              {todayCheckinBookings.map((row) => (
                <div
                  key={row.bookingId}
                  className="flex flex-col justify-between gap-2 rounded-xl border border-[#E5E7EB] bg-[#F9FAFB] p-3.5 dark:border-[#242938] dark:bg-[#141822]"
                >
                  <div>
                    <div className="flex items-center justify-between gap-2">
                      <span className="font-mono text-xs font-bold text-[#0F766E] dark:text-[#2DD4BF]">
                        {row.bookingNumber}
                      </span>
                      <Tag color={row.checkedIn ? 'green' : 'gold'} className="m-0 font-semibold">
                        {row.checkedIn ? 'Đã Check-in' : 'Chờ Check-in'}
                      </Tag>
                    </div>
                    <p className="mt-1.5 text-sm font-bold text-[#111827] dark:text-white">
                      {row.memberName}
                    </p>
                    <p className="mt-0.5 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                      {row.className} {row.timeWindow ? `· ${row.timeWindow}` : ''}
                    </p>
                    <p className="mt-0.5 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                      SĐT: {row.phone}
                    </p>
                  </div>
                  <div className="pt-1">
                    {row.checkedIn ? (
                      <span className="inline-flex items-center gap-1 text-xs font-semibold text-[#0F766E] dark:text-[#2DD4BF]">
                        <CheckCircle2 className="h-3.5 w-3.5" /> Đã xác nhận lúc {row.checkInAt}
                      </span>
                    ) : (
                      <Button
                        size="small"
                        type="primary"
                        block
                        loading={checkingIn}
                        icon={<CheckCircle2 className="h-3.5 w-3.5" />}
                        onClick={() =>
                          handleBookingCheckin({
                            bookingId: row.bookingId,
                            bookingNumber: row.bookingNumber,
                          })
                        }
                      >
                        Xác nhận Check-in
                      </Button>
                    )}
                  </div>
                </div>
              ))}
            </div>
          )}
        </Card>
      )}

      {/* Instant POS Search & Member Quick-Select Cards */}
      <Card className="mb-6 rounded-xl">
        <Input
          size="large"
          allowClear
          prefix={<Search className="h-4 w-4 text-[#0F766E] dark:text-[#2DD4BF]" />}
          placeholder="Nhập tên, số điện thoại hoặc mã thẻ hội viên (VD: 0987, HV-008, Tùng)..."
          value={query}
          onChange={(e) => setQuery(e.target.value)}
          className="mb-4"
        />

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
          {matchedMembers.map((m) => {
            const active = selectedMember?.id === m.id;
            return (
              <button
                key={m.id}
                type="button"
                onClick={() => setSelectedId(m.id)}
                className={`rounded-xl border p-3.5 text-left transition ${
                  active
                    ? m.isExpired
                      ? 'border-[#BE123C] bg-[#FFF1F2] ring-2 ring-[#BE123C]/30 dark:border-[#FB7185] dark:bg-[#881337]/20'
                      : 'border-[#0F766E] bg-[#F0FDF9] ring-2 ring-[#0F766E]/30 dark:border-[#2DD4BF] dark:bg-[#0F766E]/20'
                    : 'border-[#E5E7EB] bg-white hover:border-[#0F766E] dark:border-[#242938] dark:bg-[#141822] dark:hover:border-[#2DD4BF]'
                }`}
              >
                <div className="flex items-center justify-between gap-2">
                  <span className="font-mono text-xs font-bold text-[#6B7280] dark:text-[#9CA3AF]">
                    {m.code}
                  </span>
                  <Tag color={m.isExpired ? 'red' : 'green'} className="m-0 font-semibold">
                    {m.isExpired ? 'HẾT HẠN' : 'HỢP LỆ'}
                  </Tag>
                </div>
                <p className="mt-1.5 text-sm font-bold text-[#111827] dark:text-white">
                  {m.fullName}
                </p>
                <p className="mt-0.5 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                  {m.phone} · {m.membershipPackage || 'Chưa có gói'}
                </p>
              </button>
            );
          })}
        </div>

        {/* Bold Front-Desk Verification Banner */}
        {selectedMember && (
          <div
            className={`mt-5 flex flex-col justify-between gap-4 rounded-2xl border-2 p-5 md:flex-row md:items-center ${
              selectedMember.isExpired
                ? 'border-[#BE123C] bg-[#FFF1F2] dark:border-[#FB7185] dark:bg-[#881337]/25'
                : 'border-[#0F766E] bg-[#F0FDF9] dark:border-[#2DD4BF] dark:bg-[#0F766E]/20'
            }`}
          >
            <div>
              <span
                className={`inline-flex items-center gap-1.5 rounded-md px-2.5 py-1 text-xs font-black uppercase text-white ${
                  selectedMember.isExpired ? 'bg-[#BE123C]' : 'bg-[#0F766E]'
                }`}
              >
                {selectedMember.isExpired ? (
                  <>
                    <AlertTriangle className="h-3.5 w-3.5" /> CẢNH BÁO: GÓI TẬP ĐÃ HẾT HẠN
                  </>
                ) : (
                  <>
                    <CheckCircle2 className="h-3.5 w-3.5" /> GÓI HỢP LỆ — ĐƯỢC PHÉP VÀO TẬP
                  </>
                )}
              </span>

              <h3 className="mt-2.5 text-lg font-extrabold text-[#111827] dark:text-white">
                {selectedMember.fullName} ({selectedMember.code})
              </h3>
              <p className="mt-1 text-xs text-[#374151] dark:text-[#E5E7EB]">
                Gói hiện tại: <strong>{selectedMember.membershipPackage || 'Chưa đăng ký'}</strong> ·
                Hạn sử dụng: <strong>{formatDate(selectedMember.membershipExpiry)}</strong>
                {selectedMember.isExpired
                  ? ' — Vui lòng gia hạn gói trước khi Check-in.'
                  : ` (Còn ${selectedMember.daysLeft} ngày)`}
              </p>
            </div>

            <div className="flex shrink-0 flex-wrap gap-2">
              {selectedMember.isExpired ? (
                <Button
                  danger
                  type="primary"
                  size="large"
                  icon={<CreditCard className="h-4 w-4" />}
                  onClick={openQuickRenew}
                  className="font-bold"
                >
                  Gia hạn ngay tại quầy
                </Button>
              ) : (
                <Button
                  type="primary"
                  size="large"
                  icon={<CheckCircle2 className="h-4 w-4" />}
                  onClick={handleCheckin}
                  className="font-bold"
                >
                  Xác nhận Check-in ngay
                </Button>
              )}
            </div>
          </div>
        )}
      </Card>

      {/* Today's Check-in Log */}
      <Card
        title={
          <span className="font-bold">
            Danh sách thành viên đã Check-in hôm nay ({todayCheckins.length} lượt)
          </span>
        }
        className="rounded-xl"
      >
        <Table
          rowKey="id"
          columns={checkinColumns}
          dataSource={todayCheckins}
          scroll={{ x: 'max-content' }}
          pagination={{ pageSize: 8 }}
          locale={{ emptyText: 'Chưa có lượt check-in nào trong ngày hôm nay.' }}
        />
      </Card>

      {/* Quick Renew Modal from Check-in Desk */}
      <Modal
        open={renewOpen}
        onCancel={() => setRenewOpen(false)}
        onOk={handleQuickRenew}
        title={selectedMember ? `Gia hạn nhanh cho ${selectedMember.fullName}` : ''}
        okText="Thu phí & Kích hoạt ngay"
        cancelText="Hủy"
      >
        <Form form={renewForm} layout="vertical" requiredMark={false}>
          <Form.Item
            name="packageId"
            label="Chọn gói thành viên"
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
            <Select
              options={[
                { value: 'Tiền mặt', label: 'Tiền mặt tại quầy' },
                { value: 'Chuyển khoản QR', label: 'Chuyển khoản VietQR' },
                { value: 'VNPay', label: 'VNPay / Thẻ POS' },
              ]}
            />
          </Form.Item>
        </Form>
      </Modal>
    </div>
  );
}
