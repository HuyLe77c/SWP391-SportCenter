import { useEffect, useMemo, useState } from 'react';
import {
  Avatar,
  Button,
  Card,
  DatePicker,
  Empty,
  Input,
  Radio,
  Select,
  Space,
  Table,
  Tabs,
  Tag,
} from 'antd';
import dayjs from 'dayjs';
import { CheckCheck, CheckSquare, History, Save } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { formatDate } from '@/utils/format';
import { notify } from '@/utils/notify';

export default function CoachAttendancePage() {
  const { classes, bookings, users, attendanceRecords, saveAttendanceSession } = useData();
  const { user } = useAuth();

  const myClasses = useMemo(() => classes.filter((c) => c.coachId === user?.id), [classes, user]);

  const [selectedClassId, setSelectedClassId] = useState(myClasses[0]?.id || null);
  const [selectedDate, setSelectedDate] = useState(dayjs());
  const [draftRows, setDraftRows] = useState([]);
  const [activeTab, setActiveTab] = useState('take');

  const selectedClass = useMemo(
    () => myClasses.find((c) => c.id === selectedClassId) || null,
    [myClasses, selectedClassId]
  );

  const enrolledStudents = useMemo(() => {
    if (!selectedClassId) return [];
    const memberIds = bookings
      .filter((b) => b.classId === selectedClassId && b.status === 'Confirmed')
      .map((b) => b.memberId);
    return users.filter((u) => memberIds.includes(u.id));
  }, [bookings, users, selectedClassId]);

  const dateKey = selectedDate ? selectedDate.format('YYYY-MM-DD') : dayjs().format('YYYY-MM-DD');

  // Nạp dữ liệu điểm danh cũ nếu buổi này đã từng lưu, ngược lại tạo nháp mặc định Present
  useEffect(() => {
    if (!selectedClassId) {
      setDraftRows([]);
      return;
    }
    const existing = attendanceRecords.find(
      (s) => s.classId === selectedClassId && s.date === dateKey
    );

    const rows = enrolledStudents.map((st) => {
      const prevRec = existing?.records?.find((r) => r.memberId === st.id);
      return {
        memberId: st.id,
        memberName: st.fullName,
        avatar: st.avatar,
        phone: st.phone,
        status: prevRec?.status || 'Present',
        note: prevRec?.note || '',
      };
    });
    setDraftRows(rows);
  }, [selectedClassId, dateKey, enrolledStudents, attendanceRecords]);

  const updateRow = (memberId, field, value) => {
    setDraftRows((prev) =>
      prev.map((row) => (row.memberId === memberId ? { ...row, [field]: value } : row))
    );
  };

  const markAllPresent = () => {
    setDraftRows((prev) => prev.map((r) => ({ ...r, status: 'Present' })));
    notify.info('Đã đánh dấu toàn bộ học viên Có mặt.');
  };

  const handleSaveAttendance = async () => {
    if (!selectedClass) return;
    const res = await saveAttendanceSession(
      {
        classId: selectedClass.id,
        className: selectedClass.name,
        coachId: user.id,
        date: dateKey,
        records: draftRows.map(({ memberId, memberName, status, note, bookingId }) => ({
          memberId,
          memberName,
          bookingId,
          status,
          note,
        })),
      },
      `${user.fullName} (Coach)`
    );
    if (res && !res.ok) {
      notify.error(res.message || 'Lưu điểm danh thất bại.');
      return;
    }
    notify.success(`Đã lưu điểm danh lớp "${selectedClass.name}" ngày ${formatDate(dateKey)}!`);
  };

  const summary = useMemo(() => {
    const present = draftRows.filter((r) => r.status === 'Present').length;
    const late = draftRows.filter((r) => r.status === 'Late').length;
    const absent = draftRows.filter((r) => r.status === 'Absent').length;
    return { present, late, absent, total: draftRows.length };
  }, [draftRows]);

  const myHistory = useMemo(
    () => attendanceRecords.filter((a) => a.coachId === user?.id),
    [attendanceRecords, user]
  );

  const columns = [
    {
      title: 'Học viên',
      dataIndex: 'memberName',
      key: 'memberName',
      render: (name, r) => (
        <div className="flex items-center gap-3">
          <Avatar style={{ backgroundColor: '#0ea5e9' }}>{r.avatar}</Avatar>
          <div>
            <p className="font-semibold text-slate-900">{name}</p>
            <p className="text-xs text-slate-500">{r.phone}</p>
          </div>
        </div>
      ),
    },
    {
      title: 'Trạng thái điểm danh',
      dataIndex: 'status',
      key: 'status',
      width: 310,
      render: (status, r) => (
        <Radio.Group
          value={status}
          onChange={(e) => updateRow(r.memberId, 'status', e.target.value)}
          optionType="button"
          buttonStyle="solid"
          size="small"
        >
          <Radio.Button value="Present">Có mặt</Radio.Button>
          <Radio.Button value="Late">Đi muộn</Radio.Button>
          <Radio.Button value="Absent">Vắng mặt</Radio.Button>
        </Radio.Group>
      ),
    },
    {
      title: 'Ghi chú buổi tập',
      dataIndex: 'note',
      key: 'note',
      render: (note, r) => (
        <Input
          size="small"
          value={note}
          onChange={(e) => updateRow(r.memberId, 'note', e.target.value)}
          placeholder="Nhập ghi chú nhanh (nếu có)..."
        />
      ),
    },
  ];

  const historyColumns = [
    {
      title: 'Ngày tập',
      dataIndex: 'date',
      key: 'date',
      width: 120,
      render: (d) => <span className="font-semibold">{formatDate(d)}</span>,
    },
    { title: 'Lớp học', dataIndex: 'className', key: 'className', render: (v) => <strong>{v}</strong> },
    {
      title: 'Thống kê chuyên cần',
      key: 'stats',
      render: (_, r) => {
        const p = (r.records || []).filter((x) => x.status === 'Present').length;
        const l = (r.records || []).filter((x) => x.status === 'Late').length;
        const a = (r.records || []).filter((x) => x.status === 'Absent').length;
        return (
          <Space size="small">
            <Tag color="green">Có mặt: {p}</Tag>
            <Tag color="gold">Muộn: {l}</Tag>
            <Tag color="red">Vắng: {a}</Tag>
          </Space>
        );
      },
    },
    {
      title: 'Thao tác',
      key: 'actions',
      align: 'right',
      width: 130,
      render: (_, r) => (
        <Button
          size="small"
          onClick={() => {
            setSelectedClassId(r.classId);
            setSelectedDate(dayjs(r.date));
            setActiveTab('take');
          }}
        >
          Mở / Sửa lại
        </Button>
      ),
    },
  ];

  return (
    <div>
      <PageHeader
        title="Điểm danh học viên trong buổi tập"
        subtitle="Chọn lớp và ngày tập để ghi nhận nhanh trạng thái Có mặt / Đi muộn / Vắng mặt của học viên"
      />

      <Card className="rounded-2xl border-slate-200/80 shadow-sm">
        <Tabs
          activeKey={activeTab}
          onChange={setActiveTab}
          items={[
            {
              key: 'take',
              label: (
                <span className="flex items-center gap-2">
                  <CheckSquare className="h-4 w-4" /> Điểm danh buổi tập
                </span>
              ),
              children: (
                <>
                  <div className="mb-5 flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
                    <Space wrap>
                      <Select
                        value={selectedClassId}
                        onChange={setSelectedClassId}
                        style={{ width: 250 }}
                        placeholder="Chọn lớp phụ trách"
                        options={myClasses.map((c) => ({
                          value: c.id,
                          label: `${c.name} (${c.startTime}–${c.endTime})`,
                        }))}
                      />
                      <DatePicker
                        value={selectedDate}
                        onChange={(d) => setSelectedDate(d || dayjs())}
                        format="DD/MM/YYYY"
                        allowClear={false}
                      />
                    </Space>

                    <Space wrap>
                      <Button icon={<CheckCheck className="h-4 w-4" />} onClick={markAllPresent} disabled={draftRows.length === 0}>
                        Tất cả Có mặt
                      </Button>
                      <Button
                        type="primary"
                        icon={<Save className="h-4 w-4" />}
                        onClick={handleSaveAttendance}
                        disabled={draftRows.length === 0}
                      >
                        Lưu điểm danh
                      </Button>
                    </Space>
                  </div>

                  {/* Quick summary tags */}
                  <div className="mb-4 flex flex-wrap items-center gap-2">
                    <Tag color="default">Tổng: {summary.total} học viên</Tag>
                    <Tag color="green">Có mặt: {summary.present}</Tag>
                    <Tag color="gold">Đi muộn: {summary.late}</Tag>
                    <Tag color="red">Vắng mặt: {summary.absent}</Tag>
                  </div>

                  {draftRows.length === 0 ? (
                    <Empty description="Lớp này chưa có học viên đăng ký để điểm danh." />
                  ) : (
                    <Table
                      rowKey="memberId"
                      columns={columns}
                      dataSource={draftRows}
                      pagination={false}
                      scroll={{ x: 'max-content' }}
                    />
                  )}
                </>
              ),
            },
            {
              key: 'history',
              label: (
                <span className="flex items-center gap-2">
                  <History className="h-4 w-4" /> Lịch sử các buổi đã điểm danh ({myHistory.length})
                </span>
              ),
              children: (
                <Table
                  rowKey="id"
                  columns={historyColumns}
                  dataSource={myHistory}
                  pagination={{ pageSize: 8 }}
                  scroll={{ x: 'max-content' }}
                />
              ),
            },
          ]}
        />
      </Card>
    </div>
  );
}
