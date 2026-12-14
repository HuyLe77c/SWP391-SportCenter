import { useMemo, useRef, useState } from 'react';
import { Alert, Button, Card, Input, Select, Table, Tag } from 'antd';
import dayjs from 'dayjs';
import {
  AlertTriangle,
  Camera,
  CheckCircle2,
  ScanLine,
  Search,
  Users,
} from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import StatCard from '@/components/common/StatCard';
import QrCheckinScannerModal from '@/components/receptionist/QrCheckinScannerModal';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ENV } from '@/config/env';
import { ROLES } from '@/constants/roles';
import { formatDate } from '@/utils/format';
import { membershipColors, membershipLabels, membershipName } from '@/utils/membership';
import { notify } from '@/utils/notify';

export default function ReceptionistCheckinPage() {
  const { users, checkins, todayCheckinBookings, checkinDayState, recordCheckin, getMemberMembership, membershipSnapshot } = useData();
  const { user: staff } = useAuth();
  const actorName = `${staff?.fullName || 'Lễ tân'} (${staff?.role || 'Receptionist'})`;

  const [query, setQuery] = useState('');
  const [bookingCodeInput, setBookingCodeInput] = useState('');
  const [checkingIn, setCheckingIn] = useState(false);
  const [selectedId, setSelectedId] = useState(null);
  const [qrScannerOpen, setQrScannerOpen] = useState(false);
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

  const busy = useRef(false);
  const [bookingId, setBookingId] = useState(null);
  const selectedMember = members.find((member) => member.id === selectedId);
  const bookingsAvailable = ENV.USE_MOCK || checkinDayState === 'loaded';
  const memberBookings = (bookingsAvailable ? todayCheckinBookings || [] : []).filter(
    (booking) => selectedMember?.memberId && booking.memberId === selectedMember.memberId &&
      booking.bookingId && !booking.checkedIn,
  );
  const selectedBooking = memberBookings.find((booking) => booking.bookingId === bookingId);

  const todayStr = dayjs().format('YYYY-MM-DD');
  const todayCheckins = useMemo(
    () =>
      (checkins || []).filter(
        (c) => (c.checkedInAt || '').startsWith(todayStr) || c.date === todayStr
      ),
    [checkins, todayStr]
  );

  const checkinBlockReason = !selectedMember
    ? 'Vui lòng chọn hội viên để check-in.'
    : !ENV.USE_MOCK && !selectedBooking
      ? 'Vui lòng chọn lượt đặt lớp hoặc nhập mã booking.'
      : null;

  const submitCheckin = async (target, clearCode = false) => {
    if (busy.current) return;
    busy.current = true;
    setCheckingIn(true);
    try {
      const res = await recordCheckin(target, actorName);
      if (!res?.ok) {
        notify.error(res?.message || 'Check-in thất bại.');
        return;
      }
      notify.success(res.message);
      if (clearCode) setBookingCodeInput('');
      setBookingId(null);
    } finally {
      busy.current = false;
      setCheckingIn(false);
    }
  };

  const handleCheckin = () => {
    if (checkinBlockReason) return;
    return submitCheckin(ENV.USE_MOCK ? selectedMember.id : { bookingId: selectedBooking.bookingId });
  };

  const handleBookingCheckin = (target) => submitCheckin(target, true);

  // Xử lý mã QR được quét từ Webcam hoặc ảnh tải lên
  const handleQrDecoded = async (rawText) => {
    const clean = String(rawText || '').trim();
    if (!clean) return { ok: false, message: 'Mã QR trống hoặc không hợp lệ.' };

    // Case 1: Thẻ định danh hội viên (SPORTHUB:MEMBER:<mã hội viên>)
    if (clean.toUpperCase().startsWith('SPORTHUB:MEMBER:')) {
      const code = clean.slice('SPORTHUB:MEMBER:'.length).trim();
      const matchedMember = members.find(
        (m) =>
          m.code?.toLowerCase() === code.toLowerCase() ||
          m.memberNumber?.toLowerCase() === code.toLowerCase() ||
          String(m.id) === code
      );
      if (!matchedMember) {
        return {
          ok: false,
          title: 'Không tìm thấy hội viên',
          message: `Không tìm thấy hồ sơ hội viên đang hoạt động khớp với mã "${code}".`,
        };
      }

      if (ENV.USE_MOCK) {
        const res = await recordCheckin(matchedMember.id, actorName);
        if (res?.ok) {
          notify.success(res.message);
          return {
            ok: true,
            title: 'Check-in thành công!',
            memberName: matchedMember.fullName,
            className: membershipName(matchedMember.membership),
            message: res.message,
          };
        }
        return { ok: false, title: 'Không thể check-in', message: res?.message || 'Check-in thất bại.' };
      }

      const pendingToday = (todayCheckinBookings || []).filter(
        (b) => matchedMember.memberId && b.memberId === matchedMember.memberId && b.bookingId && !b.checkedIn
      );
      if (pendingToday.length === 1) {
        const target = pendingToday[0];
        const res = await recordCheckin(
          { bookingId: target.bookingId, bookingNumber: target.bookingNumber },
          actorName
        );
        if (res?.ok) {
          notify.success(res.message);
          return {
            ok: true,
            title: 'Check-in thành công!',
            memberName: res?.data?.memberName || target.memberName,
            className: res?.data?.className || target.className,
            message: res.message,
          };
        }
        return { ok: false, title: 'Không thể check-in', message: res?.message || 'Check-in thất bại.' };
      }

      setSelectedId(matchedMember.id);
      setQuery(matchedMember.code || matchedMember.fullName || '');
      return {
        ok: false,
        title: `Đã nhận diện hội viên ${matchedMember.fullName}`,
        memberName: matchedMember.fullName,
        message:
          pendingToday.length > 1
            ? `Hội viên có ${pendingToday.length} buổi học hôm nay — đã chọn sẵn trên quầy để Lễ tân chọn đúng buổi check-in.`
            : 'Hội viên chưa có lượt đặt lớp chờ check-in trong ngày hôm nay.',
      };
    }

    // Case 2: Mã QR chứa bookingNumber (VD: BK-20261211-XXXXXX) -> Gọi thẳng POST /api/v1/check-ins
    const res = await recordCheckin({ bookingNumber: clean }, actorName);
    if (res?.ok) {
      notify.success(res.message);
      return {
        ok: true,
        title: 'Check-in thành công!',
        memberName: res?.data?.memberName || '',
        className: res?.data?.className || '',
        message: res.message,
      };
    }
    return {
      ok: false,
      title: 'Check-in không thành công',
      message: res?.message || 'Mã QR không hợp lệ hoặc ngoài khung giờ check-in.',
    };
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
      render: (name, r) => {
        const matched = members.find((m) => m.memberId === r.memberId || m.id === r.memberId);
        const displayCode =
          r.memberNumber ||
          matched?.code ||
          r.bookingNumber ||
          (typeof r.memberId === 'number' ? `HV-${String(r.memberId).padStart(3, '0')}` : 'Hội viên');
        return (
          <div>
            <p className="font-semibold text-[#111827] dark:text-white">{name}</p>
            <p className="font-mono text-xs text-[#6B7280] dark:text-[#9CA3AF]">
              {displayCode} · {r.phone}
            </p>
          </div>
        );
      },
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
        subtitle="Tìm nhanh theo SĐT / mã thẻ, quét mã QR thẻ hội viên bằng Webcam và xác nhận vào tập trong 1 chạm"
        extra={
          <Button
            type="primary"
            size="large"
            icon={<Camera className="h-4 w-4" />}
            onClick={() => setQrScannerOpen(true)}
          >
            Quét QR bằng Camera
          </Button>
        }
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
                Lịch đặt lớp hôm nay — Check-in trực tiếp {bookingsAvailable && `(${(todayCheckinBookings || []).length} lượt)`}
              </span>
              <div className="flex flex-wrap items-center gap-2">
                <Input
                  size="small"
                  allowClear
                  placeholder="Nhập mã Booking (VD: BK-...)"
                  value={bookingCodeInput}
                  disabled={checkingIn}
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
                <Button
                  size="small"
                  icon={<Camera className="h-3.5 w-3.5 text-emerald-600" />}
                  onClick={() => setQrScannerOpen(true)}
                >
                  Quét QR
                </Button>
              </div>
            </div>
          }
        >
          {!bookingsAvailable ? (
            checkinDayState === 'error'
              ? <Alert type="error" message="Không tải được lịch đặt lớp hôm nay." />
              : checkinDayState === 'unknown'
                ? <Alert type="warning" message="Phản hồi thiếu dữ liệu lịch đặt lớp hôm nay." />
                : <p>Đang tải lịch đặt lớp hôm nay…</p>
          ) : (todayCheckinBookings || []).length === 0 ? (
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
          onChange={(e) => {
            setQuery(e.target.value);
            setSelectedId(null);
            setBookingId(null);
          }}
          className="mb-4"
        />

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
          {matchedMembers.map((m) => {
            const active = selectedMember?.id === m.id;
            return (
              <button
                key={m.id}
                type="button"
                onClick={() => {
                  setSelectedId(m.id);
                  setBookingId(null);
                }}
                className={`rounded-2xl border border-t-4 p-3.5 text-left transition ${
                  m.membership.status === 'Expired'
                    ? 'border-t-rose-500'
                    : m.membership.status === 'ExpiringSoon'
                      ? 'border-t-amber-500'
                      : m.membership.status === 'Active'
                        ? 'border-t-emerald-500'
                        : 'border-t-slate-300'
                } ${
                  active
                    ? m.membership.status === 'Expired'
                      ? 'border-[#BE123C] bg-[#FFF1F2] ring-2 ring-[#BE123C]/30 dark:border-[#FB7185] dark:bg-[#881337]/20'
                      : 'border-indigo-600 bg-indigo-50/60 ring-2 ring-indigo-600/25 dark:border-indigo-400 dark:bg-indigo-500/15'
                    : 'border-slate-200 bg-white hover:border-indigo-400 hover:shadow-sm dark:border-[#242938] dark:bg-[#141822] dark:hover:border-indigo-400'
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
              {!ENV.USE_MOCK && (
                <Select
                  className="mt-2 w-full"
                  placeholder="Chọn lượt đặt lớp"
                  value={selectedBooking?.bookingId}
                  onChange={setBookingId}
                  disabled={checkingIn}
                  options={memberBookings.map((booking) => ({
                    value: booking.bookingId,
                    label: [booking.className, booking.timeWindow, booking.bookingNumber].filter(Boolean).join(' · '),
                  }))}
                />
              )}
              {checkinBlockReason && <p role="status" className="mt-1 text-xs">{checkinBlockReason}</p>}
            </div>
            <Button
              type={checkinBlockReason ? 'default' : 'primary'}
              danger={Boolean(checkinBlockReason)}
              size="large"
              icon={<CheckCircle2 className="h-4 w-4" />}
              onClick={handleCheckin}
              disabled={Boolean(checkinBlockReason)}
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
          pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
          locale={{ emptyText: 'Chưa có lượt check-in nào trong ngày hôm nay.' }}
        />
      </Card>

      {/* Modal Quét QR Webcam & Ảnh Check-in */}
      <QrCheckinScannerModal
        open={qrScannerOpen}
        onClose={() => setQrScannerOpen(false)}
        onDecodedCode={handleQrDecoded}
      />
    </div>
  );
}
