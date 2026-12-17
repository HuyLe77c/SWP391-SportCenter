import { useMemo, useState } from 'react';
import {
  Alert,
  Button,
  Card,
  Checkbox,
  DatePicker,
  Form,
  Input,
  InputNumber,
  Modal,
  Popconfirm,
  Progress,
  Select,
  Space,
  Table,
  Tabs,
  Tag,
  Tooltip,
  Upload,
} from 'antd';
import {
  Building2,
  CalendarDays,
  Clock,
  Dumbbell,
  Image as ImageIcon,
  LayoutGrid,
  Pencil,
  Plus,
  Power,
  Search,
  Trash2,
  Upload as UploadIcon,
  UserCheck,
} from 'lucide-react';
import dayjs from 'dayjs';
import {
  PRESET_ROOM_IMAGES,
  compressImageFile,
  getCustomRoomImage,
  resolveFacilityImage,
} from '@/utils/roomMedia';
import { registrationLabels, registrationOptions } from '@/utils/registrationType';
import { groupManagerClasses, isCancelled, matchesManagerClass } from '@/utils/managerClassGroups';
import { buildSchedule } from '@/utils/classSchedule';
import PageHeader from '@/components/common/PageHeader';
import WeeklyTimetable from '@/components/common/WeeklyTimetable';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ROLES } from '@/constants/roles';
import { notify } from '@/utils/notify';

const WEEK_DAYS = [
  { label: 'Thứ 2', value: '2' },
  { label: 'Thứ 3', value: '3' },
  { label: 'Thứ 4', value: '4' },
  { label: 'Thứ 5', value: '5' },
  { label: 'Thứ 6', value: '6' },
  { label: 'Thứ 7', value: '7' },
  { label: 'Chủ Nhật', value: 'CN' },
];

