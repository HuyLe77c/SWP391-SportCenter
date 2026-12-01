import { useMemo, useState } from 'react';
import {
  Button,
  Card,
  Checkbox,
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
} from 'antd';
import {
  Building2,
  CalendarDays,
  Clock,
  Dumbbell,
  LayoutGrid,
  Pencil,
  Plus,
  Search,
  Trash2,
  UserCheck,
} from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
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
  const { classes, sports, rooms, users, saveClass, deleteClass, saveSport, deleteSport, saveRoom } =
    useData();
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
  const [classForm] = Form.useForm();

  // Sport Modal
  const [sportModalOpen, setSportModalOpen] = useState(false);
  const [editingSport, setEditingSport] = useState(null);
  const [sportForm] = Form.useForm();

  // Room Modal
  const [roomModalOpen, setRoomModalOpen] = useState(false);
  const [editingRoom, setEditingRoom] = useState(null);
  const [roomForm] = Form.useForm();

  const filteredClasses = useMemo(() => {
    return classes.filter((c) => {
      if (sportFilter !== 'ALL' && c.sportId !== sportFilter) return false;
      if (keyword.trim()) {
        const q = keyword.trim().toLowerCase();
        const hit =
          c.name?.toLowerCase().includes(q) ||
          c.coachName?.toLowerCase().includes(q) ||
          c.roomName?.toLowerCase().includes(q);
        if (!hit) return false;
      }
      return true;
    });
  }, [classes, sportFilter, keyword]);

  const timetableByDay = useMemo(() => {
    const map = {};
    WEEK_DAYS.forEach((d) => {
      map[d.value] = [];
    });
    const list = classes
      .filter((c) => {
        if (timetableRoom !== 'ALL' && c.roomId !== timetableRoom) return false;
        if (timetableCoach !== 'ALL' && c.coachId !== timetableCoach) return false;
        return true;
      })
      .sort((a, b) => a.startTime.localeCompare(b.startTime));

    list.forEach((cls) => {
      parseDayArray(cls.dayOfWeek).forEach((dKey) => {
        if (map[dKey]) map[dKey].push(cls);
      });
    });
    return map;
  }, [classes, timetableRoom, timetableCoach]);

  // Class handlers
  const openCreateClass = () => {
    setEditingClass(null);
    classForm.resetFields();
    classForm.setFieldsValue({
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
    classForm.setFieldsValue({
      ...record,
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

      const res = saveClass(payload, actorName);
      if (!res.ok) {
        notify.error(res.message);
        return;
      }
      notify.success(editingClass ? 'Đã cập nhật lớp học & phân công HLV!' : 'Đã tạo lớp học mới!');
      setClassModalOpen(false);
    } catch {
      // form validation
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
      saveSport(editingSport ? { ...editingSport, ...values } : values, actorName);
      notify.success(editingSport ? 'Đã cập nhật bộ môn!' : 'Đã thêm bộ môn mới!');
      setSportModalOpen(false);
    } catch {
      // validation
    }
  };

  // Room handlers
  const openRoomModal = (room = null) => {
    setEditingRoom(room);
    roomForm.resetFields();
    roomForm.setFieldsValue(room || { capacity: 20, status: 'Active' });
    setRoomModalOpen(true);
  };

  const handleSaveRoom = async () => {
    try {
      const values = await roomForm.validateFields();
      saveRoom(editingRoom ? { ...editingRoom, ...values } : values, actorName);
      notify.success(editingRoom ? 'Đã cập nhật phòng tập!' : 'Đã thêm phòng tập mới!');
      setRoomModalOpen(false);
    } catch {
      // validation
    }
  };

  const classColumns = [
    {
      title: 'Lớp học & Bộ môn',
      dataIndex: 'name',
      key: 'name',
      render: (name, r) => (
        <div>
          <p className="font-semibold text-slate-900">{name}</p>
          <Tag color="cyan" className="mt-1 text-xs">
            {r.sportName}
          </Tag>
        </div>
      ),
    },
    {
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
    },
    {
      title: 'Lịch học',
      key: 'schedule',
      width: 145,
      render: (_, r) => (
        <div>
          <p className="text-sm font-medium text-slate-800">{r.dayOfWeek}</p>
          <p className="text-xs text-slate-500">
            {r.startTime} – {r.endTime}
          </p>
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
      render: (s) => (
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
      render: (_, r) => (
        <Space size="small">
          <Tooltip title="Chỉnh sửa thông tin lớp học & phân công HLV">
            <Button size="small" icon={<Pencil className="h-3.5 w-3.5" />} onClick={() => openEditClass(r)}>
              Chỉnh sửa
            </Button>
          </Tooltip>
          <Popconfirm
            title="Xóa lớp học này?"
            description="Lịch đặt của học viên thuộc lớp này cũng sẽ bị hủy."
            onConfirm={() => {
              deleteClass(r.id, actorName);
              notify.success(`Đã xóa lớp "${r.name}"`);
            }}
            okText="Xóa"
            cancelText="Hủy"
          >
            <Tooltip title="Xóa lớp học">
              <Button size="small" danger icon={<Trash2 className="h-3.5 w-3.5" />} />
            </Tooltip>
          </Popconfirm>
        </Space>
      ),
    },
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
            onConfirm={() => {
              deleteSport(r.id, actorName);
              notify.success(`Đã xóa bộ môn "${r.name}"`);
            }}
          >
            <Button size="small" danger icon={<Trash2 className="h-3.5 w-3.5" />} />
          </Popconfirm>
        </Space>
      ),
    },
  ];

  const roomColumns = [
    { title: 'Tên phòng tập / Khu vực', dataIndex: 'name', key: 'name', render: (v) => <strong>{v}</strong> },
    { title: 'Sức chứa tối đa', dataIndex: 'capacity', key: 'capacity', render: (v) => `${v} người` },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      key: 'status',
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
      width: 140,
      render: (_, r) => (
        <Button size="small" icon={<Pencil className="h-3.5 w-3.5" />} onClick={() => openRoomModal(r)}>
          Cập nhật
        </Button>
      ),
    },
  ];

  const tabs = [
    {
      key: 'classes',
      label: (
        <span className="flex items-center gap-2">
          <CalendarDays className="h-4 w-4" /> Lớp học & Phân công HLV ({classes.length})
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
            pagination={{ pageSize: 8 }}
            scroll={{ x: 'max-content' }}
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

          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-7">
            {WEEK_DAYS.map((day) => {
              const items = timetableByDay[day.value] || [];
              return (
                <div
                  key={day.value}
                  className="flex min-h-[240px] flex-col rounded-xl border border-slate-200/80 bg-slate-50/70 p-2.5"
                >
                  <div className="mb-2.5 flex items-center justify-between border-b border-slate-200 pb-1.5">
                    <span className="text-xs font-bold uppercase tracking-wide text-slate-700">
                      {day.label}
                    </span>
                    <Tag className="m-0 text-[11px]" color={items.length > 0 ? 'green' : 'default'}>
                      {items.length} lớp
                    </Tag>
                  </div>
                  <div className="flex-1 space-y-2">
                    {items.length === 0 ? (
                      <p className="py-8 text-center text-xs text-slate-400">Trống lịch</p>
                    ) : (
                      items.map((cls) => {
                        const sport = sports.find((s) => s.id === cls.sportId);
                        return (
                          <button
                            key={`${day.value}-${cls.id}`}
                            type="button"
                            onClick={() => openEditClass(cls)}
                            className="w-full rounded-xl border-l-4 bg-white p-2.5 text-left shadow-sm transition hover:shadow-md"
                            style={{ borderLeftColor: sport?.color || '#10b981' }}
                          >
                            <p className="text-xs font-bold text-slate-900 leading-snug">{cls.name}</p>
                            <p className="mt-1 flex items-center gap-1 text-[11px] font-semibold text-emerald-600">
                              <Clock className="h-3 w-3 shrink-0" /> {cls.startTime}–{cls.endTime}
                            </p>
                            <p className="mt-0.5 truncate text-[11px] text-slate-500">{cls.roomName}</p>
                            <p className="mt-0.5 truncate text-[11px] font-medium text-indigo-600">
                              HLV: {cls.coachName}
                            </p>
                          </button>
                        );
                      })
                    )}
                  </div>
                </div>
              );
            })}
          </div>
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
          <Table rowKey="id" columns={sportColumns} dataSource={sports} pagination={false} />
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
          <Table rowKey="id" columns={roomColumns} dataSource={rooms} pagination={false} />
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
        onCancel={() => setClassModalOpen(false)}
        onOk={handleSaveClass}
        okText="Lưu lớp học"
        cancelText="Hủy"
        width={620}
      >
        <Form form={classForm} layout="vertical" className="mt-4">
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
            name="days"
            label="Ngày học trong tuần"
            rules={[{ required: true, message: 'Chọn ít nhất 1 ngày trong tuần' }]}
          >
            <Checkbox.Group options={WEEK_DAYS} />
          </Form.Item>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <Form.Item
              name="startTime"
              label="Giờ bắt đầu (HH:mm)"
              rules={[{ required: true, pattern: /^\d{2}:\d{2}$/, message: 'Định dạng HH:mm' }]}
            >
              <Input placeholder="07:00" />
            </Form.Item>

            <Form.Item
              name="endTime"
              label="Giờ kết thúc (HH:mm)"
              rules={[{ required: true, pattern: /^\d{2}:\d{2}$/, message: 'Định dạng HH:mm' }]}
            >
              <Input placeholder="08:00" />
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
        </Form>
      </Modal>

      {/* Modal Bộ môn */}
      <Modal
        open={sportModalOpen}
        title={editingSport ? 'Cập nhật bộ môn' : 'Thêm bộ môn mới'}
        onCancel={() => setSportModalOpen(false)}
        onOk={handleSaveSport}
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
        title={editingRoom ? 'Cập nhật phòng tập' : 'Thêm phòng tập mới'}
        onCancel={() => setRoomModalOpen(false)}
        onOk={handleSaveRoom}
        okText="Lưu"
        cancelText="Hủy"
      >
        <Form form={roomForm} layout="vertical" className="mt-4">
          <Form.Item name="name" label="Tên phòng tập" rules={[{ required: true, message: 'Nhập tên phòng tập' }]}>
            <Input placeholder="VD: Phòng Pilates B (Tầng 3)" />
          </Form.Item>
          <Form.Item name="capacity" label="Sức chứa" rules={[{ required: true }]}>
            <InputNumber className="w-full" min={1} max={200} />
          </Form.Item>
          <Form.Item name="status" label="Trạng thái">
            <Select
              options={[
                { value: 'Active', label: 'Sẵn sàng hoạt động' },
                { value: 'Maintenance', label: 'Đang bảo trì' },
              ]}
            />
          </Form.Item>
        </Form>
      </Modal>
    </div>
  );
}
