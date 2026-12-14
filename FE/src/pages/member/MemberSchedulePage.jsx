import { useMemo, useState } from 'react';
import { Alert, Avatar, Button, Card, Empty, Modal, Popconfirm, Spin, Switch, Table, Tabs, Tag } from 'antd';
import dayjs from 'dayjs';
import { notify } from '@/utils/notify';
import { useNavigate } from 'react-router-dom';
import { CalendarDays, Headphones, HeartPulse, History, MapPin, Plus, QrCode, Trash2, UserCheck } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import WeeklyTimetable from '@/components/common/WeeklyTimetable';
import MemberQrPassModal from '@/components/member/MemberQrPassModal';
import { ENV } from '@/config/env';
import { translateAuditDetail } from '@/utils/viTranslator';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';

export default function MemberSchedulePage() {
  const { classes, sports, users, bookings, cancelBooking, getMemberMembership, apiLoading, membershipSnapshot } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();
  const membership = getMemberMembership(user);
  const isSyncing = apiLoading || (!ENV.USE_MOCK && !membershipSnapshot);

  const [showFullSchedule, setShowFullSchedule] = useState(true);
  const [selectedCoach, setSelectedCoach] = useState(null);
  const [lateCancelHint, setLateCancelHint] = useState(null); // { classId, message }
  const [qrPassOpen, setQrPassOpen] = useState(false);
  const [qrPassClassId, setQrPassClassId] = useState(null);

  const openQrPass = (classId = null) => {
    setQrPassClassId(classId);
    setQrPassOpen(true);
  };

  const myAllBookings = useMemo(() => {
    const uid = user?.id;
    const mid = user?.memberId;
    return (bookings || []).filter(
      (b) => (uid && b.memberId === uid) || (mid && b.memberId === mid)
    );
  }, [bookings, user]);

  const myClasses = useMemo(() => {
    const bookedIds = myAllBookings
      .filter((b) => b.status === 'Confirmed' && b.sessionStatus !== 'Cancelled')
      .map((b) => b.classId);
    return classes
      .filter((c) => bookedIds.includes(c.id))
      .sort((a, b) => a.raw?.startAt && b.raw?.startAt
        ? Date.parse(a.raw.startAt) - Date.parse(b.raw.startAt)
        : a.startTime.localeCompare(b.startTime));
  }, [classes, myAllBookings]);

  const bookedIds = myClasses.map((c) => c.id);
  const classSchedule = useMemo(() => {
    const classIds = new Set(myClasses.map((c) => c.classId ?? c.id));
    for (const booking of myAllBookings) {
      if (booking.courseId && booking.status === 'Confirmed' && booking.sessionStatus !== 'Cancelled') {
        classIds.add(booking.courseId);
      }
    }
    return classes.filter((c) => classIds.has(c.classId ?? c.id)
      && c.status !== 'Closed' && c.sessionStatus !== 'Cancelled');
  }, [classes, myClasses, myAllBookings]);

  const nextSession = myClasses[0] || null;

  const historyBookings = useMemo(() => {
    const now = dayjs();
    const activeClassIdSet = new Set(myClasses.map((c) => c.id));
    return myAllBookings
      .filter((b) => {
        const isCancelled = b.status === 'Cancelled' || b.sessionStatus === 'Cancelled';
        const isPast = Boolean(b.startAt && dayjs(b.startAt).isBefore(now));
        const isNotInUpcoming = !activeClassIdSet.has(b.classId);
        return isCancelled || isPast || isNotInUpcoming;
      })
      .sort((a, b) => {
        const ta = a.startAt ? dayjs(a.startAt).valueOf() : dayjs(a.bookedAt).valueOf();
        const tb = b.startAt ? dayjs(b.startAt).valueOf() : dayjs(b.bookedAt).valueOf();
        return tb - ta;
      });
  }, [myAllBookings, myClasses]);

  const handleCancel = async (classId) => {
    const res = await cancelBooking(user.id, classId);
    if (res?.ok) {
      setLateCancelHint(null);
      notify.info(res.message);
      return { ok: true, isLateCancel: false };
    }
    const msg = res?.message || 'Hủy đăng ký lớp thất bại.';
    notify.error(msg);
    const isLateCancel =
      res?.code === 'BOOKING_CANCELLATION_EXPIRED' ||
      /12|hạn|deadline|trước giờ|quá thời hạn|cancellation/i.test(msg);
    if (isLateCancel) {
      setLateCancelHint({ classId, message: msg });
    }
    return { ok: false, isLateCancel };
  };

  const openCoach = (coachIdOrCls) => {
    const coachId = typeof coachIdOrCls === 'object' ? coachIdOrCls?.coachId : coachIdOrCls;
    const fallbackName = typeof coachIdOrCls === 'object' ? coachIdOrCls?.coachName : null;
    const coach = users.find(
      (u) =>
        (coachId && (u.id === coachId || u.coachId === coachId || u.employeeId === coachId)) ||
        (fallbackName && u.fullName === fallbackName)
    );
    if (coach) {
      setSelectedCoach(coach);
      return;
    }
    if (fallbackName && fallbackName !== 'Chưa phân công') {
      setSelectedCoach({
        id: coachId,
        fullName: fallbackName,
        avatar: fallbackName.trim().split(/\s+/).slice(-2).map((w) => w[0]?.toUpperCase() || '').join(''),
        specialty: 'Huấn luyện viên thể thao',
      });
    }
  };

  const historyColumns = [
    {
      title: 'Lớp học & Mã đặt chỗ',
      key: 'class',
      render: (_, r) => {
        const matchedClass = classes.find((c) => c.id === r.classId);
        return (
          <div>
            <p className="font-semibold text-slate-900">
              {r.className || matchedClass?.name || 'Buổi học'}
            </p>
            <div className="mt-1 flex flex-wrap items-center gap-1.5">
              {r.bookingNumber && (
                <span className="font-mono text-xs text-slate-500">{r.bookingNumber}</span>
              )}
              {(r.sportName || matchedClass?.sportName) && (
                <Tag color="cyan" className="m-0 text-[11px]">
                  {r.sportName || matchedClass?.sportName}
                </Tag>
              )}
            </div>
          </div>
        );
      },
    },
    {
      title: 'Thời gian & Phòng tập',
      key: 'time',
      render: (_, r) => {
        const start = r.startAt ? dayjs(r.startAt) : null;
        const end = r.endAt ? dayjs(r.endAt) : null;
        return (
          <div className="text-xs text-slate-700">
            <p className="font-semibold">
              {start && start.isValid()
                ? `${start.format('DD/MM/YYYY')} · ${start.format('HH:mm')}${end && end.isValid() ? ` – ${end.format('HH:mm')}` : ''}`
                : r.bookedAt || '—'}
            </p>
            {r.location && <p className="mt-0.5 text-slate-500">{r.location}</p>}
          </div>
        );
      },
    },
    {
      title: 'Trạng thái',
      key: 'status',
      width: 170,
      render: (_, r) => {
        if (r.sessionStatus === 'Cancelled') {
          return <Tag color="volcano">Buổi học bị hủy</Tag>;
        }
        if (r.status === 'Cancelled') {
          return <Tag color="red">Đã hủy đăng ký</Tag>;
        }
        return <Tag color="blue">Đã diễn ra</Tag>;
      },
    },
    {
      title: 'Ghi chú / Lý do hủy',
      key: 'reason',
      render: (_, r) => (
        <div className="text-xs text-slate-600">
          {r.cancellationReason ? (
            <p>{translateAuditDetail(r.cancellationReason)}</p>
          ) : r.status === 'Cancelled' ? (
            <p>Hội viên hoặc trung tâm đã hủy lượt đặt</p>
          ) : (
            <p>—</p>
          )}
          {r.cancelledAt && (
            <p className="mt-0.5 text-[11px] text-slate-400">
              Hủy lúc: {dayjs(r.cancelledAt).format('DD/MM/YYYY HH:mm')}
            </p>
          )}
        </div>
      ),
    },
  ];

  return (
    <div>
      <PageHeader
        title="Lịch tập cá nhân & Thông tin HLV"
        subtitle="Theo dõi các buổi tập đã đăng ký trong tuần, lịch sử đã học / đã hủy và thông tin huấn luyện viên phụ trách"
        extra={
          <div className="flex flex-wrap items-center gap-2">
            <Button
              size="large"
              icon={<QrCode className="h-4 w-4 text-emerald-600" />}
              onClick={() => openQrPass(null)}
            >
              Thẻ QR Check-in
            </Button>
            <Button type="primary" size="large" icon={<Plus className="h-4 w-4" />} onClick={() => navigate('/member/classes')}>
              Đăng ký thêm lớp
            </Button>
          </div>
        }
      />

      {lateCancelHint && (
        <Alert
          type="warning"
          showIcon
          closable
          onClose={() => setLateCancelHint(null)}
          className="mb-5 rounded-2xl"
          message="Không thể tự hủy sát giờ học"
          description={`${lateCancelHint.message} Nếu có lý do đột xuất, bạn có thể gửi phiếu yêu cầu hỗ trợ để Lễ tân xem xét.`}
          action={
            <Button
              size="small"
              type="primary"
              icon={<Headphones className="h-3.5 w-3.5" />}
              onClick={() => navigate('/member/notices')}
            >
              Gửi yêu cầu hỗ trợ hủy sát giờ cho Lễ tân
            </Button>
          }
        />
      )}

      <div className="mb-6 grid grid-cols-1 gap-4 lg:grid-cols-3">
        <div className="flex flex-col justify-between gap-4 rounded-3xl bg-gradient-to-r from-slate-900 via-indigo-950 to-violet-900 p-6 text-white shadow-md lg:col-span-2">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span className="rounded-full bg-orange-500 px-3 py-1 text-xs font-extrabold uppercase tracking-wide text-white">
              {nextSession ? `Buổi tập sắp tới · ${nextSession.startTime}` : 'Lịch tập cá nhân'}
            </span>
            {nextSession && (
              <span className="text-xs font-semibold text-indigo-200">
                {nextSession.dayOfWeek}{nextSession.sessionDate ? ` · ${nextSession.sessionDate}` : ''}
              </span>
            )}
          </div>
          <div>
            <h2 className="text-xl font-black tracking-tight text-white sm:text-2xl">
              {nextSession ? nextSession.name : `Chào ${user?.fullName || 'bạn'}, sẵn sàng tập luyện hôm nay?`}
            </h2>
            <p className="mt-1 text-xs text-indigo-100">
              {nextSession
                ? `${nextSession.roomName || 'Phòng tập'} · HLV ${nextSession.coachName || 'Đang cập nhật'}`
                : 'Bạn chưa có lịch học sắp tới — hãy chọn lớp phù hợp và giữ chỗ ngay.'}
            </p>
          </div>
          <div className="flex flex-wrap items-center gap-2.5">
            <button
              type="button"
              onClick={() => openQrPass(nextSession?.id || null)}
              className="inline-flex cursor-pointer items-center gap-2 rounded-full bg-emerald-400 px-4 py-2 text-xs font-extrabold text-slate-950 shadow-sm transition hover:bg-emerald-300"
            >
              <QrCode className="h-4 w-4 shrink-0" />
              <span>Mở Thẻ QR Check-in</span>
            </button>
            <button
              type="button"
              onClick={() => navigate('/member/classes')}
              className="inline-flex cursor-pointer items-center gap-2 rounded-full bg-white px-4 py-2 text-xs font-extrabold text-slate-900 shadow-sm transition hover:bg-orange-400 hover:text-white"
            >
              <span>Đăng ký thêm lớp</span>
            </button>
            <button
              type="button"
              onClick={() => navigate('/member/health-calculator')}
              className="inline-flex cursor-pointer items-center gap-2 rounded-full border border-white/40 bg-white/15 px-4 py-2 text-xs font-bold text-white backdrop-blur-sm transition hover:bg-white/25"
            >
              <HeartPulse className="h-4 w-4 shrink-0 text-rose-300" />
              <span>Tính BMI / TDEE</span>
            </button>
          </div>
        </div>

        <div className="flex flex-col justify-between gap-3 rounded-3xl border border-slate-200 bg-white p-5 shadow-sm dark:border-[#242938] dark:bg-[#11141B]">
          <div className="flex items-center justify-between">
            <span className="rounded-full bg-emerald-50 px-2.5 py-0.5 text-xs font-extrabold text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-400">
              {membership?.status === 'Loading'
                ? 'Đang đồng bộ'
                : membership?.status === 'Active'
                  ? 'Đang hoạt động'
                  : membership?.status === 'ExpiringSoon'
                    ? 'Sắp hết hạn'
                    : 'Gói thành viên'}
            </span>
            <span className="text-xs font-bold text-slate-400">
              {isSyncing && myClasses.length === 0 ? 'Đang tải...' : `${myClasses.length} buổi đã đặt`}
            </span>
          </div>
          <div>
            <div className="text-base font-extrabold text-slate-900 dark:text-white">
              {membership?.selected?.planName || (membership?.status === 'Loading' ? 'Đang tải gói...' : 'Chưa đăng ký gói')}
            </div>
            <div className="mt-0.5 text-xs text-slate-500 dark:text-[#9CA3AF]">
              {membership?.selected?.endAt
                ? `Hạn đến ${dayjs(membership.selected.endAt).format('DD/MM/YYYY')}`
                : membership?.status === 'Loading'
                  ? 'Đang kiểm tra hạn sử dụng...'
                  : 'Chọn gói tập để mở khóa quyền lợi đặt lớp'}
            </div>
          </div>
          <Button
            block
            className="!rounded-xl !font-bold"
            onClick={() => navigate('/member/packages')}
          >
            Xem gói thành viên
          </Button>
        </div>
      </div>

      <Tabs
        defaultActiveKey="upcoming"
        items={[
          {
            key: 'upcoming',
            label: (
              <span className="inline-flex items-center gap-1.5 font-semibold">
                <CalendarDays className="h-4 w-4" /> Lịch học sắp tới ({myClasses.length})
              </span>
            ),
            children:
              isSyncing && classSchedule.length === 0 ? (
                <Card className="rounded-2xl py-12 text-center">
                  <Spin tip="Đang đồng bộ lịch tập của bạn..." />
                </Card>
              ) : classSchedule.length === 0 ? (
                <Card className="rounded-2xl py-12 text-center">
                  <Empty description="Bạn chưa đăng ký lớp học sắp tới nào">
                    <Button type="primary" onClick={() => navigate('/member/classes')}>
                      Khám phá danh sách lớp học
                    </Button>
                  </Empty>
                </Card>
              ) : (
                <>
                  {/* Weekly Schedule Board — Chia Ca Sáng & Chiều/Tối */}
                  <Card
                    title={
                      <span className="flex items-center gap-2 font-bold text-slate-900">
                        <CalendarDays className="h-5 w-5 text-[#0F766E] dark:text-[#2DD4BF]" />
                        Thời khóa biểu ({myClasses.length} buổi đã đặt)
                      </span>
                    }
                    className="mb-6 rounded-2xl border-slate-200/80 shadow-sm"
                  >
                    <label className="mb-4 flex items-center gap-2">
                      <Switch checked={showFullSchedule} onChange={setShowFullSchedule} />
                      Hiện cả các buổi chưa đặt của cùng lớp
                    </label>
                    <WeeklyTimetable
                      classes={showFullSchedule ? classSchedule : myClasses}
                      bookedIds={bookedIds}
                      sports={sports}
                      onCoachClick={openCoach}
                      renderDetailActions={(cls, closeDetail) => !bookedIds.includes(cls.id) ? (
                        <span>Bạn chưa đặt buổi này.</span>
                      ) : (
                        <>
                          {lateCancelHint?.classId === cls.id && (
                            <Button
                              type="primary"
                              icon={<Headphones className="h-3.5 w-3.5" />}
                              onClick={() => {
                                closeDetail();
                                navigate('/member/notices');
                              }}
                            >
                              Gửi yêu cầu hỗ trợ hủy sát giờ cho Lễ tân
                            </Button>
                          )}
                          <Popconfirm
                            title="Hủy đăng ký lớp học này?"
                            onConfirm={async () => {
                              const { ok, isLateCancel } = await handleCancel(cls.id);
                              if (ok || isLateCancel) closeDetail();
                            }}
                            okText="Hủy lớp"
                            cancelText="Giữ lại"
                            okButtonProps={{ danger: true }}
                          >
                            <Button type="primary" danger icon={<Trash2 className="h-3.5 w-3.5" />}>
                              Hủy lớp
                            </Button>
                          </Popconfirm>
                        </>
                      )}
                    />
                  </Card>

                  {/* List of enrolled classes */}
                  <Card
                    title={<span className="font-bold text-slate-900">Chi tiết các lớp đang theo học</span>}
                    className="rounded-2xl border-slate-200/80 shadow-sm"
                  >
                    <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
                      {myClasses.map((cls) => (
                        <div
                          key={cls.id}
                          className="flex flex-col justify-between gap-4 rounded-xl border border-slate-200 bg-white p-4 sm:flex-row sm:items-center"
                        >
                          <div className="space-y-1">
                            <div className="flex items-center gap-2">
                              <h4 className="font-bold text-slate-900">{cls.name}</h4>
                              <Tag color="cyan">{cls.sportName}</Tag>
                            </div>
                            <p className="flex items-center gap-2 text-xs text-slate-600">
                              <CalendarDays className="h-3.5 w-3.5 text-emerald-500" /> {cls.dayOfWeek}
                              {cls.sessionDate ? ` · ${cls.sessionDate}` : ''} ({cls.startTime} – {cls.endTime})
                            </p>
                            <p className="flex items-center gap-2 text-xs text-slate-600">
                              <MapPin className="h-3.5 w-3.5 text-amber-500" /> {cls.roomName}
                            </p>
                            <button
                              type="button"
                              onClick={() => openCoach(cls)}
                              className="flex items-center gap-1.5 text-xs font-semibold text-indigo-600 hover:underline"
                            >
                              <UserCheck className="h-3.5 w-3.5" /> HLV phụ trách: {cls.coachName} (xem hồ sơ)
                            </button>
                          </div>

                          <div className="flex shrink-0 items-center gap-2">
                            <Button
                              size="small"
                              icon={<QrCode className="h-3.5 w-3.5 text-emerald-600" />}
                              onClick={() => openQrPass(cls.id)}
                            >
                              Mã QR
                            </Button>
                            <Popconfirm
                              title="Hủy đăng ký lớp học này?"
                              onConfirm={() => handleCancel(cls.id)}
                              okText="Hủy lớp"
                              cancelText="Giữ lại"
                              okButtonProps={{ danger: true }}
                            >
                              <Button type="primary" danger size="small" icon={<Trash2 className="h-3.5 w-3.5" />}>
                                Hủy lớp
                              </Button>
                            </Popconfirm>
                          </div>
                        </div>
                      ))}
                    </div>
                  </Card>
                </>
              ),
          },
          {
            key: 'history',
            label: (
              <span className="inline-flex items-center gap-1.5 font-semibold">
                <History className="h-4 w-4" /> Lịch sử đã học / Đã hủy ({historyBookings.length})
              </span>
            ),
            children: (
              <Card className="rounded-2xl border-slate-200/80 shadow-sm">
                <Table
                  rowKey="id"
                  columns={historyColumns}
                  dataSource={historyBookings}
                  pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
                  scroll={{ x: 'max-content' }}
                  locale={{ emptyText: 'Chưa có buổi học nào đã diễn ra hoặc đã hủy.' }}
                />
              </Card>
            ),
          },
        ]}
      />

      {/* Modal hồ sơ HLV */}
      <Modal
        open={Boolean(selectedCoach)}
        onCancel={() => setSelectedCoach(null)}
        footer={[
          <Button key="ok" type="primary" onClick={() => setSelectedCoach(null)}>
            Đóng
          </Button>,
        ]}
        title="Hồ sơ Huấn luyện viên"
      >
        {selectedCoach && (
          <div className="space-y-4 pt-2">
            <div className="flex items-center gap-4">
              <Avatar size={64} style={{ backgroundColor: '#10b981' }}>
                {selectedCoach.avatar}
              </Avatar>
              <div>
                <h3 className="text-lg font-bold text-slate-900">{selectedCoach.fullName}</h3>
                <Tag color="green">{selectedCoach.specialty || 'Huấn luyện viên thể thao'}</Tag>
              </div>
            </div>
            <div className="rounded-xl bg-slate-50 p-4 text-sm text-slate-700 space-y-2">
              {selectedCoach.yearsOfExperience != null && (
                <p><strong>Kinh nghiệm:</strong> {selectedCoach.yearsOfExperience} năm giảng dạy</p>
              )}
              {selectedCoach.certification && (
                <p><strong>Chứng chỉ:</strong> {selectedCoach.certification}</p>
              )}
              {selectedCoach.biography && (
                <p><strong>Giới thiệu:</strong> {selectedCoach.biography}</p>
              )}
              {selectedCoach.email && (
                <p><strong>Email:</strong> {selectedCoach.email}</p>
              )}
              {selectedCoach.phone && (
                <p><strong>Điện thoại:</strong> {selectedCoach.phone}</p>
              )}
              <p>
                <strong>Các lớp đang giảng dạy:</strong>{' '}
                {classes
                  .filter((c) => c.coachId === selectedCoach.id || c.coachName === selectedCoach.fullName)
                  .map((c) => c.name)
                  .join(', ') || '—'}
              </p>
            </div>
          </div>
        )}
      </Modal>
      {/* Thẻ Hội viên Điện tử QR Check-in Pass */}
      <MemberQrPassModal
        open={qrPassOpen}
        onClose={() => setQrPassOpen(false)}
        initialClassId={qrPassClassId}
      />
    </div>
  );
}