// Danh sách khung giờ hoạt động chuẩn của trung tâm (06:00 -> 22:00, bước nhảy 30 phút)
const TIME_SLOT_OPTIONS = (() => {
  const slots = [];
  for (let h = 6; h <= 22; h += 1) {
    for (const m of [0, 30]) {
      if (h === 22 && m === 30) continue;
      const val = `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
      slots.push({ value: val, label: val });
    }
  }
  return slots;
})();

const parseDayArray = (dayOfWeekStr) =>
  String(dayOfWeekStr || '')
    .replace(/Thứ\s*/gi, '')
    .split(',')
    .map((d) => d.trim())
    .filter(Boolean);

const formatDayArray = (arr) => {
  if (!arr || arr.length === 0) return '';
  const nums = arr.filter((d) => d !== 'CN');
  const hasCN = arr.includes('CN');
  const parts = [];
  if (nums.length > 0) parts.push(`Thứ ${nums.join(', ')}`);
  if (hasCN) parts.push('CN');
  return parts.join(', ');
};

export default function ManagerClassesPage() {
  const {
    classes,
    sports,
    rooms,
    users,
    saveClass,
    deleteClass,
    saveSport,
    deleteSport,
    saveRoom,
    toggleRoomStatus,
    deleteRoom,
  } = useData();
  const { user } = useAuth();
  const actorName = `${user?.fullName} (${user?.role})`;

  const coaches = useMemo(
    () => users.filter((u) => u.role === ROLES.COACH && u.status === 'Active'),
    [users]
  );

  // Filters for Classes tab
  const [keyword, setKeyword] = useState('');
  const [sportFilter, setSportFilter] = useState('ALL');

  // Filters for Weekly Timetable tab
  const [timetableRoom, setTimetableRoom] = useState('ALL');
  const [timetableCoach, setTimetableCoach] = useState('ALL');

  // Class Modal
  const [classModalOpen, setClassModalOpen] = useState(false);
  const [editingClass, setEditingClass] = useState(null);
  const [savingClass, setSavingClass] = useState(false);
  const [savingSport, setSavingSport] = useState(false);
  const [savingRoom, setSavingRoom] = useState(false);
  const [roomImagePreview, setRoomImagePreview] = useState(null);
  const [previewRoomModal, setPreviewRoomModal] = useState(null);
  const [classForm] = Form.useForm();

  // Theo dõi realtime ngày/giờ/HLV/phòng để cảnh báo đỏ ngay khi bị trùng lịch
  const watchedDays = Form.useWatch('days', classForm);
  const watchedStart = Form.useWatch('startTime', classForm);
  const watchedEnd = Form.useWatch('endTime', classForm);
  const watchedCoachId = Form.useWatch('coachId', classForm);
  const watchedRoomId = Form.useWatch('roomId', classForm);

  const startDate = Form.useWatch('startDate', classForm);
  const weeks = Form.useWatch('weeks', classForm);
  const schedule = useMemo(
    () => editingClass ? null : buildSchedule(startDate, weeks, watchedDays, watchedStart, watchedEnd),
    [editingClass, startDate, weeks, watchedDays, watchedStart, watchedEnd]
  );

  const scheduleConflict = useMemo(() => {
    if (!classModalOpen) return null;
    if (watchedStart && watchedEnd && watchedStart >= watchedEnd) {
      return {
        type: 'time',
        message: 'Giờ kết thúc phải lớn hơn giờ bắt đầu.',
      };
    }
    if (!watchedDays?.length || !watchedStart || !watchedEnd) return null;

    const selectedRoomObj = rooms.find((r) => r.id === watchedRoomId);
    const selectedRoomName = selectedRoomObj?.name || watchedRoomId;

    for (const c of classes) {
      if (editingClass && c.id === editingClass.id) continue;
      if (c.status === 'Closed' || c.raw?.status === 'Cancelled') continue;
      if (c.sessionDate && (editingClass
        ? editingClass.sessionDate && c.sessionDate !== editingClass.sessionDate
        : !schedule?.includesDate(c.sessionDate))) continue;
      const cDays = parseDayArray(c.dayOfWeek);
      const hasDayOverlap = watchedDays.some((d) => cDays.includes(d));
      if (!hasDayOverlap) continue;
      const hasTimeOverlap = watchedStart < c.endTime && c.startTime < watchedEnd;
      if (!hasTimeOverlap) continue;

      if (watchedCoachId && c.coachId === watchedCoachId) {
        return {
          type: 'coach',
          message: `Trùng lịch HLV! HLV ${c.coachName} hiện đã có lịch lớp "${c.name}" vào ${c.sessionDate || c.dayOfWeek} (${c.startTime}–${c.endTime}).`,
        };
      }
      if (
        watchedRoomId &&
        (c.roomId === watchedRoomId || (selectedRoomName && c.roomName === selectedRoomName))
      ) {
        return {
          type: 'room',
          message: `Trùng lịch phòng tập! Phòng "${c.roomName}" hiện đã có lớp "${c.name}" vào ${c.sessionDate || c.dayOfWeek} (${c.startTime}–${c.endTime}).`,
        };
      }
    }
    return null;
  }, [classModalOpen, schedule, watchedDays, watchedStart, watchedEnd, watchedCoachId, watchedRoomId, classes, rooms, editingClass]);

  // Sport Modal
  const [sportModalOpen, setSportModalOpen] = useState(false);
  const [editingSport, setEditingSport] = useState(null);
  const [sportForm] = Form.useForm();

  // Room Modal
  const [roomModalOpen, setRoomModalOpen] = useState(false);
  const [editingRoom, setEditingRoom] = useState(null);
  const [roomForm] = Form.useForm();

  const classGroups = useMemo(() => groupManagerClasses(classes), [classes]);
  const filteredClasses = useMemo(
    () => classGroups.filter((group) => matchesManagerClass(group, sportFilter, keyword)),
    [classGroups, sportFilter, keyword]
  );

  const filteredTimetableClasses = useMemo(() => {
    const selectedRoomObj = rooms.find((r) => r.id === timetableRoom);
    return classes.filter((c) => {
      if (
        timetableRoom !== 'ALL' &&
        c.roomId !== timetableRoom &&
        (!selectedRoomObj || c.roomName !== selectedRoomObj.name)
      ) {
        return false;
      }
      if (timetableCoach !== 'ALL' && c.coachId !== timetableCoach) return false;
      return true;
    });
  }, [classes, rooms, timetableRoom, timetableCoach]);

  // Class handlers
  const openCreateClass = () => {
    setEditingClass(null);
    classForm.resetFields();
    classForm.setFieldsValue({
      startDate: dayjs().isBefore(dayjs().hour(17).minute(50).second(0)) ? dayjs() : dayjs().add(1, 'day'),
      weeks: 1,
      registrationType: 'Both',
      days: ['2', '4', '6'],
      startTime: '18:00',
      endTime: '19:00',
      capacity: 20,
      status: 'Open',
    });
    setClassModalOpen(true);
  };

  const openEditClass = (record) => {
    setEditingClass(record);
    const matchedRoom = rooms.find((r) => r.id === record.roomId || r.name === record.roomName);
    classForm.setFieldsValue({
      ...record,
      registrationType: record.registrationType ?? 'Both',
      roomId: matchedRoom ? matchedRoom.id : record.roomId,
      days: parseDayArray(record.dayOfWeek),
    });
    setClassModalOpen(true);
  };

  const handleSaveClass = async () => {
    try {
      const values = await classForm.validateFields();
      if (values.startTime >= values.endTime) {
        notify.error('Giờ kết thúc phải lớn hơn giờ bắt đầu!');
        return;
      }
      const payload = {
        ...(editingClass || {}),
        ...values,
        dayOfWeek: formatDayArray(values.days),
      };
      delete payload.days;
      if (!editingClass) {
        if (!schedule || !dayjs(schedule.sessionAt(0).startAt).isAfter(dayjs().add(10, 'minute'))) {
          notify.error('Buổi đầu phải bắt đầu sau hơn 10 phút. Vui lòng chọn lại ngày hoặc giờ.');
          return;
        }
        payload.schedule = schedule;
        delete payload.startDate;
      }

      setSavingClass(true);
      const res = await saveClass(payload, actorName);
      if (res && !res.ok) {
        if (res.classCreated) setClassModalOpen(false);
        notify.error(res.message);
        return;
      }
      notify.success(editingClass ? 'Đã cập nhật lớp học & phân công HLV!' : 'Đã tạo lớp học mới!');
      setClassModalOpen(false);
    } catch {
      // form validation
    } finally {
      setSavingClass(false);
    }
  };

  // Sport handlers
  const openSportModal = (sport = null) => {
    setEditingSport(sport);
    sportForm.resetFields();
    sportForm.setFieldsValue(sport || { color: '#10b981' });
    setSportModalOpen(true);
  };

  const handleSaveSport = async () => {
    try {
      const values = await sportForm.validateFields();
      setSavingSport(true);
      const res = await saveSport(editingSport ? { ...editingSport, ...values } : values, actorName);
      if (res && !res.ok) {
        notify.error(res.message || 'Lưu bộ môn thất bại.');
        return;
      }
      notify.success(editingSport ? 'Đã cập nhật bộ môn!' : 'Đã thêm bộ môn mới!');
      setSportModalOpen(false);
    } catch {
      // validation
    } finally {
      setSavingSport(false);
    }
  };

  // Room handlers
  const openRoomModal = (room = null) => {
    setEditingRoom(room);
    roomForm.resetFields();
    roomForm.setFieldsValue(room || { capacity: 20, status: 'Active' });
    setRoomImagePreview(room ? getCustomRoomImage(room) || room.imageUrl || null : null);
    setRoomModalOpen(true);
  };

  const handleRoomImageUpload = async (file) => {
    if (!file.type?.startsWith('image/')) {
      notify.error('Vui lòng chọn file ảnh (JPG, PNG, WebP...).');
      return Upload.LIST_IGNORE;
    }
    try {
      const compressed = await compressImageFile(file);
      setRoomImagePreview(compressed);
      notify.success('Đã tải ảnh phòng tập.');
    } catch (err) {
      notify.error(err?.message || 'Không thể đọc file ảnh.');
    }
    return false;
  };

  const handleSaveRoom = async () => {
    try {
      const values = await roomForm.validateFields();
      setSavingRoom(true);
      const payload = {
        ...(editingRoom || {}),
        ...values,
        imageUrl: roomImagePreview,
      };
      const res = await saveRoom(payload, actorName);
      if (res && !res.ok) {
        notify.error(res.message || 'Lưu phòng tập thất bại.');
        return;
      }
      notify.success(editingRoom ? 'Đã cập nhật phòng tập!' : 'Đã thêm phòng tập mới!');
      setRoomModalOpen(false);
    } catch {
      // validation
    } finally {
      setSavingRoom(false);
    }
  };

  const handleToggleRoom = async (room) => {
    const res = await toggleRoomStatus(room.id, actorName);
    if (res && !res.ok) {
      notify.error(res.message || 'Cập nhật trạng thái phòng tập thất bại.');
      return;
    }
    notify.success(
      room.status === 'Active'
        ? `Đã chuyển phòng "${room.name}" sang trạng thái bảo trì.`
        : `Đã kích hoạt lại phòng "${room.name}".`
    );
  };

  const handleDeleteRoom = async (room) => {
    const res = await deleteRoom(room.id, actorName);
    if (res && !res.ok) {
      notify.error(res.message || 'Xóa phòng tập thất bại.');
      return;
    }
    notify.success(`Đã xóa phòng tập "${room.name}".`);
  };

  const classInfoColumn = {
    title: 'Lớp học & Bộ môn',
    dataIndex: 'name',
    key: 'name',
    render: (name, r) => (
      <div>
        <p className="font-semibold text-slate-900">{name}</p>
        <Tag color="cyan" className="mt-1 text-xs">
          {r.sportName}
        </Tag>
        <p className="mt-1 text-xs text-slate-500">{registrationLabels[r.registrationType ?? 'Both']}</p>
      </div>
    ),
  };

  const coachColumn = {
    title: 'HLV & Phòng tập',
    key: 'coachRoom',
    render: (_, r) => (
      <div>
        <p className="flex items-center gap-1.5 text-sm font-medium text-slate-800">
          <UserCheck className="h-3.5 w-3.5 shrink-0 text-emerald-500" />
          {r.coachName}
        </p>
        <p className="mt-0.5 text-xs text-slate-500">{r.roomName}</p>
      </div>
    ),
  };

  const sessionColumns = [
    coachColumn,
    {
      title: 'Lịch học',
      key: 'schedule',
      width: 145,
      render: (_, r) => (
        <div>
          <p className="text-sm font-medium text-slate-800">
            {r.dayOfWeek}
            {r.sessionDate ? ` · ${r.sessionDate}` : ''}
          </p>
          <p className="text-xs text-slate-500">
            {r.startTime} – {r.endTime}
          </p>
          {r.isPast && (
            <Tag color="orange" className="mt-1 m-0 text-[11px]">
              Đã qua giờ
            </Tag>
          )}
        </div>
      ),
    },
    {
      title: 'Sĩ số',
      key: 'enrolled',
      width: 120,
      render: (_, r) => {
        const pct = Math.round((r.enrolled / (r.capacity || 1)) * 100);
        return (
          <div>
            <div className="flex justify-between text-xs">
              <span>
                {r.enrolled}/{r.capacity}
              </span>
              <span className="font-semibold">{pct}%</span>
            </div>
            <Progress
              percent={pct}
              size="small"
              showInfo={false}
              strokeColor={pct >= 100 ? '#ef4444' : pct >= 80 ? '#f59e0b' : '#10b981'}
            />
          </div>
        );
      },
    },
    {
      title: <span className="whitespace-nowrap">Trạng thái</span>,
      dataIndex: 'status',
      key: 'status',
      align: 'center',
      width: 118,
      render: (s, row) => isCancelled(row) ? <Tag>Đã hủy</Tag> : (
        <Tag color={s === 'Open' ? 'green' : s === 'Full' ? 'red' : 'default'} className="m-0">
          {s === 'Open' ? 'Đang mở' : s === 'Full' ? 'Đã đầy' : 'Tạm đóng'}
        </Tag>
      ),
    },
    {
      title: 'Thao tác',
      key: 'actions',
      align: 'center',
      width: 165,
      render: (_, r) => isCancelled(r) ? null : (
        <Space size="small">
          <Tooltip title="Chỉnh sửa thông tin lớp học & phân công HLV">
            <Button size="small" icon={<Pencil className="h-3.5 w-3.5" />} onClick={() => openEditClass(r)}>
              Chỉnh sửa
            </Button>
          </Tooltip>
          <Popconfirm
            title={r.sessionDate ? 'Hủy buổi ngày ' + r.sessionDate + '?' : 'Xóa lớp học này?'}
            description={r.sessionDate ? 'Các buổi khác của lớp vẫn được giữ.' : 'Lịch đặt của học viên thuộc lớp này cũng sẽ bị hủy.'}
            onConfirm={async () => {
              const res = await deleteClass(r.id, actorName);
              if (res?.ok !== false) notify.success(r.sessionDate ? 'Đã hủy buổi ' + r.sessionDate : `Đã xóa lớp "${r.name}"`);
            }}
            okText={r.sessionDate ? 'Hủy buổi' : 'Xóa'}
            cancelText="Quay lại"
            okButtonProps={{ danger: true }}
          >
            <Tooltip title={r.sessionDate ? 'Hủy buổi học' : 'Xóa lớp học'}>
              <Button size="small" type="primary" danger icon={<Trash2 className="h-3.5 w-3.5" />} />
            </Tooltip>
          </Popconfirm>
        </Space>
      ),
    },
  ];

  const classColumns = [
    classInfoColumn,
    coachColumn,
    {
      title: 'Lịch học',
      key: 'schedule',
      render: (_, group) => (
        <div>
          <p className="text-sm font-medium">{group.days} · {group.time}</p>
          <p className="mt-1 text-xs text-slate-500">{group.dates}</p>
          {group.cancelled > 0 && <Tag className="mt-1">Đã hủy {group.cancelled} buổi</Tag>}
        </div>
      ),
    },
    {
      title: 'Buổi tiếp theo',
      key: 'next',
      render: (_, { next, sessions, cancelled }) => next ? (
        <div>
          <p className="font-medium">{next.sessionDate || next.dayOfWeek} · {next.startTime}</p>
          <p className="mt-1 text-xs text-slate-500">
            {next.enrolled}/{next.capacity} học viên · {next.status === 'Closed' ? 'Tạm đóng' : next.enrolled >= next.capacity ? 'Đã đầy' : 'Đang mở'}
          </p>
        </div>
      ) : <Tag>{cancelled === sessions.length ? 'Đã hủy' : 'Không còn buổi sắp tới'}</Tag>,
    },
    Table.EXPAND_COLUMN,
  ];

  const sportColumns = [
    {
      title: 'Tên bộ môn',
      dataIndex: 'name',
      key: 'name',
      render: (name, r) => (
        <span className="flex items-center gap-2 font-semibold text-slate-900">
          <span className="inline-block h-3.5 w-3.5 rounded-full" style={{ backgroundColor: r.color }} />
          {name}
        </span>
      ),
    },
    {
      title: 'Số lớp đang mở',
      key: 'count',
      render: (_, r) => classes.filter((c) => c.sportId === r.id).length,
    },
    {
      title: 'Thao tác',
      key: 'actions',
      align: 'center',
      width: 140,
      render: (_, r) => (
        <Space>
          <Button size="small" icon={<Pencil className="h-3.5 w-3.5" />} onClick={() => openSportModal(r)}>
            Sửa
          </Button>
          <Popconfirm
            title="Xóa bộ môn này?"
            onConfirm={async () => {
              const res = await deleteSport(r.id, actorName);
              if (res?.ok !== false) notify.success(`Đã xóa bộ môn "${r.name}"`);
            }}
            okText="Xóa"
            cancelText="Hủy"
            okButtonProps={{ danger: true }}
          >
            <Button size="small" type="primary" danger icon={<Trash2 className="h-3.5 w-3.5" />} />
          </Popconfirm>
        </Space>
      ),
    },
  ];

  const roomColumns = [
    {
      title: 'Mã phòng',
      dataIndex: 'code',
      key: 'code',
      width: 120,
      render: (v) => (
        <span className="font-mono text-xs font-semibold text-slate-600">{v || '—'}</span>
      ),
    },
    {
      title: 'Tên phòng tập / Khu vực',
      dataIndex: 'name',
      key: 'name',
      render: (v, r) => {
        const thumbUrl = resolveFacilityImage({ room: r });
        return (
          <div className="flex items-center gap-3">
            <button
              type="button"
              onClick={() => setPreviewRoomModal({ ...r, imageUrl: thumbUrl })}
              className="group relative h-11 w-16 shrink-0 cursor-pointer overflow-hidden rounded-lg border border-slate-200 bg-slate-100"
              title="Bấm để xem ảnh lớn"
            >
              <img src={thumbUrl} alt={v} className="h-full w-full object-cover transition group-hover:scale-105" />
            </button>
            <div>
              <strong>{v}</strong>
              {r.description && <p className="mt-0.5 text-xs text-slate-500">{r.description}</p>}
            </div>
          </div>
        );
      },
    },
    { title: 'Sức chứa tối đa', dataIndex: 'capacity', key: 'capacity', width: 140, render: (v) => `${v} người` },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      key: 'status',
      width: 130,
      render: (s) => (
        <Tag color={s === 'Active' ? 'green' : 'orange'}>
          {s === 'Active' ? 'Sẵn sàng' : 'Đang bảo trì'}
        </Tag>
      ),
    },
    {
      title: 'Thao tác',
      key: 'actions',
      align: 'center',
      width: 240,
      render: (_, r) => (
        <Space size="small">
          <Button size="small" icon={<Pencil className="h-3.5 w-3.5" />} onClick={() => openRoomModal(r)}>
            Sửa
          </Button>
          <Tooltip title={r.status === 'Active' ? 'Chuyển sang bảo trì' : 'Kích hoạt lại phòng'}>
            <Button
              size="small"
              icon={<Power className="h-3.5 w-3.5" />}
              onClick={() => handleToggleRoom(r)}
            >
              {r.status === 'Active' ? 'Bảo trì' : 'Mở lại'}
            </Button>
          </Tooltip>
          <Popconfirm
            title={`Xóa phòng tập "${r.name}"?`}
            description="Thao tác này sẽ xóa phòng khỏi cơ sở dữ liệu."
            onConfirm={() => handleDeleteRoom(r)}
            okText="Xóa"
            cancelText="Hủy"
            okButtonProps={{ danger: true }}
          >
            <Button size="small" type="primary" danger icon={<Trash2 className="h-3.5 w-3.5" />} />
          </Popconfirm>
        </Space>
      ),
    },
  ];

  const tabs = [
    {
      key: 'classes',
      label: (
        <span className="flex items-center gap-2">
          <CalendarDays className="h-4 w-4" /> Lớp học & Phân công HLV ({classGroups.length})
        </span>
      ),
      children: (
        <>
          <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
            <div className="flex flex-1 flex-col gap-2 sm:flex-row">
              <Input
                allowClear
                prefix={<Search className="h-4 w-4 text-slate-400" />}
                placeholder="Tìm theo tên lớp, HLV, phòng tập..."
                value={keyword}
                onChange={(e) => setKeyword(e.target.value)}
                className="sm:max-w-xs"
              />
              <Select
                value={sportFilter}
                onChange={setSportFilter}
                style={{ width: 200 }}
                options={[
                  { value: 'ALL', label: 'Tất cả bộ môn' },
                  ...sports.map((s) => ({ value: s.id, label: s.name })),
                ]}
              />
            </div>
            <Button type="primary" icon={<Plus className="h-4 w-4" />} onClick={openCreateClass}>
              Tạo lớp & Phân công HLV
            </Button>
          </div>
          <Table
            rowKey="id"
            columns={classColumns}
            dataSource={filteredClasses}
            expandable={{
              columnTitle: 'Chi tiết',
              columnWidth: 150,
              expandIcon: ({ expanded, onExpand, record }) => (
                <Button size="small" aria-expanded={expanded} onClick={(event) => onExpand(record, event)}>
                  {expanded ? 'Thu gọn' : 'Xem ' + record.sessions.length + ' buổi'}
                </Button>
              ),
              expandedRowRender: (group) => (
                <Table
                  rowKey="id"
                  size="small"
                  columns={sessionColumns}
                  dataSource={group.sessions}
                  pagination={{ pageSize: 6, showSizeChanger: false, hideOnSinglePage: true, simple: true }}
                />
              ),
            }}
            pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
            scroll={{ x: 780 }}
          />
        </>
      ),
    },
    {
      key: 'timetable',
      label: (
        <span className="flex items-center gap-2">
          <LayoutGrid className="h-4 w-4" /> Lịch hoạt động tuần
        </span>
      ),
      children: (
        <>
          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            <div className="flex flex-wrap gap-2">
              <Select
                value={timetableRoom}
                onChange={setTimetableRoom}
                style={{ width: 220 }}
                options={[
                  { value: 'ALL', label: 'Tất cả phòng tập' },
                  ...rooms.map((r) => ({ value: r.id, label: r.name })),
                ]}
              />
              <Select
                value={timetableCoach}
                onChange={setTimetableCoach}
                style={{ width: 220 }}
                options={[
                  { value: 'ALL', label: 'Tất cả huấn luyện viên' },
                  ...coaches.map((c) => ({ value: c.id, label: c.fullName })),
                ]}
              />
            </div>
            <Button type="primary" icon={<Plus className="h-4 w-4" />} onClick={openCreateClass}>
              Thêm lịch lớp mới
            </Button>
          </div>

          <WeeklyTimetable
            classes={filteredTimetableClasses}
            sports={sports}
            showStudentsInDetail
            renderDetailActions={(cls, closeDetail) => (
              <>
                <Popconfirm
                  title="Xóa lớp học này?"
                  description="Lịch đặt của học viên thuộc lớp này cũng sẽ bị hủy."
                  onConfirm={async () => {
                    const res = await deleteClass(cls.id, actorName);
                    if (res?.ok !== false) notify.success(`Đã xóa lớp "${cls.name}"`);
                    closeDetail();
                  }}
                  okText="Xóa"
                  cancelText="Hủy"
                  okButtonProps={{ danger: true }}
                >
                  <Button type="primary" danger icon={<Trash2 className="h-3.5 w-3.5" />}>
                    Xóa lớp
                  </Button>
                </Popconfirm>
                <Button
                  type="primary"
                  icon={<Pencil className="h-3.5 w-3.5" />}
                  onClick={() => {
                    closeDetail();
                    openEditClass(cls);
                  }}
                >
                  Chỉnh sửa lớp
                </Button>
              </>
            )}
          />
        </>
      ),
    },
    {
      key: 'sports',
      label: (
        <span className="flex items-center gap-2">
          <Dumbbell className="h-4 w-4" /> Bộ môn ({sports.length})
        </span>
      ),
      children: (
        <>
          <div className="mb-4 flex justify-end">
            <Button type="primary" icon={<Plus className="h-4 w-4" />} onClick={() => openSportModal()}>
              Thêm bộ môn
            </Button>
          </div>
          <Table
            rowKey="id"
            columns={sportColumns}
            dataSource={sports}
            pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
          />
        </>
      ),
    },
    {
      key: 'rooms',
      label: (
        <span className="flex items-center gap-2">
          <Building2 className="h-4 w-4" /> Phòng tập ({rooms.length})
        </span>
      ),
      children: (
        <>
          <div className="mb-4 flex justify-end">
            <Button type="primary" icon={<Plus className="h-4 w-4" />} onClick={() => openRoomModal()}>
              Thêm phòng tập
            </Button>
          </div>
          <Table
            rowKey="id"
            columns={roomColumns}
            dataSource={rooms}
            pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
          />
        </>
      ),
    },
  ];

  return (
    <div>
      <PageHeader
        title="Quản lý Lớp học, Bộ môn, Phòng tập & Lịch"
        subtitle="Thiết lập lớp học, xem lịch hoạt động toàn trung tâm, phân công HLV và tự động chống trùng lịch"
      />

      <Card className="rounded-2xl border-slate-200/80 shadow-sm">
        <Tabs items={tabs} />
      </Card>

      {/* Modal Lớp học & Phân công HLV */}
      <Modal
        open={classModalOpen}
        title={editingClass ? `Cập nhật lớp: ${editingClass.name}` : 'Tạo lớp học & Phân công HLV'}
        onCancel={() => !savingClass && setClassModalOpen(false)}
        onOk={handleSaveClass}
        confirmLoading={savingClass}
        okButtonProps={{ disabled: Boolean(scheduleConflict) || savingClass }}
        okText="Lưu lớp học"
        cancelText="Hủy"
        width={660}
      >
        <Form disabled={savingClass} form={classForm} layout="vertical" className="mt-4">
          <Form.Item name="name" label="Tên lớp học" rules={[{ required: true, message: 'Nhập tên lớp học' }]}>
            <Input placeholder="VD: Yoga Sáng Năng Lượng" />
          </Form.Item>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <Form.Item name="sportId" label="Bộ môn" rules={[{ required: true, message: 'Chọn bộ môn' }]}>
              <Select options={sports.map((s) => ({ value: s.id, label: s.name }))} placeholder="Chọn bộ môn" />
            </Form.Item>

            <Form.Item
              name="coachId"
              label="Phân công Huấn luyện viên"
              rules={[{ required: true, message: 'Chọn HLV phụ trách' }]}
            >
              <Select
                options={coaches.map((c) => ({
                  value: c.id,
                  label: `${c.fullName} (${c.specialty || 'HLV'})`,
                }))}
                placeholder="Chọn HLV"
              />
            </Form.Item>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <Form.Item name="roomId" label="Phòng tập" rules={[{ required: true, message: 'Chọn phòng tập' }]}>
              <Select
                options={rooms
                  .filter((r) => r.status === 'Active')
                  .map((r) => ({ value: r.id, label: `${r.name} (tối đa ${r.capacity})` }))}
                placeholder="Chọn phòng tập"
              />
            </Form.Item>

            <Form.Item name="capacity" label="Sức chứa lớp" rules={[{ required: true }]}>
              <InputNumber className="w-full" min={1} max={100} />
            </Form.Item>
          </div>

          <Form.Item
            name="registrationType"
            label="Hình thức đăng ký"
            rules={[{ required: true, message: 'Chọn hình thức đăng ký' }]}
            extra={editingClass ? 'Áp dụng cho toàn bộ lớp. Các lượt đã đặt vẫn được giữ.' : undefined}
          >
            <Select options={registrationOptions} />
          </Form.Item>

          {!editingClass && (
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <Form.Item name="startDate" label="Ngày bắt đầu tính lịch" rules={[{ required: true, message: 'Chọn ngày bắt đầu' }]}>
                <DatePicker className="w-full" format="DD/MM/YYYY" disabledDate={(date) => date.isBefore(dayjs(), 'day')} />
              </Form.Item>
              <Form.Item name="weeks" label="Số tuần học" rules={[{ required: true, type: 'integer', min: 1, message: 'Nhập số tuần nguyên dương' }]}>
                <InputNumber className="w-full" min={1} />
              </Form.Item>
            </div>
          )}

          <Form.Item
            name="days"
            label="Ngày học trong tuần"
            rules={[{ required: true, message: 'Chọn ít nhất 1 ngày trong tuần' }]}
          >
            <Checkbox.Group
              options={WEEK_DAYS}
              disabled={Boolean(editingClass?.sessionDate)}
              className="!flex flex-wrap gap-x-2.5 gap-y-1.5"
            />
          </Form.Item>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <Form.Item
              name="startTime"
              label="Giờ bắt đầu"
              rules={[{ required: true, message: 'Chọn giờ bắt đầu' }]}
            >
              <Select
                showSearch
                placeholder="Chọn giờ bắt đầu"
                options={TIME_SLOT_OPTIONS}
              />
            </Form.Item>

            <Form.Item
              name="endTime"
              label="Giờ kết thúc"
              rules={[{ required: true, message: 'Chọn giờ kết thúc' }]}
            >
              <Select
                showSearch
                placeholder="Chọn giờ kết thúc"
                options={TIME_SLOT_OPTIONS.map((opt) => ({
                  ...opt,
                  disabled: Boolean(watchedStart && opt.value <= watchedStart),
                }))}
              />
            </Form.Item>

            <Form.Item name="status" label="Trạng thái">
              <Select
                options={[
                  { value: 'Open', label: 'Đang mở đăng ký' },
                  { value: 'Full', label: 'Đã đầy' },
                  { value: 'Closed', label: 'Tạm đóng' },
                ]}
              />
            </Form.Item>
          </div>

          {schedule && (
            <Alert className="mb-3" type="info" showIcon
              message={weeks + ' tuần · ' + schedule.length + ' buổi'}
              description={'Buổi đầu ' + schedule.sessionAt(0).sessionDate + ' · Buổi cuối ' + schedule.sessionAt(schedule.length - 1).sessionDate}
            />
          )}
          {scheduleConflict && (
            <Alert
              type="error"
              showIcon
              className="mt-2 rounded-xl"
              message={scheduleConflict.message}
            />
          )}
        </Form>
      </Modal>

      {/* Modal Bộ môn */}
      <Modal
        open={sportModalOpen}
        title={editingSport ? 'Cập nhật bộ môn' : 'Thêm bộ môn mới'}
        onCancel={() => setSportModalOpen(false)}
        onOk={handleSaveSport}
        confirmLoading={savingSport}
        okText="Lưu"
        cancelText="Hủy"
      >
        <Form form={sportForm} layout="vertical" className="mt-4">
          <Form.Item name="name" label="Tên bộ môn" rules={[{ required: true, message: 'Nhập tên bộ môn' }]}>
            <Input placeholder="VD: Aerobic, Cầu lông..." />
          </Form.Item>
          <Form.Item name="color" label="Màu đại diện (Hex)">
            <Input type="color" className="h-10 w-24 cursor-pointer p-1" />
          </Form.Item>
        </Form>
      </Modal>

      {/* Modal Phòng tập */}
      <Modal
        open={roomModalOpen}
        title={editingRoom ? `Cập nhật phòng tập: ${editingRoom.name}` : 'Thêm phòng tập mới'}
        onCancel={() => setRoomModalOpen(false)}
        onOk={handleSaveRoom}
        confirmLoading={savingRoom}
        okText="Lưu"
        cancelText="Hủy"
      >
        <Form form={roomForm} layout="vertical" className="mt-4">
          <Form.Item
            name="code"
            label="Mã phòng (không bắt buộc — tự sinh nếu để trống)"
            rules={[
              {
                pattern: /^[A-Za-z0-9_-]{2,30}$/,
                message: 'Mã phòng từ 2–30 ký tự, chỉ gồm chữ, số, dấu - hoặc _',
              },
            ]}
          >
            <Input disabled={Boolean(editingRoom)} placeholder="VD: STUDIO-A, POOL-25M" />
          </Form.Item>
          <Form.Item name="name" label="Tên phòng tập" rules={[{ required: true, message: 'Nhập tên phòng tập' }]}>
            <Input placeholder="VD: Phòng Pilates B (Tầng 3)" />
          </Form.Item>
          <Form.Item name="capacity" label="Sức chứa" rules={[{ required: true, message: 'Nhập sức chứa tối đa' }]}>
            <InputNumber className="w-full" min={1} max={200} />
          </Form.Item>
          <Form.Item name="description" label="Mô tả / Trang thiết bị">
            <Input.TextArea rows={2} placeholder="VD: Sàn gỗ chống trượt, thảm Yoga, gương toàn thân..." />
          </Form.Item>
          <Form.Item name="status" label="Trạng thái">
            <Select
              options={[
                { value: 'Active', label: 'Sẵn sàng hoạt động' },
                { value: 'Maintenance', label: 'Đang bảo trì' },
              ]}
            />
          </Form.Item>
          <Form.Item label="Ảnh phòng tập (hiển thị cho học viên khi đăng ký lớp)">
            <div className="space-y-3 rounded-xl border border-slate-200 bg-slate-50/70 p-3 dark:border-[#242938] dark:bg-[#141822]">
              <div className="flex flex-wrap items-center gap-3">
                <div className="relative h-20 w-32 shrink-0 overflow-hidden rounded-lg border border-slate-200 bg-white">
                  <img
                    src={roomImagePreview || resolveFacilityImage({ room: editingRoom, roomName: roomForm.getFieldValue('name') })}
                    alt="Xem trước phòng tập"
                    className="h-full w-full object-cover"
                  />
                </div>
                <div className="flex flex-1 flex-col gap-2">
                  <div className="flex flex-wrap items-center gap-2">
                    <Upload accept="image/*" showUploadList={false} beforeUpload={handleRoomImageUpload}>
                      <Button icon={<UploadIcon className="h-3.5 w-3.5" />}>
                        Tải ảnh từ máy
                      </Button>
                    </Upload>
                    {roomImagePreview && (
                      <Button size="small" danger type="text" onClick={() => setRoomImagePreview(null)}>
                        Dùng ảnh mặc định
                      </Button>
                    )}
                  </div>
                  <p className="text-[11px] text-slate-500">
                    {roomImagePreview
                      ? 'Đang dùng ảnh đã chọn / tải lên.'
                      : 'Chưa chọn ảnh riêng — sẽ tự lấy ảnh theo tên phòng hoặc bộ môn.'}
                  </p>
                </div>
              </div>
              <div>
                <p className="mb-1.5 flex items-center gap-1 text-[11px] font-semibold text-slate-600 dark:text-[#9CA3AF]">
                  <ImageIcon className="h-3 w-3" /> Hoặc chọn nhanh ảnh mẫu:
                </p>
                <div className="grid grid-cols-4 gap-1.5">
                  {PRESET_ROOM_IMAGES.map((item) => {
                    const selected = roomImagePreview === item.url;
                    return (
                      <button
                        key={item.url}
                        type="button"
                        onClick={() => setRoomImagePreview(item.url)}
                        className={`group relative overflow-hidden rounded-lg border text-left transition ${
                          selected
                            ? 'border-[#4F46E5] ring-2 ring-[#4F46E5]/30'
                            : 'border-slate-200 hover:border-slate-400'
                        }`}
                      >
                        <img src={item.url} alt={item.label} className="h-10 w-full object-cover" />
                        <span className="block truncate bg-white/95 px-1 py-0.5 text-[10px] font-medium text-slate-700">
                          {item.label}
                        </span>
                      </button>
                    );
                  })}
                </div>
              </div>
            </div>
          </Form.Item>
        </Form>
      </Modal>

      <Modal
        open={Boolean(previewRoomModal)}
        onCancel={() => setPreviewRoomModal(null)}
        footer={null}
        title={previewRoomModal?.name || 'Ảnh phòng tập'}
        width={680}
      >
        {previewRoomModal && (
          <div className="space-y-3">
            <img
              src={previewRoomModal.imageUrl}
              alt={previewRoomModal.name}
              className="max-h-[420px] w-full rounded-xl object-cover"
            />
            {previewRoomModal.description && (
              <p className="text-sm text-slate-600">{previewRoomModal.description}</p>
            )}
          </div>
        )}
      </Modal>
    </div>
  );
}
