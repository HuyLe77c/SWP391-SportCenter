import { useMemo, useState } from 'react';
import { Alert, Avatar, Button, Card, Empty, Input, Modal, Tag } from 'antd';
import { notify } from '@/utils/notify';
import { useNavigate } from 'react-router-dom';
import { CalendarDays, Clock, Headphones, MapPin, Plus, Send, UserCheck } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import WeeklyTimetable from '@/components/common/WeeklyTimetable';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';

export default function MemberSchedulePage() {
  const { classes, sports, users, bookings, supportTickets, createSupportTicket } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  const [selectedCoach, setSelectedCoach] = useState(null);
  const [cancelTarget, setCancelTarget] = useState(null);
  const [cancelReason, setCancelReason] = useState('');
  const [submittingCancel, setSubmittingCancel] = useState(false);

  const myConfirmedBookings = useMemo(
    () => bookings.filter((b) => b.memberId === user?.id && b.status === 'Confirmed'),
    [bookings, user]
  );

  const myClasses = useMemo(() => {
    const bookedIds = myConfirmedBookings.map((b) => b.classId);
    return classes
      .filter((c) => bookedIds.includes(c.id))
      .sort((a, b) => a.startTime.localeCompare(b.startTime));
  }, [classes, myConfirmedBookings]);

  const openCancelTickets = useMemo(
    () =>
      (supportTickets || []).filter(
        (t) =>
          (t.status === 'New' || t.status === 'In Progress') &&
          (t.relatedType === 'Booking' || t.title?.startsWith('Yêu cầu hủy lớp'))
      ),
    [supportTickets]
  );

  const openCancelModal = (cls) => {
    const booking = myConfirmedBookings.find((b) => b.classId === cls.id);
    setCancelReason('');
    setCancelTarget({ cls, booking });
  };

  const handleSubmitCancelRequest = async () => {
    if (!cancelTarget) return;
    const reason = cancelReason.trim();
    if (reason.length < 5) {
      notify.warning('Vui lòng nhập lý do hủy lớp (tối thiểu 5 ký tự) để lễ tân hỗ trợ.');
      return;
    }
    setSubmittingCancel(true);
    try {
      const { cls, booking } = cancelTarget;
      const bookingId = booking?.bookingId || booking?.id;
      const res = await createSupportTicket(
        {
          memberId: user?.memberId || user?.id,
          memberName: user?.fullName,
          category: 'Booking',
          title: `Yêu cầu hủy lớp: ${cls.name}`,
          description: `Hội viên ${user?.fullName || ''} gửi yêu cầu hủy lớp "${cls.name}" (${cls.dayOfWeek}${cls.sessionDate ? ` · ${cls.sessionDate}` : ''}, ${cls.startTime}–${cls.endTime}, phòng ${cls.roomName}). Lý do hủy: ${reason}`,
          relatedType: bookingId ? 'Booking' : undefined,
          relatedId: bookingId || undefined,
        },
        user?.fullName
      );
      if (res?.ok) {
        notify.success(`Đã gửi yêu cầu hủy lớp "${cls.name}" tới bộ phận Lễ tân để xử lý.`);
        setCancelTarget(null);
      } else {
        notify.error(res?.message || 'Gửi yêu cầu hủy lớp thất bại.');
      }
    } finally {
      setSubmittingCancel(false);
    }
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

  return (
    <div>
      <PageHeader
        title="Lịch tập cá nhân & Thông tin HLV"
        subtitle="Theo dõi các buổi tập đã đăng ký trong tuần và thông tin huấn luyện viên phụ trách"
        extra={
          <Button type="primary" size="large" icon={<Plus className="h-4 w-4" />} onClick={() => navigate('/member/classes')}>
            Đăng ký thêm lớp
          </Button>
        }
      />

      {myClasses.length === 0 ? (
        <Card className="rounded-2xl py-12 text-center">
          <Empty description="Bạn chưa đăng ký lớp học nào trong tuần này">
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
                Thời khóa biểu hàng tuần ({myClasses.length} lớp đã đăng ký)
              </span>
            }
            className="mb-6 rounded-2xl border-slate-200/80 shadow-sm"
          >
            <WeeklyTimetable
              classes={myClasses}
              sports={sports}
              onCoachClick={openCoach}
            />
          </Card>

          {/* List of enrolled classes */}
          <Card
            title={<span className="font-bold text-slate-900">Chi tiết các lớp đang theo học</span>}
            className="rounded-2xl border-slate-200/80 shadow-sm"
          >
            <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
              {myClasses.map((cls) => {
                const booking = myConfirmedBookings.find((b) => b.classId === cls.id);
                const bookingId = booking?.bookingId || booking?.id;
                const isPendingCancel = openCancelTickets.some(
                  (t) =>
                    (bookingId && t.relatedId === bookingId) ||
                    t.title === `Yêu cầu hủy lớp: ${cls.name}`
                );
                return (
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

                    {isPendingCancel ? (
                      <Tag color="gold" className="m-0 inline-flex items-center gap-1 py-1 font-semibold">
                        <Clock className="h-3.5 w-3.5" /> Chờ duyệt hủy
                      </Tag>
                    ) : (
                      <Button
                        danger
                        size="small"
                        icon={<Headphones className="h-3.5 w-3.5" />}
                        onClick={() => openCancelModal(cls)}
                      >
                        Yêu cầu hủy lớp
                      </Button>
                    )}
                  </div>
                );
              })}
            </div>
          </Card>
        </>
      )}

      {/* Modal Gửi yêu cầu hủy lớp */}
      <Modal
        open={Boolean(cancelTarget)}
        onCancel={() => !submittingCancel && setCancelTarget(null)}
        width={500}
        title={
          <div className="flex items-center gap-2">
            <Headphones className="h-5 w-5 text-red-500" />
            <span className="font-bold">Gửi yêu cầu hủy lớp tới Lễ tân</span>
          </div>
        }
        footer={[
          <Button key="keep" disabled={submittingCancel} onClick={() => setCancelTarget(null)}>
            Giữ lại lớp
          </Button>,
          <Button
            key="send"
            danger
            type="primary"
            loading={submittingCancel}
            icon={<Send className="h-4 w-4" />}
            onClick={handleSubmitCancelRequest}
          >
            Gửi yêu cầu hủy lớp
          </Button>,
        ]}
      >
        {cancelTarget && (
          <div className="space-y-4 pt-2">
            <Alert
              type="warning"
              showIcon
              message="Hủy lớp cần gửi yêu cầu hỗ trợ"
              description={`Bạn đang yêu cầu hủy lớp "${cancelTarget.cls.name}" (${cancelTarget.cls.dayOfWeek}${cancelTarget.cls.sessionDate ? ` · ${cancelTarget.cls.sessionDate}` : ''}, ${cancelTarget.cls.startTime}–${cancelTarget.cls.endTime}). Lễ tân sẽ tiếp nhận và hủy lịch cho bạn.`}
            />
            <div>
              <label className="mb-1.5 block text-xs font-semibold text-slate-700">
                Lý do muốn hủy lớp <span className="text-red-500">*</span>
              </label>
              <Input.TextArea
                rows={3}
                value={cancelReason}
                onChange={(e) => setCancelReason(e.target.value)}
                placeholder="Nhập lý do bạn không thể tham gia buổi học..."
              />
            </div>
          </div>
        )}
      </Modal>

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
    </div>
  );
}
