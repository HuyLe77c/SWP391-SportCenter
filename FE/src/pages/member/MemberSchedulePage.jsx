import { useMemo, useState } from 'react';
import { Alert, Avatar, Button, Card, Empty, Modal, Popconfirm, Tag } from 'antd';
import { notify } from '@/utils/notify';
import { useNavigate } from 'react-router-dom';
import { CalendarDays, Headphones, MapPin, Plus, Trash2, UserCheck } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import WeeklyTimetable from '@/components/common/WeeklyTimetable';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';

export default function MemberSchedulePage() {
  const { classes, sports, users, bookings, cancelBooking } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  const [selectedCoach, setSelectedCoach] = useState(null);
  const [lateCancelHint, setLateCancelHint] = useState('');

  const myClasses = useMemo(() => {
    const bookedIds = bookings
      .filter((b) => b.memberId === user?.id && b.status === 'Confirmed')
      .map((b) => b.classId);
    return classes
      .filter((c) => bookedIds.includes(c.id))
      .sort((a, b) => a.startTime.localeCompare(b.startTime));
  }, [classes, bookings, user]);

  const handleCancel = async (classId) => {
    const res = await cancelBooking(user.id, classId);
    if (res?.ok) {
      setLateCancelHint('');
      notify.info(res.message);
      return true;
    }
    const msg = res?.message || 'Hủy đăng ký lớp thất bại.';
    notify.error(msg);
    if (/12|hạn|deadline|trước giờ|quá thời hạn/i.test(msg)) {
      setLateCancelHint(msg);
    }
    return false;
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

      {lateCancelHint && (
        <Alert
          type="warning"
          showIcon
          closable
          onClose={() => setLateCancelHint('')}
          className="mb-5 rounded-2xl"
          message="Không thể tự hủy sát giờ học"
          description={`${lateCancelHint} Nếu có lý do đột xuất, bạn có thể gửi phiếu yêu cầu hỗ trợ để Lễ tân xem xét.`}
          action={
            <Button
              size="small"
              type="primary"
              icon={<Headphones className="h-3.5 w-3.5" />}
              onClick={() => navigate('/member/notices')}
            >
              Gửi yêu cầu Lễ tân
            </Button>
          }
        />
      )}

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
              renderDetailActions={(cls, closeDetail) => (
                <Popconfirm
                  title="Hủy đăng ký lớp học này?"
                  onConfirm={async () => {
                    const ok = await handleCancel(cls.id);
                    if (ok) closeDetail();
                  }}
                  okText="Hủy lớp"
                  cancelText="Giữ lại"
                  okButtonProps={{ danger: true }}
                >
                  <Button type="primary" danger icon={<Trash2 className="h-3.5 w-3.5" />}>
                    Hủy lớp
                  </Button>
                </Popconfirm>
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
              ))}
            </div>
          </Card>
        </>
      )}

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
