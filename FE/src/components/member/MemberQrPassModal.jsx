import { useEffect, useMemo, useState } from 'react';
import { Avatar, Button, Modal, Select, Spin, Tag } from 'antd';
import dayjs from 'dayjs';
import QRCode from 'qrcode';
import {
  Activity,
  CalendarDays,
  Copy,
  Download,
  MapPin,
  QrCode,
  ShieldCheck,
  Sparkles,
} from 'lucide-react';
import { useAuth } from '@/contexts/AuthContext';
import { useData } from '@/contexts/DataContext';
import { formatDate } from '@/utils/format';
import { notify } from '@/utils/notify';

/**
 * Thẻ Hội viên Điện tử (Digital Member QR Pass)
 * - Tự động tạo mã QR chứa bookingNumber của buổi tập sắp tới (tương thích 100% POST /api/v1/check-ins)
 * - Nếu chưa có buổi đặt nào, tạo mã QR định danh hội viên (SPORTHUB:MEMBER:<code>) để lễ tân tra cứu nhanh
 */
export default function MemberQrPassModal({ open, onClose, initialClassId = null }) {
  const { user } = useAuth();
  const { users, classes, bookings, getMemberMembership } = useData();

  const currentMember = useMemo(
    () => users.find((u) => u.id === user?.id) || user,
    [users, user]
  );

  const membership = getMemberMembership(currentMember);
  const memberCode =
    currentMember?.memberNumber ||
    user?.memberNumber ||
    `HV-${String(currentMember?.id || '001').slice(0, 8).toUpperCase()}`;

  // Danh sách các lượt đặt lớp Confirmed sắp tới (ghép thông tin lớp)
  const upcomingBookings = useMemo(() => {
    const uid = user?.id;
    const mid = user?.memberId;
    const confirmed = (bookings || []).filter(
      (b) =>
        ((uid && b.memberId === uid) || (mid && b.memberId === mid)) &&
        b.status === 'Confirmed' &&
        b.sessionStatus !== 'Cancelled'
    );
    return confirmed
      .map((b) => {
        const cls = classes.find((c) => c.id === b.classId || (b.sessionId && c.sessionId === b.sessionId));
        return {
          key: b.bookingId || b.id,
          bookingId: b.bookingId || b.id,
          bookingNumber: b.bookingNumber || '',
          classId: b.classId,
          className: b.className || cls?.name || 'Buổi tập đã đặt',
          sportName: b.sportName || cls?.sportName || '',
          startAt: b.startAt || cls?.raw?.startAt || null,
          dateLabel: b.startAt
            ? dayjs(b.startAt).format('DD/MM/YYYY')
            : cls?.sessionDate || cls?.dayOfWeek || '',
          timeLabel: b.startAt
            ? `${dayjs(b.startAt).format('HH:mm')}${b.endAt ? ` – ${dayjs(b.endAt).format('HH:mm')}` : ''}`
            : cls
              ? `${cls.startTime} – ${cls.endTime}`
              : '',
          roomName: b.location || cls?.roomName || 'Phòng tập chính',
        };
      })
      .sort((a, b) => {
        const ta = a.startAt ? dayjs(a.startAt).valueOf() : Number.MAX_SAFE_INTEGER;
        const tb = b.startAt ? dayjs(b.startAt).valueOf() : Number.MAX_SAFE_INTEGER;
        return ta - tb;
      });
  }, [bookings, classes, user]);

  const [selectedBookingKey, setSelectedBookingKey] = useState(null);
  const [qrDataUrl, setQrDataUrl] = useState('');
  const [generating, setGenerating] = useState(false);

  useEffect(() => {
    if (!open) return;
    if (initialClassId) {
      const matched = upcomingBookings.find((b) => b.classId === initialClassId);
      if (matched) {
        setSelectedBookingKey(matched.key);
        return;
      }
    }
    setSelectedBookingKey(upcomingBookings[0]?.key || null);
  }, [open, initialClassId, upcomingBookings]);

  const activeBooking = useMemo(
    () => upcomingBookings.find((b) => b.key === selectedBookingKey) || upcomingBookings[0] || null,
    [upcomingBookings, selectedBookingKey]
  );

  const isBookingPass = Boolean(activeBooking?.bookingNumber);
  const qrPayload = isBookingPass
    ? activeBooking.bookingNumber
    : `SPORTHUB:MEMBER:${memberCode}`;

  useEffect(() => {
    if (!open || !qrPayload) return undefined;
    let cancelled = false;
    setGenerating(true);
    QRCode.toDataURL(qrPayload, {
      width: 280,
      margin: 2,
      errorCorrectionLevel: 'M',
      color: {
        dark: '#0F172A',
        light: '#FFFFFF',
      },
    })
      .then((url) => {
        if (!cancelled) setQrDataUrl(url);
      })
      .catch(() => {
        if (!cancelled) setQrDataUrl('');
      })
      .finally(() => {
        if (!cancelled) setGenerating(false);
      });
    return () => {
      cancelled = true;
    };
  }, [open, qrPayload]);

  const handleCopyCode = async () => {
    try {
      await navigator.clipboard.writeText(qrPayload);
      notify.success(`Đã sao chép mã: ${qrPayload}`);
    } catch {
      notify.info(`Mã check-in của bạn: ${qrPayload}`);
    }
  };

  const handleDownloadQr = () => {
    if (!qrDataUrl) return;
    const link = document.createElement('a');
    link.href = qrDataUrl;
    link.download = `SportHub-QR-${isBookingPass ? activeBooking.bookingNumber : memberCode}.png`;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    notify.success('Đã tải ảnh mã QR Check-in (PNG) về thiết bị!');
  };

  const statusMeta =
    membership?.status === 'Active'
      ? { label: 'GÓI ĐANG HOẠT ĐỘNG', color: 'bg-emerald-500/20 text-emerald-300 border-emerald-400/40' }
      : membership?.status === 'ExpiringSoon'
        ? { label: 'SẮP HẾT HẠN', color: 'bg-amber-500/20 text-amber-300 border-amber-400/40' }
        : { label: 'CHƯA KÍCH HOẠT GÓI', color: 'bg-rose-500/20 text-rose-300 border-rose-400/40' };

  return (
    <Modal
      open={open}
      onCancel={onClose}
      footer={null}
      width={460}
      centered
      title={
        <div className="flex items-center gap-2">
          <QrCode className="h-5 w-5 text-indigo-600" />
          <span className="font-bold">Thẻ Hội viên Điện tử (QR Check-in Pass)</span>
        </div>
      }
    >
      <div className="mt-3 space-y-4">
        {/* Chọn buổi học cần check-in nếu có nhiều lịch đặt */}
        {upcomingBookings.length > 0 && (
          <div>
            <label className="mb-1 block text-xs font-bold text-slate-600 dark:text-slate-300">
              Chọn buổi tập để xuất mã QR Check-in:
            </label>
            <Select
              value={activeBooking?.key}
              onChange={setSelectedBookingKey}
              className="w-full"
              options={upcomingBookings.map((b) => ({
                value: b.key,
                label: `${b.className}${b.dateLabel ? ` · ${b.dateLabel}` : ''}${b.timeLabel ? ` (${b.timeLabel})` : ''}`,
              }))}
            />
          </div>
        )}

        {/* VIP Digital Card */}
        <div className="relative overflow-hidden rounded-3xl bg-gradient-to-br from-[#080B12] via-[#131B3A] to-[#0F4C5C] p-5 text-white shadow-xl">
          {/* Decorative glow */}
          <div className="pointer-events-none absolute -right-12 -top-12 h-40 w-40 rounded-full bg-emerald-400/20 blur-2xl" />
          <div className="pointer-events-none absolute -bottom-10 -left-10 h-36 w-36 rounded-full bg-indigo-500/25 blur-2xl" />

          {/* Header thương hiệu */}
          <div className="relative flex items-center justify-between gap-2">
            <div className="flex items-center gap-2">
              <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-white/15 backdrop-blur-sm">
                <Activity className="h-4 w-4 text-emerald-300" />
              </div>
              <div>
                <p className="text-xs font-black tracking-[0.14em] text-white">SPORTHUB PASS</p>
                <p className="text-[10px] text-indigo-200">DIGITAL MEMBER ACCESS</p>
              </div>
            </div>
            <span className={`rounded-full border px-2.5 py-0.5 text-[10px] font-extrabold ${statusMeta.color}`}>
              {statusMeta.label}
            </span>
          </div>

          {/* Thông tin hội viên */}
          <div className="relative mt-4 flex items-center gap-3 rounded-2xl bg-white/10 p-3 backdrop-blur-sm">
            <Avatar
              size={44}
              src={currentMember?.avatarUrl || undefined}
              style={{ backgroundColor: '#10B981', fontWeight: 800 }}
            >
              {currentMember?.avatar || currentMember?.fullName?.charAt(0) || 'H'}
            </Avatar>
            <div className="min-w-0 flex-1">
              <p className="truncate text-sm font-extrabold text-white">
                {currentMember?.fullName || 'Hội viên SportHub'}
              </p>
              <p className="font-mono text-xs text-emerald-300">{memberCode}</p>
            </div>
            <div className="text-right">
              <p className="text-[10px] text-indigo-200">
                {membership?.selected?.planNameAtPurchase || membership?.selected?.planName || 'Chưa có gói'}
              </p>
              {membership?.selected?.endAt && (
                <p className="font-mono text-[11px] font-semibold text-white">
                  Hạn: {formatDate(membership.selected.endAt)}
                </p>
              )}
            </div>
          </div>

          {/* Mã QR trung tâm */}
          <div className="relative mt-4 flex flex-col items-center rounded-2xl bg-white p-4 text-slate-900 shadow-inner">
            {generating ? (
              <div className="flex h-52 w-52 items-center justify-center">
                <Spin />
              </div>
            ) : qrDataUrl ? (
              <img src={qrDataUrl} alt="SportHub Check-in QR" className="h-52 w-52 object-contain" />
            ) : (
              <div className="flex h-52 w-52 items-center justify-center text-xs text-slate-400">
                Không tạo được mã QR
              </div>
            )}

            <div className="mt-2 flex items-center gap-1.5">
              <Tag color={isBookingPass ? 'green' : 'blue'} className="m-0 font-mono text-xs font-bold">
                {qrPayload}
              </Tag>
              <button
                type="button"
                onClick={handleCopyCode}
                title="Sao chép mã"
                className="rounded p-1 text-slate-500 transition hover:bg-slate-100 hover:text-slate-900"
              >
                <Copy className="h-3.5 w-3.5" />
              </button>
            </div>

            {activeBooking ? (
              <div className="mt-2.5 w-full rounded-xl bg-slate-50 px-3 py-2 text-center">
                <p className="text-xs font-extrabold text-slate-900">{activeBooking.className}</p>
                <div className="mt-1 flex flex-wrap items-center justify-center gap-2 text-[11px] text-slate-600">
                  <span className="inline-flex items-center gap-1">
                    <CalendarDays className="h-3 w-3 text-emerald-600" />
                    {activeBooking.dateLabel} · {activeBooking.timeLabel}
                  </span>
                  <span className="inline-flex items-center gap-1">
                    <MapPin className="h-3 w-3 text-amber-500" />
                    {activeBooking.roomName}
                  </span>
                </div>
              </div>
            ) : (
              <p className="mt-2 text-center text-[11px] text-slate-500">
                Mã thẻ định danh hội viên — đặt lớp học để xuất mã QR check-in tự động theo từng buổi tập.
              </p>
            )}
          </div>

          <div className="relative mt-3 flex items-center justify-center gap-1.5 text-[11px] text-emerald-200">
            <ShieldCheck className="h-3.5 w-3.5" />
            <span>Đưa mã QR này trước Camera quầy Lễ tân để Check-in 1 chạm</span>
          </div>
        </div>

        {/* Nút thao tác */}
        <div className="flex flex-wrap items-center justify-between gap-2">
          <Button icon={<Download className="h-4 w-4" />} onClick={handleDownloadQr} disabled={!qrDataUrl}>
            Tải ảnh QR (PNG)
          </Button>
          <Button
            type="primary"
            icon={<Sparkles className="h-4 w-4" />}
            onClick={onClose}
          >
            Đóng thẻ
          </Button>
        </div>
      </div>
    </Modal>
  );
}
