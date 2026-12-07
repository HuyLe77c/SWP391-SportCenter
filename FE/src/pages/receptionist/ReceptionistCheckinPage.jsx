import { useMemo, useState } from 'react';
import { Alert, Button, Card, Input, Table, Tag } from 'antd';
import dayjs from 'dayjs';
import {
  AlertTriangle,
  CheckCircle2,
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
import { formatDate } from '@/utils/format';
import { useMemberEntitlement } from '@/hooks/useMemberEntitlement';
import { membershipColors, membershipLabels, membershipName } from '@/utils/membership';
import { notify } from '@/utils/notify';

export default function ReceptionistCheckinPage() {
  const { users, checkins, todayCheckinBookings, recordCheckin, getMemberMembership, membershipSnapshot } = useData();
  const { user: staff } = useAuth();
  const actorName = `${staff?.fullName || 'Lễ tân'} (${staff?.role || 'Receptionist'})`;

  const [query, setQuery] = useState('');
  const [bookingCodeInput, setBookingCodeInput] = useState('');
  const [checkingIn, setCheckingIn] = useState(false);
  const [selectedId, setSelectedId] = useState(null);
  const members = useMemo(
    () => users.filter((u) => u.role === ROLES.MEMBER && u.status === 'Active').map((member) => ({
      ...member,
      code: member.memberNumber || `HV-${String(member.id).padStart(3, '0')}`,
      membership: getMemberMembership(member),
    })),
    [users, getMemberMembership],
  );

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

  const entitlement = useMemberEntitlement(selectedMember?.memberId, undefined, membershipSnapshot);
  const selectedBooking = todayCheckinBookings?.find(
    (booking) => booking.memberId === selectedMember?.memberId && !booking.checkedIn,
  );

  const todayStr = dayjs().format('YYYY-MM-DD');
  const todayCheckins = useMemo(
    () =>
      (checkins || []).filter(
        (c) => (c.checkedInAt || '').startsWith(todayStr) || c.date === todayStr
      ),
    [checkins, todayStr]
  );

  const getCheckinBlockReason = () => {
    if (!selectedMember) return 'Vui lòng chọn hội viên để Check-in.';
    if (selectedMember.status !== 'Active') {
      return `Hội viên "${selectedMember.fullName}" đang bị khóa, không thể Check-in.`;
    }
    if (!ENV.USE_MOCK && entitlement.error) {
      return `Không kiểm tra được gói thành viên: ${entitlement.error}`;
    }
    if (selectedMember.membership?.status === 'Expired') {
      return `Gói thành viên của "${selectedMember.fullName}" đã hết hạn. Vui lòng gia hạn gói trước khi Check-in!`;
    }
    if (selectedMember.membership?.status === 'None' || (!ENV.USE_MOCK && entitlement.data && !entitlement.data.allowed)) {
      return `Hội viên "${selectedMember.fullName}" chưa có gói thành viên đang hoạt động!`;
    }
    if (!ENV.USE_MOCK && !selectedBooking) {
      return `Hội viên "${selectedMember.fullName}" chưa có lịch đặt lớp (Booking) nào diễn ra trong ngày hôm nay (${dayjs().format('DD/MM/YYYY')}) để Check-in.`;
    }
    return null;
  };

  const checkinBlockReason = getCheckinBlockReason();

  const handleCheckin = async () => {
    if (checkinBlockReason) {
      notify.error(checkinBlockReason);
      return;
    }
    if (!selectedMember) return;
    setCheckingIn(true);
    try {
      const res = await recordCheckin(
        selectedBooking ? { bookingId: selectedBooking.bookingId } : selectedMember.id,
        actorName,
      );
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
          title="Hội viên có gói còn hạn"
          value={members.filter((m) => m.membership.status === 'Active').length}
          subtitle="Theo trạng thái gói tập"
          icon={Users}
          accent="blue"
        />
        <StatCard
          title="Hội viên hết hạn gói"
          value={members.filter((m) => m.membership.status === 'Expired').length}
          subtitle="Cần cảnh báo & gia hạn tại quầy"
          icon={AlertTriangle}
          accent="rose"
        />
      </div>

      {(membershipSnapshot?.status === 'Error' || membershipSnapshot?.memberError) && (
        <Alert type="error" showIcon className="mb-4"
          message={membershipSnapshot.memberError || 'Không tải được dữ liệu gói tập'}
          description={membershipSnapshot.error}
        />
      )}

      {/* Live BE Today Bookings & Booking Number Check-in Panel */}
      {(!ENV.USE_MOCK || (todayCheckinBookings || []).length > 0) && (
        <Card
          className="mb-6 rounded-xl"
          title={
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="font-bold">
                Lịch đặt lớp hôm nay — Check-in trực tiếp ({(todayCheckinBookings || []).length} lượt)
              </span>
              <div className="flex flex-wrap items-center gap-2">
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
                  className="w-full sm:w-[220px]"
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
                    {row.membershipStatus && (
                      <Tag color={membershipColors[row.membershipStatus]} className="m-0">
                        {membershipLabels[row.membershipStatus] || membershipLabels.Unknown}
                      </Tag>
                    )}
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
                    ? m.membership.status === 'Expired'
                      ? 'border-[#BE123C] bg-[#FFF1F2] ring-2 ring-[#BE123C]/30 dark:border-[#FB7185] dark:bg-[#881337]/20'
                      : 'border-[#0F766E] bg-[#F0FDF9] ring-2 ring-[#0F766E]/30 dark:border-[#2DD4BF] dark:bg-[#0F766E]/20'
                    : 'border-[#E5E7EB] bg-white hover:border-[#0F766E] dark:border-[#242938] dark:bg-[#141822] dark:hover:border-[#2DD4BF]'
                }`}
              >
                <div className="flex items-center justify-between gap-2">
                  <span className="font-mono text-xs font-bold text-[#6B7280] dark:text-[#9CA3AF]">
                    {m.code}
                  </span>
                  <Tag color={membershipColors[m.membership.status]} className="m-0 font-semibold">
                    {membershipLabels[m.membership.status]}
                  </Tag>
                </div>
                <p className="mt-1.5 text-sm font-bold text-[#111827] dark:text-white">
                  {m.fullName}
                </p>
                <p className="mt-0.5 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                  {m.phone} · {membershipName(m.membership)}
                </p>
              </button>
            );
          })}
        </div>

        {selectedMember && (
          <div className="mt-5 flex flex-col justify-between gap-4 rounded-2xl border-2 border-[#0F766E] p-5 dark:border-[#2DD4BF] md:flex-row md:items-center">
            <div>
              <Tag color={membershipColors[selectedMember.membership.status]}>
                {membershipLabels[selectedMember.membership.status]}
              </Tag>
              <h3 className="mt-2.5 text-lg font-extrabold text-[#111827] dark:text-white">
                {selectedMember.fullName} ({selectedMember.code})
              </h3>
              <p className="mt-1 text-xs text-[#374151] dark:text-[#E5E7EB]">
                {membershipName(selectedMember.membership)} · Hạn: {formatDate(selectedMember.membership.selected?.endAt)}
              </p>
              {entitlement.loading && <p>Đang kiểm tra quyền sử dụng gói…</p>}
              {checkinBlockReason ? (
                <p role="alert" className="mt-1.5 text-xs font-semibold text-[#BE123C] dark:text-[#FB7185]">
                  ⚠ {checkinBlockReason}
                </p>
              ) : (
                entitlement.data?.reason && (
                  <p className="mt-1 text-xs font-medium text-[#0F766E] dark:text-[#2DD4BF]">
                    ✓ Sẵn sàng Check-in ({selectedBooking?.className || 'Hợp lệ'})
                  </p>
                )
              )}
            </div>
            <Button
              type={checkinBlockReason ? 'default' : 'primary'}
              danger={Boolean(checkinBlockReason)}
              size="large"
              icon={<CheckCircle2 className="h-4 w-4" />}
              onClick={handleCheckin}
              loading={checkingIn}
              className="font-bold"
            >
              Xác nhận Check-in ngay
            </Button>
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

    </div>
  );
}
