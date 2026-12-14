import { useMemo } from 'react';
import { Card, Empty, Progress, Rate, Table, Tabs, Tag } from 'antd';
import {
  Award,
  BookOpen,
  CheckSquare,
  ClipboardList,
  Dumbbell,
  Flame,
  TrendingUp,
} from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import StatCard from '@/components/common/StatCard';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { formatDate } from '@/utils/format';

const STATUS_MAP = {
  Present: { label: 'Có mặt', color: 'green' },
  Late: { label: 'Đi muộn', color: 'gold' },
  Absent: { label: 'Vắng mặt', color: 'red' },
};

export default function MemberTrainingPage() {
  const {
    users,
    bookings,
    workoutPlans,
    attendanceRecords,
    myAttendanceHistory,
    trainingResults,
    coachMessages,
  } = useData();
  const { user } = useAuth();

  const currentMember = useMemo(
    () => users.find((u) => u.id === user?.id) || user,
    [users, user]
  );

  const myClassIds = useMemo(
    () =>
      bookings
        .filter((b) => b.memberId === currentMember?.id && b.status === 'Confirmed')
        .map((b) => b.classId),
    [bookings, currentMember]
  );

  const myPlans = useMemo(
    () =>
      (workoutPlans || []).filter(
        (p) =>
          (p.scope === 'Individual' && p.targetId === currentMember?.id) ||
          (p.scope === 'Class' && myClassIds.includes(p.targetId))
      ),
    [workoutPlans, currentMember, myClassIds]
  );

  const myMessages = useMemo(
    () =>
      (coachMessages || []).filter(
        (m) =>
          (m.targetType === 'Individual' && m.targetId === currentMember?.id) ||
          (m.targetType === 'Class' && myClassIds.includes(m.targetId))
      ),
    [coachMessages, currentMember, myClassIds]
  );

  const myAttendance = useMemo(() => {
    if (Array.isArray(myAttendanceHistory) && myAttendanceHistory.length > 0) {
      return [...myAttendanceHistory].sort((a, b) => String(b.date).localeCompare(String(a.date)));
    }
    const rows = [];
    (attendanceRecords || []).forEach((session) => {
      const rec = (session.records || []).find((r) => r.memberId === currentMember?.id);
      if (rec) {
        rows.push({
          id: `${session.id}_${rec.memberId}`,
          date: session.date,
          className: session.className,
          status: rec.status,
          note: rec.note || '—',
        });
      }
    });
    return rows.sort((a, b) => String(b.date).localeCompare(String(a.date)));
  }, [myAttendanceHistory, attendanceRecords, currentMember]);

  const myResults = useMemo(
    () => (trainingResults || []).filter((r) => r.memberId === currentMember?.id),
    [trainingResults, currentMember]
  );

  const attendanceRate = useMemo(() => {
    if (myAttendance.length === 0) return 100;
    const ok = myAttendance.filter((r) => r.status === 'Present' || r.status === 'Late').length;
    return Math.round((ok / myAttendance.length) * 100);
  }, [myAttendance]);

  const avgCompletion = useMemo(() => {
    if (myResults.length === 0) return 0;
    return Math.round(
      myResults.reduce((s, r) => s + Number(r.completionRate || 0), 0) / myResults.length
    );
  }, [myResults]);

  const attendanceColumns = [
    {
      title: 'Ngày tập',
      dataIndex: 'date',
      key: 'date',
      width: 130,
      render: (d) => <span className="font-mono text-xs font-semibold">{formatDate(d)}</span>,
    },
    {
      title: 'Lớp học',
      dataIndex: 'className',
      key: 'className',
      render: (v) => <span className="font-semibold text-[#111827] dark:text-white">{v}</span>,
    },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      key: 'status',
      width: 130,
      render: (st) => {
        const meta = STATUS_MAP[st] || { label: st, color: 'default' };
        return (
          <Tag color={meta.color} className="font-semibold">
            {meta.label}
          </Tag>
        );
      },
    },
    {
      title: 'Ghi chú từ HLV',
      dataIndex: 'note',
      key: 'note',
      render: (v) => <span className="text-xs text-[#4B5563] dark:text-[#9CA3AF]">{v}</span>,
    },
  ];

  return (
    <div>
      <PageHeader
        title="Kế hoạch tập, Điểm danh & Kết quả"
        subtitle={`Theo dõi giáo án cá nhân từ HLV, lịch sử chuyên cần và đánh giá tiến độ của ${currentMember?.fullName}`}
      />

      {/* KPI Summary */}
      <div className="mb-6 grid grid-cols-1 gap-4 sm:grid-cols-3">
        <StatCard
          title="Giáo án đang áp dụng"
          value={myPlans.length}
          subtitle={`${myMessages.length} thông báo / bài tập về nhà`}
          icon={ClipboardList}
          accent="emerald"
        />
        <StatCard
          title="Tỷ lệ chuyên cần"
          value={`${attendanceRate}%`}
          subtitle={`${myAttendance.length} buổi đã được điểm danh`}
          icon={CheckSquare}
          accent="blue"
        />
        <StatCard
          title="Mức hoàn thành trung bình"
          value={myResults.length > 0 ? `${avgCompletion}%` : '—'}
          subtitle={`${myResults.length} buổi có nhận xét từ HLV`}
          icon={TrendingUp}
          accent="amber"
        />
      </div>

      <Card className="rounded-xl">
        <Tabs
          defaultActiveKey="plans"
          items={[
            {
              key: 'plans',
              label: (
                <span className="flex items-center gap-1.5">
                  <Dumbbell className="h-4 w-4" /> Giáo án & Bài tập ({myPlans.length})
                </span>
              ),
              children: (
                <div className="space-y-6">
                  {myPlans.length === 0 ? (
                    <Empty description="Chưa có kế hoạch tập luyện nào được giao cho bạn." />
                  ) : (
                    <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
                      {myPlans.map((plan) => (
                        <div
                          key={plan.id}
                          className="rounded-xl border border-[#E5E7EB] bg-[#F9FAFB] p-5 dark:border-[#242938] dark:bg-[#141822]"
                        >
                          <div className="flex flex-wrap items-center justify-between gap-2">
                            <Tag color={plan.scope === 'Individual' ? 'cyan' : 'blue'} className="m-0 font-semibold">
                              {plan.scope === 'Individual' ? 'Giáo án cá nhân' : `Giáo án lớp: ${plan.targetName}`}
                            </Tag>
                            <span className="text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                              {plan.level} · {plan.durationWeeks} tuần
                            </span>
                          </div>

                          <h4 className="mt-2.5 text-base font-bold text-[#111827] dark:text-white">
                            {plan.title}
                          </h4>
                          <p className="mt-1 text-xs text-[#4B5563] dark:text-[#9CA3AF]">
                            HLV phụ trách: <strong>{plan.coachName}</strong> · Mục tiêu: {plan.goal}
                          </p>

                          <div className="mt-4 space-y-2">
                            {(plan.exercises || []).map((ex, idx) => (
                              <div
                                key={`${plan.id}-${idx}`}
                                className="flex items-start justify-between gap-3 rounded-lg border border-[#E5E7EB] bg-white p-3 text-xs dark:border-[#242938] dark:bg-[#11141B]"
                              >
                                <div>
                                  <p className="font-bold text-[#111827] dark:text-white">
                                    {idx + 1}. {ex.name}
                                  </p>
                                  {ex.note && (
                                    <p className="mt-0.5 text-[#6B7280] dark:text-[#9CA3AF]">
                                      {ex.note}
                                    </p>
                                  )}
                                </div>
                                <span className="shrink-0 font-mono font-semibold text-[#0F766E] dark:text-[#2DD4BF]">
                                  {ex.sets} hiệp × {ex.reps}
                                </span>
                              </div>
                            ))}
                          </div>
                        </div>
                      ))}
                    </div>
                  )}

                  {/* Homework / Coach Notices */}
                  {myMessages.length > 0 && (
                    <div>
                      <h4 className="mb-3 flex items-center gap-2 text-sm font-bold text-[#111827] dark:text-white">
                        <BookOpen className="h-4 w-4 text-[#0F766E] dark:text-[#2DD4BF]" />
                        Bài tập về nhà & Nhắc nhở từ HLV
                      </h4>
                      <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
                        {myMessages.map((msg) => (
                          <div
                            key={msg.id}
                            className="rounded-xl border border-[#99F6E4] bg-[#F0FDF9] p-4 text-xs dark:border-[#134E4A] dark:bg-[#0F766E]/15"
                          >
                            <div className="flex items-center justify-between gap-2">
                              <Tag color={msg.category === 'Homework' ? 'gold' : 'cyan'} className="m-0 font-semibold">
                                {msg.category === 'Homework' ? 'Bài tập về nhà' : 'Thông báo HLV'}
                              </Tag>
                              {msg.dueDate && (
                                <span className="font-semibold text-[#0F766E] dark:text-[#2DD4BF]">
                                  Hạn: {formatDate(msg.dueDate)}
                                </span>
                              )}
                            </div>
                            <p className="mt-2 text-sm font-bold text-[#111827] dark:text-white">
                              {msg.title}
                            </p>
                            <p className="mt-1 leading-relaxed text-[#4B5563] dark:text-[#D1D5DB]">
                              {msg.content}
                            </p>
                            <p className="mt-2 text-[11px] text-[#6B7280] dark:text-[#9CA3AF]">
                              Từ HLV {msg.coachName} · {msg.createdAt}
                            </p>
                          </div>
                        ))}
                      </div>
                    </div>
                  )}
                </div>
              ),
            },
            {
              key: 'attendance',
              label: (
                <span className="flex items-center gap-1.5">
                  <CheckSquare className="h-4 w-4" /> Lịch sử điểm danh ({myAttendance.length})
                </span>
              ),
              children: (
                <Table
                  rowKey="id"
                  columns={attendanceColumns}
                  dataSource={myAttendance}
                  scroll={{ x: 'max-content' }}
                  pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
                  locale={{ emptyText: 'Chưa có lịch sử điểm danh nào.' }}
                />
              ),
            },
            {
              key: 'results',
              label: (
                <span className="flex items-center gap-1.5">
                  <Award className="h-4 w-4" /> Kết quả & Nhận xét ({myResults.length})
                </span>
              ),
              children:
                myResults.length === 0 ? (
                  <Empty description="Chưa có kết quả đánh giá buổi tập nào từ HLV." />
                ) : (
                  <div className="space-y-4">
                    {myResults.map((res) => (
                      <div
                        key={res.id}
                        className="rounded-xl border border-[#E5E7EB] bg-[#F9FAFB] p-5 dark:border-[#242938] dark:bg-[#141822]"
                      >
                        <div className="flex flex-col justify-between gap-3 sm:flex-row sm:items-center">
                          <div>
                            <div className="flex flex-wrap items-center gap-2">
                              <h4 className="text-sm font-bold text-[#111827] dark:text-white">
                                {res.className}
                              </h4>
                              <Tag color="cyan" className="m-0 font-semibold">
                                {res.progressStatus}
                              </Tag>
                            </div>
                            <p className="mt-0.5 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                              Ngày {formatDate(res.date)} · HLV {res.coachName}
                            </p>
                          </div>

                          <div className="flex flex-wrap items-center gap-3">
                            <span className="inline-flex items-center gap-1 rounded-lg bg-[#F0FDF9] px-2.5 py-1 text-xs font-bold text-[#0F766E] dark:bg-[#0F766E]/20 dark:text-[#2DD4BF]">
                              <Flame className="h-3.5 w-3.5" /> {res.caloriesBurned} kcal
                            </span>
                            <Rate disabled value={res.rating} style={{ fontSize: 14 }} />
                          </div>
                        </div>

                        <div className="mt-3 max-w-sm">
                          <div className="mb-1 flex justify-between text-xs">
                            <span className="text-[#6B7280] dark:text-[#9CA3AF]">
                              Mức hoàn thành giáo án
                            </span>
                            <span className="font-bold text-[#0F766E] dark:text-[#2DD4BF]">
                              {res.completionRate}%
                            </span>
                          </div>
                          <Progress percent={res.completionRate} showInfo={false} size="small" />
                        </div>

                        {res.feedback && (
                          <blockquote className="mt-3 border-l-2 border-[#0F766E] pl-3 text-xs italic leading-relaxed text-[#374151] dark:border-[#2DD4BF] dark:text-[#D1D5DB]">
                            “{res.feedback}”
                          </blockquote>
                        )}
                      </div>
                    ))}
                  </div>
                ),
            },
          ]}
        />
      </Card>
    </div>
  );
}
