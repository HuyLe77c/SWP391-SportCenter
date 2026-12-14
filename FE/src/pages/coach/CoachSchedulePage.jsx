import { useMemo, useState } from 'react';
import dayjs from 'dayjs';
import { Avatar, Button, Card, Drawer, Empty, List, Progress, Space, Tag } from 'antd';
import { useNavigate } from 'react-router-dom';
import {
  CalendarDays,
  CheckSquare,
  ClipboardList,
  Clock,
  MapPin,
  Sparkles,
  Target,
  Users,
} from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import StatCard from '@/components/common/StatCard';
import WeeklyTimetable from '@/components/common/WeeklyTimetable';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';

const parseDays = (str) =>
  String(str || '')
    .replace(/Thứ\s*/gi, '')
    .split(',')
    .map((d) => d.trim())
    .filter(Boolean);

export default function CoachSchedulePage() {
  const { classes, sports, bookings, users, workoutPlans } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  const [selectedClass, setSelectedClass] = useState(null);

  const myClasses = useMemo(
    () =>
      classes
        .filter((c) => c.coachId === user?.id && c.status !== 'Closed' && c.sessionStatus !== 'Cancelled')
        .sort((a, b) => a.raw?.startAt && b.raw?.startAt
          ? Date.parse(a.raw.startAt) - Date.parse(b.raw.startAt)
          : a.startTime.localeCompare(b.startTime)),
    [classes, user]
  );

  const getEnrolledStudents = (classId) => {
    const memberIds = bookings
      .filter((b) => b.classId === classId && b.status === 'Confirmed')
      .map((b) => b.memberId);
    return users.filter((u) => memberIds.includes(u.id));
  };

  const uniqueStudentCount = useMemo(() => {
    const myClassIds = myClasses.map((c) => c.id);
    const set = new Set(
      bookings
        .filter((b) => myClassIds.includes(b.classId) && b.status === 'Confirmed')
        .map((b) => b.memberId)
    );
    return set.size;
  }, [myClasses, bookings]);

  const totalWeeklySessions = useMemo(
    () => {
      const today = dayjs();
      const monday = today.startOf('day').subtract((today.day() + 6) % 7, 'day');
      const dates = new Set(Array.from({ length: 7 }, (_, i) => monday.add(i, 'day').format('DD/MM/YYYY')));
      return myClasses.reduce((sum, c) => sum +
        (c.sessionDate ? Number(dates.has(c.sessionDate)) : parseDays(c.dayOfWeek).length), 0);
    },
    [myClasses]
  );

  const myPlanCount = useMemo(
    () => workoutPlans.filter((p) => p.coachId === user?.id).length,
    [workoutPlans, user]
  );

  const drawerStudents = selectedClass ? getEnrolledStudents(selectedClass.id) : [];

  return (
    <div>
      <PageHeader
        title="Lịch dạy & Lớp phụ trách"
        subtitle={`Huấn luyện viên ${user?.fullName} — Theo dõi lịch giảng dạy hàng tuần và danh sách học viên từng lớp`}
        extra={
          <Space>
            <Button icon={<CheckSquare className="h-4 w-4" />} onClick={() => navigate('/coach/attendance')}>
              Điểm danh ngay
            </Button>
            <Button type="primary" icon={<Sparkles className="h-4 w-4" />} onClick={() => navigate('/coach/ai-recommend')}>
              AI Gợi ý bài tập
            </Button>
          </Space>
        }
      />

      <div className="mb-6 rounded-3xl bg-gradient-to-r from-orange-500 via-rose-500 to-pink-600 p-6 text-white shadow-md">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div>
            <span className="rounded-full bg-white/20 px-3 py-1 text-xs font-extrabold uppercase tracking-wide">
              {myClasses[0] ? `Lớp phụ trách · ${myClasses[0].startTime}` : 'Coach Studio'}
            </span>
            <h2 className="mt-2.5 text-xl font-black tracking-tight text-white sm:text-2xl">
              {myClasses[0] ? myClasses[0].name : `Chào HLV ${user?.fullName || ''}`}
            </h2>
            <p className="mt-1 text-xs text-white/90">
              {myClasses[0]
                ? `${myClasses[0].roomName || 'Phòng tập'} · ${myClasses[0].dayOfWeek || ''} · ${uniqueStudentCount} học viên đang theo học`
                : 'Theo dõi lịch giảng dạy, điểm danh buổi tập và cập nhật kết quả cho học viên'}
            </p>
          </div>
          <div className="flex flex-wrap gap-2">
            <Button
              className="!rounded-2xl !border-0 !bg-white !font-extrabold !text-slate-900 shadow-sm"
              onClick={() => navigate('/coach/attendance')}
            >
              Điểm danh ngay
            </Button>
            <Button
              className="!rounded-2xl !font-bold"
              style={{ backgroundColor: 'rgba(15,23,42,0.35)', color: '#ffffff', borderColor: 'rgba(255,255,255,0.35)' }}
              onClick={() => navigate('/coach/results')}
            >
              Ghi kết quả tập
            </Button>
          </div>
        </div>
      </div>

      <div className="mb-6 grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <StatCard
          title="Lớp đang phụ trách"
          value={new Set(myClasses.map((c) => c.classId ?? c.id)).size}
          subtitle="Được Manager phân công"
          icon={CalendarDays}
          accent="emerald"
        />
        <StatCard
          title="Buổi dạy tuần này"
          value={totalWeeklySessions}
          subtitle="Phân bổ từ Thứ 2 đến CN"
          icon={Clock}
          accent="blue"
        />
        <StatCard
          title="Học viên đang theo học"
          value={uniqueStudentCount}
          subtitle="Trong các lớp bạn phụ trách"
          icon={Users}
          accent="indigo"
        />
        <StatCard
          title="Kế hoạch tập đã tạo"
          value={myPlanCount}
          subtitle="Cá nhân & cả lớp"
          icon={ClipboardList}
          accent="amber"
        />
      </div>

      {/* Lịch dạy dạng tuần chia Ca Sáng & Chiều/Tối */}
      <Card
        title={
          <span className="flex items-center gap-2 font-bold text-slate-900">
            <CalendarDays className="h-5 w-5 text-[#0F766E] dark:text-[#2DD4BF]" />
            Lịch giảng dạy hàng tuần
          </span>
        }
        className="mb-6 rounded-2xl border-slate-200/80 shadow-sm"
      >
        {myClasses.length === 0 ? (
          <Empty description="Bạn chưa được phân công lớp học nào." />
        ) : (
          <WeeklyTimetable
            classes={myClasses}
            sports={sports}
            showEnrolledCount
            renderDetailActions={(cls, closeDetail) => (
              <>
                <Button
                  icon={<Users className="h-3.5 w-3.5" />}
                  onClick={() => {
                    closeDetail();
                    setSelectedClass(cls);
                  }}
                >
                  Hồ sơ & mục tiêu HV
                </Button>
                <Button
                  type="primary"
                  icon={<CheckSquare className="h-3.5 w-3.5" />}
                  onClick={() => {
                    closeDetail();
                    navigate('/coach/attendance');
                  }}
                >
                  Điểm danh buổi tập
                </Button>
              </>
            )}
          />
        )}
      </Card>

      {/* Danh sách lớp phụ trách */}
      <Card
        title={<span className="font-bold text-slate-900">Danh sách lớp phụ trách</span>}
        className="rounded-2xl border-slate-200/80 shadow-sm"
      >
        <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
          {myClasses.map((cls) => {
            const students = getEnrolledStudents(cls.id);
            const pct = Math.round((cls.enrolled / (cls.capacity || 1)) * 100);
            return (
              <div
                key={cls.id}
                className="flex flex-col justify-between rounded-2xl border border-slate-200 bg-white p-5 transition hover:shadow-md"
              >
                <div>
                  <div className="flex items-start justify-between gap-2">
                    <div>
                      <h3 className="text-base font-bold text-slate-900">{cls.name}</h3>
                      <Tag color="cyan" className="mt-1">
                        {cls.sportName}
                      </Tag>
                    </div>
                    <Tag color={cls.status === 'Full' ? 'red' : 'green'}>
                      {cls.enrolled}/{cls.capacity} HV
                    </Tag>
                  </div>

                  <div className="mt-3 space-y-1.5 text-sm text-slate-600">
                    <p className="flex items-center gap-2">
                      <CalendarDays className="h-4 w-4 text-emerald-500" />
                      {cls.dayOfWeek} {cls.sessionDate} ({cls.startTime} – {cls.endTime})
                    </p>
                    <p className="flex items-center gap-2">
                      <MapPin className="h-4 w-4 text-amber-500" />
                      {cls.roomName}
                    </p>
                  </div>

                  <div className="mt-3">
                    <Progress percent={pct} size="small" strokeColor="#10b981" />
                  </div>
                </div>

                <div className="mt-4 flex flex-wrap items-center justify-between gap-2 border-t border-slate-100 pt-3">
                  <span className="text-xs text-slate-500">
                    {students.length} hồ sơ học viên đã ghi danh trong hệ thống
                  </span>
                  <Space size="small">
                    <Button size="small" onClick={() => setSelectedClass(cls)} icon={<Users className="h-3.5 w-3.5" />}>
                      Xem học viên
                    </Button>
                    <Button
                      size="small"
                      type="primary"
                      onClick={() => navigate('/coach/attendance')}
                      icon={<CheckSquare className="h-3.5 w-3.5" />}
                    >
                      Điểm danh
                    </Button>
                  </Space>
                </div>
              </div>
            );
          })}
        </div>
      </Card>

      {/* Drawer danh sách học viên trong lớp */}
      <Drawer
        open={Boolean(selectedClass)}
        onClose={() => setSelectedClass(null)}
        title={selectedClass ? `Học viên lớp: ${selectedClass.name}` : ''}
        width={480}
        extra={
          <Button type="primary" size="small" onClick={() => navigate('/coach/attendance')}>
            Điểm danh lớp
          </Button>
        }
      >
        {selectedClass && (
          <div className="space-y-4">
            <div className="rounded-xl bg-slate-50 p-3.5 text-xs text-slate-600 space-y-1">
              <p><strong>Lịch dạy:</strong> {selectedClass.dayOfWeek} {selectedClass.sessionDate} ({selectedClass.startTime} – {selectedClass.endTime})</p>
              <p><strong>Phòng tập:</strong> {selectedClass.roomName}</p>
              <p><strong>Sĩ số lớp:</strong> {selectedClass.enrolled}/{selectedClass.capacity} học viên</p>
            </div>

            {drawerStudents.length === 0 ? (
              <Empty description="Chưa có học viên đăng ký lớp này trong dữ liệu hiện tại." />
            ) : (
              <List
                dataSource={drawerStudents}
                renderItem={(st) => (
                  <List.Item className="rounded-xl border border-slate-200/80 mb-2.5 px-3.5 py-3">
                    <div className="w-full">
                      <div className="flex items-center justify-between">
                        <div className="flex items-center gap-3">
                          <Avatar style={{ backgroundColor: '#0ea5e9' }}>{st.avatar}</Avatar>
                          <div>
                            <p className="font-bold text-slate-900">{st.fullName}</p>
                            <p className="text-xs text-slate-500">{st.phone} · {st.email}</p>
                          </div>
                        </div>
                        <Tag color="blue">{st.membershipPackage || 'Hội viên'}</Tag>
                      </div>
                      <p className="mt-2 flex items-center gap-1.5 rounded-lg bg-emerald-50/70 px-2.5 py-1.5 text-xs text-emerald-800">
                        <Target className="h-3.5 w-3.5 shrink-0 text-emerald-600" />
                        <span><strong>Mục tiêu:</strong> {st.goal || 'Chưa cập nhật mục tiêu'}</span>
                      </p>
                    </div>
                  </List.Item>
                )}
              />
            )}
          </div>
        )}
      </Drawer>
    </div>
  );
}
