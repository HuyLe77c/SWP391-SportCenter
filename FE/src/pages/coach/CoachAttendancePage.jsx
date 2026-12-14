import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  Alert,
  Avatar,
  Button,
  Card,
  DatePicker,
  Empty,
  Input,
  Popconfirm,
  Radio,
  Select,
  Space,
  Spin,
  Table,
  Tabs,
  Tag,
} from 'antd';
import dayjs from 'dayjs';
import { CheckCheck, CheckSquare, History, Lock, Save, Unlock } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { coachApi } from '@/api';
import { ENV } from '@/config/env';
import { ROLES } from '@/constants/roles';
import { formatDate } from '@/utils/format';
import { notify } from '@/utils/notify';

export default function CoachAttendancePage() {
  const { classes, bookings, users, attendanceRecords, saveAttendanceSession } = useData();
  const { user, role } = useAuth();
  const usersRef = useRef(users);
  usersRef.current = users;

  const myClasses = useMemo(
    () => (role === ROLES.MANAGER ? classes : classes.filter((c) => c.coachId === user?.id)),
    [classes, user, role]
  );

  const [selectedClassId, setSelectedClassId] = useState(myClasses[0]?.id || null);
  const [selectedDate, setSelectedDate] = useState(dayjs());
  const [draftRows, setDraftRows] = useState([]);
  const [activeTab, setActiveTab] = useState('take');
  const [sessionLocked, setSessionLocked] = useState(false);
  const [loadingSession, setLoadingSession] = useState(false);
  const [saving, setSaving] = useState(false);
  const [locking, setLocking] = useState(false);
  const [sessionError, setSessionError] = useState('');
  const [liveHistory, setLiveHistory] = useState([]);
  const [loadingHistory, setLoadingHistory] = useState(false);
  const attendanceReqIdRef = useRef(0);

  // Tự động chọn lớp đầu tiên khi danh sách lớp load xong từ API
  useEffect(() => {
    if (!selectedClassId && myClasses.length > 0) {
      setSelectedClassId(myClasses[0].id);
    }
  }, [myClasses, selectedClassId]);

  const selectedClass = useMemo(
    () => myClasses.find((c) => c.id === selectedClassId) || null,
    [myClasses, selectedClassId]
  );

  const enrolledBookingRows = useMemo(() => {
    if (!selectedClassId) return [];
    const matchedBookings = bookings.filter(
      (b) => b.classId === selectedClassId && b.status === 'Confirmed'
    );
    return matchedBookings.map((b) => {
      const st = users.find((u) => u.id === b.memberId || u.memberId === b.memberId);
      const name = st?.fullName || b.memberName || 'Học viên';
      return {
        bookingId: b.bookingId || b.id,
        memberId: st?.id || b.memberId,
        memberName: name,
        avatar:
          st?.avatar ||
          name
            .trim()
            .split(/\s+/)
            .slice(-2)
            .map((w) => w[0]?.toUpperCase() || '')
            .join(''),
        phone: st?.phone || '',
      };
    });
  }, [bookings, users, selectedClassId]);

  const dateKey = selectedDate ? selectedDate.format('YYYY-MM-DD') : dayjs().format('YYYY-MM-DD');

  const loadLiveAttendance = useCallback(async (sessionId) => {
    if (ENV.USE_MOCK || !sessionId) return;
    const reqId = ++attendanceReqIdRef.current;
    setLoadingSession(true);
    setSessionError('');
    try {
      const data = await coachApi.getSessionAttendance(sessionId);
      if (reqId !== attendanceReqIdRef.current) return;
      setSessionLocked(Boolean(data?.isLocked));
      const records = Array.isArray(data?.records) ? data.records : [];
      const currentUsers = usersRef.current || [];
      setDraftRows(
        records.map((rec) => {
          const st = currentUsers.find((u) => u.id === rec.memberId || u.memberId === rec.memberId);
          const name = rec.memberName || st?.fullName || 'Học viên';
          const resolvedStatus = rec.status || 'Present';
          const resolvedNote = rec.notes || '';
          return {
            bookingId: rec.bookingId,
            attendanceId: rec.attendanceId || null,
            memberId: rec.memberId,
            memberName: name,
            avatar:
              st?.avatar ||
              name
                .trim()
                .split(/\s+/)
                .slice(-2)
                .map((w) => w[0]?.toUpperCase() || '')
                .join(''),
            phone: st?.phone || '',
            status: resolvedStatus,
            note: resolvedNote,
            originalStatus: rec.status || null,
            originalNote: resolvedNote,
            isLocked: Boolean(rec.isLocked || data?.isLocked),
          };
        })
      );
    } catch (err) {
      if (reqId !== attendanceReqIdRef.current) return;
      setSessionError(err?.message || 'Không tải được dữ liệu điểm danh của buổi học.');
      setDraftRows([]);
    } finally {
      if (reqId === attendanceReqIdRef.current) {
        setLoadingSession(false);
      }
    }
  }, []);

  const loadLiveHistory = useCallback(async () => {
    if (ENV.USE_MOCK || myClasses.length === 0) {
      setLiveHistory([]);
      return;
    }
    setLoadingHistory(true);
    try {
      const sessionsToCheck = myClasses.filter((c) => c.sessionId).slice(0, 20);
      const settled = await Promise.allSettled(
        sessionsToCheck.map(async (cls) => {
          const data = await coachApi.getSessionAttendance(cls.sessionId);
          return { cls, data };
        })
      );
      const rows = settled
        .filter((r) => r.status === 'fulfilled' && r.value?.data)
        .map(({ value: { cls, data } }) => {
          const marked = (data.records || []).filter((rec) => rec.attendanceId || rec.status);
          if (marked.length === 0) return null;
          return {
            id: cls.sessionId,
            classId: cls.id,
            className: data.className || cls.name,
            date: data.startAt ? dayjs(data.startAt).format('YYYY-MM-DD') : cls.sessionDate || '',
            isLocked: Boolean(data.isLocked),
            records: marked,
          };
        })
        .filter(Boolean);
      setLiveHistory(rows);
    } finally {
      setLoadingHistory(false);
    }
  }, [myClasses]);

  useEffect(() => {
    if (!ENV.USE_MOCK && activeTab === 'history') {
      loadLiveHistory();
    }
  }, [activeTab, loadLiveHistory]);

  // Nạp dữ liệu điểm danh thật từ BE (Live mode — không phụ thuộc dateKey để tránh reset draft)
  useEffect(() => {
    if (ENV.USE_MOCK) return;
    if (!selectedClassId) {
      setDraftRows([]);
      setSessionLocked(false);
      return;
    }
    const sid = selectedClass?.sessionId || selectedClassId;
    loadLiveAttendance(sid);
  }, [selectedClassId, selectedClass?.sessionId, loadLiveAttendance]);

  // Nạp dữ liệu điểm danh ở chế độ Mock
  useEffect(() => {
    if (!ENV.USE_MOCK) return;
    if (!selectedClassId) {
      setDraftRows([]);
      setSessionLocked(false);
      return;
    }

    setSessionLocked(false);
    const existing = attendanceRecords.find(
      (s) => s.classId === selectedClassId && s.date === dateKey
    );

    const rows = enrolledBookingRows.map((st) => {
      const prevRec = existing?.records?.find((r) => r.memberId === st.memberId);
      return {
        bookingId: st.bookingId,
        attendanceId: prevRec?.attendanceId || null,
        memberId: st.memberId,
        memberName: st.memberName,
        avatar: st.avatar,
        phone: st.phone,
        status: prevRec?.status || 'Present',
        note: prevRec?.note || '',
        originalStatus: prevRec?.status || null,
        originalNote: prevRec?.note || '',
        isLocked: false,
      };
    });
    setDraftRows(rows);
  }, [selectedClassId, dateKey, enrolledBookingRows, attendanceRecords]);

  const updateRow = (memberId, field, value) => {
    setDraftRows((prev) =>
      prev.map((row) => (row.memberId === memberId && !row.isLocked ? { ...row, [field]: value } : row))
    );
  };

  const markAllPresent = () => {
    setDraftRows((prev) => prev.map((r) => (r.isLocked ? r : { ...r, status: 'Present' })));
    notify.info('Đã đánh dấu toàn bộ học viên Có mặt.');
  };

  const handleSaveAttendance = async () => {
    if (!selectedClass) return;
    setSaving(true);
    try {
      const res = await saveAttendanceSession(
        {
          classId: selectedClass.id,
          sessionId: selectedClass.sessionId || selectedClass.id,
          className: selectedClass.name,
          coachId: user.id,
          date: dateKey,
          records: draftRows.map(
            ({
              memberId,
              memberName,
              bookingId,
              attendanceId,
              status,
              note,
              originalStatus,
              originalNote,
              isLocked,
            }) => ({
              memberId,
              memberName,
              bookingId,
              attendanceId,
              status,
              note,
              originalStatus,
              originalNote,
              isLocked,
            })
          ),
        },
        `${user.fullName} (Coach)`
      );
      if (res && !res.ok) {
        notify.error(res.message || 'Lưu điểm danh thất bại.');
        return;
      }
      if (!ENV.USE_MOCK) {
        await loadLiveAttendance(selectedClass.sessionId || selectedClass.id);
      }
      notify.success(`Đã lưu điểm danh lớp "${selectedClass.name}" thành công!`);
    } finally {
      setSaving(false);
    }
  };

  const handleLockAttendance = async () => {
    if (!selectedClass || ENV.USE_MOCK) return;
    setLocking(true);
    try {
      await coachApi.lockSessionAttendance(
        selectedClass.sessionId || selectedClass.id,
        `Chốt điểm danh bởi ${user?.fullName || 'HLV'}`
      );
      await loadLiveAttendance(selectedClass.sessionId || selectedClass.id);
      notify.success('Đã khóa sổ điểm danh buổi học!');
    } catch (err) {
      notify.error(err?.message || 'Khóa điểm danh thất bại.');
    } finally {
      setLocking(false);
    }
  };

  const handleUnlockAttendance = async () => {
    if (!selectedClass || ENV.USE_MOCK) return;
    setLocking(true);
    try {
      await coachApi.unlockSessionAttendance(
        selectedClass.sessionId || selectedClass.id,
        `Mở khóa điểm danh bởi ${user?.fullName || 'Quản lý'}`
      );
      await loadLiveAttendance(selectedClass.sessionId || selectedClass.id);
      notify.success('Đã mở khóa sổ điểm danh buổi học!');
    } catch (err) {
      notify.error(err?.message || 'Mở khóa điểm danh thất bại.');
    } finally {
      setLocking(false);
    }
  };

  const summary = useMemo(() => {
    const present = draftRows.filter((r) => r.status === 'Present').length;
    const late = draftRows.filter((r) => r.status === 'Late').length;
    const absent = draftRows.filter((r) => r.status === 'Absent').length;
    return { present, late, absent, total: draftRows.length };
  }, [draftRows]);

  const myHistory = useMemo(
    () => (ENV.USE_MOCK ? attendanceRecords.filter((a) => a.coachId === user?.id) : liveHistory),
    [attendanceRecords, user, liveHistory]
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
          disabled={Boolean(r.isLocked || sessionLocked)}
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
          disabled={Boolean(r.isLocked || sessionLocked)}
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
                        style={{ minWidth: 320 }}
                        placeholder="Chọn buổi học phụ trách"
                        options={myClasses.map((c) => ({
                          value: c.id,
                          label: `${c.name}${c.sessionDate ? ` — ${c.sessionDate}` : ''} (${c.startTime}–${c.endTime})`,
                        }))}
                      />
                      {ENV.USE_MOCK ? (
                        <DatePicker
                          value={selectedDate}
                          onChange={(d) => setSelectedDate(d || dayjs())}
                          format="DD/MM/YYYY"
                          allowClear={false}
                        />
                      ) : selectedClass?.sessionDate ? (
                        <Tag color="cyan" className="m-0 py-1 px-2.5 text-xs font-semibold">
                          Ngày buổi học: {selectedClass.sessionDate}
                        </Tag>
                      ) : null}
                    </Space>

                    <Space wrap>
                      <Button
                        icon={<CheckCheck className="h-4 w-4" />}
                        onClick={markAllPresent}
                        disabled={draftRows.length === 0 || sessionLocked}
                      >
                        Tất cả Có mặt
                      </Button>
                      <Button
                        type="primary"
                        loading={saving}
                        icon={<Save className="h-4 w-4" />}
                        onClick={handleSaveAttendance}
                        disabled={draftRows.length === 0 || sessionLocked}
                      >
                        Lưu điểm danh
                      </Button>
                      {!ENV.USE_MOCK && selectedClass && sessionLocked && role === ROLES.MANAGER && (
                        <Popconfirm
                          title="Mở khóa sổ điểm danh buổi này?"
                          description="Sau khi mở khóa, trạng thái điểm danh có thể chỉnh sửa lại."
                          onConfirm={handleUnlockAttendance}
                          okText="Mở khóa"
                          cancelText="Hủy"
                        >
                          <Button loading={locking} icon={<Unlock className="h-4 w-4" />}>
                            Mở khóa điểm danh
                          </Button>
                        </Popconfirm>
                      )}
                      {!ENV.USE_MOCK && selectedClass && !sessionLocked && draftRows.some((r) => r.attendanceId) && (
                        <Popconfirm
                          title="Chốt & khóa sổ điểm danh buổi này?"
                          description="Sau khi khóa, trạng thái điểm danh sẽ không thể chỉnh sửa từ HLV."
                          onConfirm={handleLockAttendance}
                          okText="Khóa sổ"
                          cancelText="Hủy"
                        >
                          <Button loading={locking} icon={<Lock className="h-4 w-4" />}>
                            Khóa sổ điểm danh
                          </Button>
                        </Popconfirm>
                      )}
                    </Space>
                  </div>

                  {sessionLocked && (
                    <Alert
                      type="warning"
                      showIcon
                      className="mb-4 rounded-xl"
                      message="Buổi học này đã được khóa điểm danh"
                      description="Trạng thái điểm danh đã chốt và không thể chỉnh sửa thêm."
                    />
                  )}

                  {sessionError && (
                    <Alert
                      type="error"
                      showIcon
                      className="mb-4 rounded-xl"
                      message={sessionError}
                    />
                  )}

                  {/* Quick summary tags */}
                  <div className="mb-4 flex flex-wrap items-center gap-2">
                    <Tag color="default">Tổng: {summary.total} học viên</Tag>
                    <Tag color="green">Có mặt: {summary.present}</Tag>
                    <Tag color="gold">Đi muộn: {summary.late}</Tag>
                    <Tag color="red">Vắng mặt: {summary.absent}</Tag>
                    {sessionLocked && <Tag color="orange">Đã khóa sổ</Tag>}
                  </div>

                  {loadingSession ? (
                    <div className="flex justify-center py-10">
                      <Spin />
                    </div>
                  ) : draftRows.length === 0 ? (
                    <Empty description="Lớp này chưa có học viên đăng ký để điểm danh." />
                  ) : (
                    <Table
                      rowKey="bookingId"
                      columns={columns}
                      dataSource={draftRows}
                      pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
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
                  loading={loadingHistory}
                  columns={historyColumns}
                  dataSource={myHistory}
                  pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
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
