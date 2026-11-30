import { useMemo, useState } from 'react';
import { Avatar, Button, Card, Empty, Modal, Popconfirm, Tag } from 'antd';
import { notify } from '@/utils/notify';
import { useNavigate } from 'react-router-dom';
import { CalendarDays, Clock, MapPin, Plus, Trash2, UserCheck } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';

const DAYS_COLUMNS = [
  { key: '2', label: 'Thứ 2' },
  { key: '3', label: 'Thứ 3' },
  { key: '4', label: 'Thứ 4' },
  { key: '5', label: 'Thứ 5' },
  { key: '6', label: 'Thứ 6' },
  { key: '7', label: 'Thứ 7' },
  { key: 'CN', label: 'Chủ Nhật' },
];

const parseDays = (str) =>
  String(str || '')
    .replace(/Thứ\s*/gi, '')
    .split(',')
    .map((d) => d.trim())
    .filter(Boolean);

export default function MemberSchedulePage() {
  const { classes, sports, users, bookings, cancelBooking } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  const [selectedCoach, setSelectedCoach] = useState(null);

  const myClasses = useMemo(() => {
    const bookedIds = bookings
      .filter((b) => b.memberId === user?.id && b.status === 'Confirmed')
      .map((b) => b.classId);
    return classes
      .filter((c) => bookedIds.includes(c.id))
      .sort((a, b) => a.startTime.localeCompare(b.startTime));
  }, [classes, bookings, user]);

  const scheduleByDay = useMemo(() => {
    const map = {};
    DAYS_COLUMNS.forEach((d) => {
      map[d.key] = [];
    });
    myClasses.forEach((cls) => {
      parseDays(cls.dayOfWeek).forEach((dayKey) => {
        if (map[dayKey]) map[dayKey].push(cls);
      });
    });
    return map;
  }, [myClasses]);

  const handleCancel = (classId) => {
    const res = cancelBooking(user.id, classId);
    if (res.ok) notify.info(res.message);
  };

  const openCoach = (coachId) => {
    const coach = users.find((u) => u.id === coachId);
    if (coach) setSelectedCoach(coach);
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
          {/* Weekly Schedule Board */}
          <Card
            title={
              <span className="flex items-center gap-2 font-bold text-slate-900">
                <CalendarDays className="h-5 w-5 text-emerald-500" />
                Thời khóa biểu hàng tuần ({myClasses.length} lớp đã đăng ký)
              </span>
            }
            className="mb-6 rounded-2xl border-slate-200/80 shadow-sm"
          >
            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-7">
              {DAYS_COLUMNS.map((day) => {
                const items = scheduleByDay[day.key] || [];
                return (
                  <div
                    key={day.key}
                    className="flex min-h-[210px] flex-col rounded-xl border border-slate-200/80 bg-slate-50/70 p-2.5"
                  >
                    <div className="mb-2.5 flex items-center justify-between border-b border-slate-200 pb-1.5">
                      <span className="text-xs font-bold uppercase tracking-wide text-slate-700">
                        {day.label}
                      </span>
                      <Tag className="m-0 text-[11px]" color={items.length > 0 ? 'green' : 'default'}>
                        {items.length}
                      </Tag>
                    </div>

                    <div className="flex-1 space-y-2">
                      {items.length === 0 ? (
                        <p className="py-8 text-center text-xs text-slate-400">Nghỉ ngơi</p>
                      ) : (
                        items.map((cls) => {
                          const sport = sports.find((s) => s.id === cls.sportId);
                          return (
                            <div
                              key={`${day.key}-${cls.id}`}
                              className="rounded-xl border-l-4 bg-white p-2.5 shadow-sm"
                              style={{ borderLeftColor: sport?.color || '#10b981' }}
                            >
                              <p className="text-xs font-bold text-slate-900 leading-snug">{cls.name}</p>
                              <p className="mt-1 flex items-center gap-1 text-[11px] font-semibold text-emerald-600">
                                <Clock className="h-3 w-3" /> {cls.startTime} – {cls.endTime}
                              </p>
                              <p className="mt-0.5 truncate text-[11px] text-slate-500">{cls.roomName}</p>
                              <button
                                className="mt-1 text-[11px] font-medium text-sky-600 hover:underline"
                                onClick={() => openCoach(cls.coachId)}
                              >
                                HLV: {cls.coachName}
                              </button>
                            </div>
                          );
                        })
                      )}
                    </div>
                  </div>
                );
              })}
            </div>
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
                      <CalendarDays className="h-3.5 w-3.5 text-emerald-500" /> {cls.dayOfWeek} ({cls.startTime} –{' '}
                      {cls.endTime})
                    </p>
                    <p className="flex items-center gap-2 text-xs text-slate-600">
                      <MapPin className="h-3.5 w-3.5 text-amber-500" /> {cls.roomName}
                    </p>
                    <button
                      onClick={() => openCoach(cls.coachId)}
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
                  >
                    <Button danger size="small" icon={<Trash2 className="h-3.5 w-3.5" />}>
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
              <p><strong>Email:</strong> {selectedCoach.email}</p>
              <p><strong>Điện thoại:</strong> {selectedCoach.phone}</p>
              <p>
                <strong>Các lớp đang giảng dạy:</strong>{' '}
                {classes
                  .filter((c) => c.coachId === selectedCoach.id)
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
