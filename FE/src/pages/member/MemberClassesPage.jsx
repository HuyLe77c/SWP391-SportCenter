import { useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  Alert,
  Avatar,
  Button,
  Card,
  Descriptions,
  Empty,
  Input,
  Modal,
  Progress,
  Select,
  Tag,
} from 'antd';
import { notify } from '@/utils/notify';
import {
  CalendarDays,
  CheckCircle2,
  Clock,
  Headphones,
  Info,
  MapPin,
  Search,
  Send,
  UserCheck,
  Users,
} from 'lucide-react';
import dayjs from 'dayjs';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { formatDate } from '@/utils/format';

export default function MemberClassesPage() {
  const { classes, sports, users, bookings, supportTickets, createSupportTicket } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  const [keyword, setKeyword] = useState('');
  const [sportFilter, setSportFilter] = useState('ALL');
  const [availabilityFilter, setAvailabilityFilter] = useState('ALL');
  const [coachModal, setCoachModal] = useState(null);
  const [detailClass, setDetailClass] = useState(null);
  const [registerNote, setRegisterNote] = useState('');
  const [submittingRegister, setSubmittingRegister] = useState(false);
  const [cancelTarget, setCancelTarget] = useState(null);
  const [cancelReason, setCancelReason] = useState('');
  const [submittingCancel, setSubmittingCancel] = useState(false);

  // Lấy thông tin mới nhất của member từ store
  const currentMember = useMemo(
    () => users.find((u) => u.id === user?.id) || user,
    [users, user]
  );

  const isExpired =
    currentMember?.membershipExpiry && dayjs(currentMember.membershipExpiry).isBefore(dayjs(), 'day');

  const myConfirmedBookings = useMemo(
    () => bookings.filter((b) => b.memberId === currentMember?.id && b.status === 'Confirmed'),
    [bookings, currentMember]
  );

  const myBookedClassIds = useMemo(
    () => myConfirmedBookings.map((b) => b.classId),
    [myConfirmedBookings]
  );

  const openMemberTickets = useMemo(
    () =>
      (supportTickets || []).filter(
        (t) =>
          (t.status === 'New' || t.status === 'In Progress') &&
          (!t.memberId || t.memberId === currentMember?.id || t.memberId === currentMember?.memberId)
      ),
    [supportTickets, currentMember]
  );

  const pendingRegisterSessionIds = useMemo(() => {
    const ids = new Set();
    openMemberTickets.forEach((t) => {
      if (t.relatedType === 'ClassSession' && t.relatedId) {
        ids.add(t.relatedId);
      }
    });
    return ids;
  }, [openMemberTickets]);

  const pendingCancelBookingIds = useMemo(() => {
    const ids = new Set();
    openMemberTickets.forEach((t) => {
      if (t.relatedType === 'Booking' && t.relatedId) {
        ids.add(t.relatedId);
      }
    });
    return ids;
  }, [openMemberTickets]);

  const filteredClasses = useMemo(() => {
    return classes.filter((c) => {
      if (sportFilter !== 'ALL' && c.sportId !== sportFilter) return false;
      if (availabilityFilter === 'AVAILABLE' && (c.enrolled >= c.capacity || c.status !== 'Open'))
        return false;
      if (availabilityFilter === 'BOOKED' && !myBookedClassIds.includes(c.id)) return false;
      if (keyword.trim()) {
        const q = keyword.trim().toLowerCase();
        const hit =
          c.name?.toLowerCase().includes(q) ||
          c.coachName?.toLowerCase().includes(q) ||
          c.sportName?.toLowerCase().includes(q);
        if (!hit) return false;
      }
      return true;
    });
  }, [classes, sportFilter, availabilityFilter, myBookedClassIds, keyword]);

  const hasActivePackage = Boolean(currentMember?.membershipPackage) && !isExpired;

  const openClassDetail = (cls) => {
    if (!hasActivePackage) {
      notify.error(
        isExpired
          ? 'Gói thành viên của bạn đã hết hạn. Vui lòng gia hạn gói trước khi đăng ký lớp!'
          : 'Bạn chưa đăng ký gói thành viên nào. Vui lòng đăng ký gói tập trước khi đặt lớp!'
      );
      return;
    }
    setRegisterNote('');
    setDetailClass(cls);
  };

  const handleSubmitRegisterRequest = async () => {
    if (!detailClass) return;
    setSubmittingRegister(true);
    try {
      const cleanNote = registerNote.trim();
      const res = await createSupportTicket(
        {
          memberId: currentMember?.memberId || currentMember?.id,
          memberName: currentMember?.fullName,
          category: 'Booking',
          title: `Yêu cầu đăng ký lớp: ${detailClass.name}`,
          description: `Hội viên ${currentMember?.fullName || ''} gửi yêu cầu đăng ký lớp "${detailClass.name}" (${detailClass.dayOfWeek}${detailClass.sessionDate ? ` · ${detailClass.sessionDate}` : ''}, ${detailClass.startTime}–${detailClass.endTime}, phòng ${detailClass.roomName}, HLV ${detailClass.coachName}).${cleanNote ? ` Ghi chú: ${cleanNote}` : ''}`,
          relatedType: detailClass.sessionId ? 'ClassSession' : undefined,
          relatedId: detailClass.sessionId || detailClass.id,
        },
        currentMember?.fullName
      );
      if (res?.ok) {
        notify.success(
          `Đã gửi yêu cầu đăng ký lớp "${detailClass.name}" tới Lễ tân. Lịch học sẽ hiển thị sau khi được duyệt!`
        );
        setDetailClass(null);
      } else {
        notify.error(res?.message || 'Gửi yêu cầu đăng ký lớp thất bại.');
      }
    } finally {
      setSubmittingRegister(false);
    }
  };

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
          memberId: currentMember?.memberId || currentMember?.id,
          memberName: currentMember?.fullName,
          category: 'Booking',
          title: `Yêu cầu hủy lớp: ${cls.name}`,
          description: `Hội viên ${currentMember?.fullName || ''} gửi yêu cầu hủy lớp "${cls.name}" (${cls.dayOfWeek}${cls.sessionDate ? ` · ${cls.sessionDate}` : ''}, ${cls.startTime}–${cls.endTime}, phòng ${cls.roomName}). Lý do hủy: ${reason}`,
          relatedType: bookingId ? 'Booking' : undefined,
          relatedId: bookingId || undefined,
        },
        currentMember?.fullName
      );
      if (res?.ok) {
        notify.success(
          `Đã gửi yêu cầu hủy lớp "${cls.name}" tới bộ phận Lễ tân để xem xét và xử lý.`
        );
        setCancelTarget(null);
      } else {
        notify.error(res?.message || 'Gửi yêu cầu hủy lớp thất bại.');
      }
    } finally {
      setSubmittingCancel(false);
    }
  };

  const openCoachInfo = (cls) => {
    if (!cls?.coachId && (!cls?.coachName || cls.coachName === 'Chưa phân công')) {
      notify.info('Lớp học này chưa được phân công huấn luyện viên.');
      return;
    }
    const coach = users.find(
      (u) =>
        (cls.coachId && (u.id === cls.coachId || u.coachId === cls.coachId || u.employeeId === cls.coachId)) ||
        (cls.coachName && u.fullName === cls.coachName)
    );
    const fallbackAvatar = (cls.coachName || 'HLV')
      .trim()
      .split(/\s+/)
      .slice(-2)
      .map((w) => w[0]?.toUpperCase() || '')
      .join('');
    setCoachModal(
      coach || {
        id: cls.coachId,
        fullName: cls.coachName || 'Huấn luyện viên',
        avatar: fallbackAvatar,
        specialty: cls.sportName ? `Huấn luyện viên ${cls.sportName}` : 'Huấn luyện viên chuyên nghiệp',
      }
    );
  };

  return (
    <div>
      <PageHeader
        title="Danh sách Lớp học & Đăng ký lớp"
        subtitle="Tìm kiếm lớp tập phù hợp, xem số chỗ trống và đăng ký hoặc hủy lịch trực tuyến"
      />

      {/* Membership Banner */}
      <Alert
        type={isExpired ? 'error' : currentMember?.membershipPackage ? 'success' : 'warning'}
        showIcon
        className="mb-5 rounded-2xl"
        action={
          !hasActivePackage ? (
            <Button type="primary" size="small" onClick={() => navigate('/member/packages')}>
              Đăng ký gói tập ngay
            </Button>
          ) : undefined
        }
        message={
          isExpired
            ? 'Gói thành viên của bạn đã hết hạn!'
            : currentMember?.membershipPackage
              ? `Gói hiện tại: ${currentMember.membershipPackage} — Còn hiệu lực đến ${formatDate(currentMember.membershipExpiry)}`
              : 'Bạn chưa đăng ký gói thành viên nào'
        }
        description={
          isExpired
            ? 'Vui lòng gia hạn gói tập tại mục Gói thành viên hoặc quầy lễ tân để tiếp tục đặt lớp.'
            : `Bạn đã đăng ký ${myBookedClassIds.length} lớp học trong tuần này. Hệ thống sẽ tự động kiểm tra trùng giờ khi bạn đăng ký lớp mới.`
        }
      />

      {/* Filter Bar */}
      <Card className="mb-6 rounded-2xl border-slate-200/80 shadow-sm">
        <div className="flex flex-col gap-3 md:flex-row md:items-center">
          <Input
            allowClear
            prefix={<Search className="h-4 w-4 text-slate-400" />}
            placeholder="Tìm theo tên lớp, bộ môn hoặc huấn luyện viên..."
            value={keyword}
            onChange={(e) => setKeyword(e.target.value)}
            className="flex-1"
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
          <Select
            value={availabilityFilter}
            onChange={setAvailabilityFilter}
            style={{ width: 190 }}
            options={[
              { value: 'ALL', label: 'Tất cả lớp học' },
              { value: 'AVAILABLE', label: 'Chỉ lớp còn chỗ' },
              { value: 'BOOKED', label: 'Lớp tôi đã đăng ký' },
            ]}
          />
        </div>
      </Card>

      {/* Class Grid */}
      {filteredClasses.length === 0 ? (
        <Card className="rounded-2xl py-12">
          <Empty
            description={
              classes.length === 0
                ? 'Hiện chưa có buổi học sắp diễn ra để đăng ký. Vui lòng quay lại sau hoặc liên hệ trung tâm.'
                : 'Không tìm thấy lớp học nào phù hợp bộ lọc'
            }
          />
        </Card>
      ) : (
        <div className="grid grid-cols-1 gap-5 md:grid-cols-2 xl:grid-cols-3">
          {filteredClasses.map((cls) => {
            const myBooking = myConfirmedBookings.find((b) => b.classId === cls.id);
            const isBooked = Boolean(myBooking);
            const isPendingRegister =
              !isBooked &&
              (pendingRegisterSessionIds.has(cls.sessionId || cls.id) ||
                openMemberTickets.some(
                  (t) => t.title === `Yêu cầu đăng ký lớp: ${cls.name}`
                ));
            const isPendingCancel =
              isBooked &&
              (pendingCancelBookingIds.has(myBooking?.bookingId || myBooking?.id) ||
                openMemberTickets.some(
                  (t) => t.title === `Yêu cầu hủy lớp: ${cls.name}`
                ));
            const isFull = cls.enrolled >= cls.capacity || cls.status === 'Full';
            const pct = Math.round((cls.enrolled / (cls.capacity || 1)) * 100);
            const sport = sports.find((s) => s.id === cls.sportId);

            return (
              <Card
                key={cls.id}
                className="flex flex-col justify-between rounded-2xl border-slate-200/90 shadow-sm transition hover:shadow-md"
              >
                <div>
                  <div className="mb-3 flex items-center justify-between gap-2">
                    <Tag
                      className="m-0 rounded-full border-0 px-3 py-0.5 font-semibold text-white"
                      style={{ backgroundColor: sport?.color || '#10b981' }}
                    >
                      {cls.sportName}
                    </Tag>
                    {isBooked ? (
                      <Tag color="green" className="m-0 flex items-center gap-1 font-semibold">
                        <CheckCircle2 className="h-3.5 w-3.5" /> Đã đăng ký
                      </Tag>
                    ) : isPendingRegister ? (
                      <Tag color="gold" className="m-0 flex items-center gap-1 font-semibold">
                        <Clock className="h-3.5 w-3.5" /> Chờ lễ tân duyệt
                      </Tag>
                    ) : isFull ? (
                      <Tag color="red" className="m-0 font-semibold">
                        Hết chỗ
                      </Tag>
                    ) : (
                      <Tag color="blue" className="m-0">
                        Còn {cls.capacity - cls.enrolled} chỗ
                      </Tag>
                    )}
                  </div>

                  <h3 className="text-lg font-bold text-slate-900">{cls.name}</h3>

                  <div className="mt-4 space-y-2 text-sm text-slate-600">
                    <div className="flex items-center gap-2">
                      <CalendarDays className="h-4 w-4 shrink-0 text-emerald-500" />
                      <span className="font-medium text-slate-800">
                        {cls.dayOfWeek}
                        {cls.sessionDate ? ` · ${cls.sessionDate}` : ''}
                      </span>
                    </div>
                    <div className="flex items-center gap-2">
                      <Clock className="h-4 w-4 shrink-0 text-sky-500" />
                      <span>
                        {cls.startTime} – {cls.endTime}
                      </span>
                    </div>
                    <div className="flex items-center gap-2">
                      <MapPin className="h-4 w-4 shrink-0 text-amber-500" />
                      <span>{cls.roomName}</span>
                    </div>
                    <div className="flex items-center justify-between pt-1">
                      <span className="flex items-center gap-2">
                        <UserCheck className="h-4 w-4 shrink-0 text-indigo-500" />
                        <span>HLV: <strong>{cls.coachName}</strong></span>
                      </span>
                      <Button type="link" size="small" className="px-0" onClick={() => openCoachInfo(cls)}>
                        Xem HLV
                      </Button>
                    </div>
                  </div>

                  <div className="mt-4 rounded-xl bg-slate-50 p-3">
                    <div className="mb-1 flex items-center justify-between text-xs text-slate-600">
                      <span className="flex items-center gap-1">
                        <Users className="h-3.5 w-3.5" /> Sĩ số hiện tại
                      </span>
                      <span className="font-bold text-slate-800">
                        {cls.enrolled} / {cls.capacity} học viên
                      </span>
                    </div>
                    <Progress
                      percent={pct}
                      size="small"
                      showInfo={false}
                      strokeColor={isFull ? '#ef4444' : '#10b981'}
                    />
                  </div>
                </div>

                <div className="mt-5">
                  {isBooked ? (
                    isPendingCancel ? (
                      <Button
                        block
                        size="large"
                        disabled
                        icon={<Clock className="h-4 w-4" />}
                        className="!border-amber-400 !bg-amber-50 !font-semibold !text-amber-700 !opacity-100"
                      >
                        Đang chờ lễ tân duyệt hủy lớp
                      </Button>
                    ) : (
                      <Button
                        danger
                        block
                        size="large"
                        icon={<Headphones className="h-4 w-4" />}
                        onClick={() => openCancelModal(cls)}
                        className="font-semibold"
                      >
                        Gửi yêu cầu hủy lớp
                      </Button>
                    )
                  ) : isPendingRegister ? (
                    <Button
                      block
                      size="large"
                      disabled
                      icon={<Clock className="h-4 w-4" />}
                      className="!border-amber-400 !bg-amber-50 !font-semibold !text-amber-700 !opacity-100"
                    >
                      Đang chờ lễ tân duyệt đăng ký
                    </Button>
                  ) : (
                    <Button
                      type="primary"
                      block
                      size="large"
                      disabled={isFull || isExpired}
                      onClick={() => openClassDetail(cls)}
                      className={
                        isFull || isExpired
                          ? 'font-semibold'
                          : '!border-0 !bg-gradient-to-r !from-[#0F766E] !to-[#0D9488] !font-bold !text-white hover:!from-[#115E59] hover:!to-[#0F766E]'
                      }
                    >
                      {isFull ? 'Lớp đã đầy' : 'Xem chi tiết & Đăng ký lớp'}
                    </Button>
                  )}
                </div>
              </Card>
            );
          })}
        </div>
      )}

      {/* Modal Chi tiết lớp học & Xác nhận gửi yêu cầu đăng ký */}
      <Modal
        open={Boolean(detailClass)}
        onCancel={() => !submittingRegister && setDetailClass(null)}
        width={580}
        title={
          <div className="flex items-center gap-2">
            <Info className="h-5 w-5 text-[#0F766E]" />
            <span className="font-bold">Chi tiết lớp học & Xác nhận đăng ký</span>
          </div>
        }
        footer={[
          <Button key="cancel" disabled={submittingRegister} onClick={() => setDetailClass(null)}>
            Đóng
          </Button>,
          <Button
            key="confirm"
            type="primary"
            loading={submittingRegister}
            icon={<Send className="h-4 w-4" />}
            onClick={handleSubmitRegisterRequest}
            className="!border-0 !bg-gradient-to-r !from-[#0F766E] !to-[#0D9488] !font-bold !text-white hover:!from-[#115E59] hover:!to-[#0F766E]"
          >
            Xác nhận gửi yêu cầu đăng ký
          </Button>,
        ]}
      >
        {detailClass && (
          <div className="space-y-4 pt-2">
            <div className="rounded-xl border border-emerald-200 bg-emerald-50/50 p-4">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h3 className="text-lg font-extrabold text-slate-900">{detailClass.name}</h3>
                <Tag color="cyan" className="m-0 font-semibold">
                  {detailClass.sportName}
                </Tag>
              </div>
              {detailClass.raw?.notes && (
                <p className="mt-1.5 text-xs text-slate-600">{detailClass.raw.notes}</p>
              )}
            </div>

            <Descriptions bordered size="small" column={1}>
              <Descriptions.Item label="Lịch học">
                <strong>
                  {detailClass.dayOfWeek}
                  {detailClass.sessionDate ? ` · ${detailClass.sessionDate}` : ''}
                </strong>
              </Descriptions.Item>
              <Descriptions.Item label="Khung giờ">
                {detailClass.startTime} – {detailClass.endTime}
              </Descriptions.Item>
              <Descriptions.Item label="Phòng / Khu vực tập">
                {detailClass.roomName}
              </Descriptions.Item>
              <Descriptions.Item label="Huấn luyện viên phụ trách">
                <strong>{detailClass.coachName}</strong>
              </Descriptions.Item>
              <Descriptions.Item label="Sĩ số lớp">
                {detailClass.enrolled} / {detailClass.capacity} học viên (còn{' '}
                <strong>{Math.max(0, detailClass.capacity - detailClass.enrolled)}</strong> chỗ trống)
              </Descriptions.Item>
            </Descriptions>

            <div>
              <label className="mb-1.5 block text-xs font-semibold text-slate-700">
                Ghi chú gửi Lễ tân (không bắt buộc)
              </label>
              <Input.TextArea
                rows={2}
                value={registerNote}
                onChange={(e) => setRegisterNote(e.target.value)}
                placeholder="VD: Mình muốn tập thử buổi sáng, nhờ lễ tân duyệt sớm giúp..."
              />
            </div>

            <Alert
              type="info"
              showIcon
              message="Yêu cầu sẽ được gửi tới Lễ tân duyệt"
              description="Sau khi Lễ tân (hoặc Quản lý) duyệt yêu cầu đăng ký, lớp học sẽ tự động xuất hiện trong mục Lịch tập cá nhân của bạn."
            />
          </div>
        )}
      </Modal>

      {/* Modal Gửi yêu cầu hủy lớp (Hỗ trợ) */}
      <Modal
        open={Boolean(cancelTarget)}
        onCancel={() => !submittingCancel && setCancelTarget(null)}
        width={520}
        title={
          <div className="flex items-center gap-2">
            <Headphones className="h-5 w-5 text-red-500" />
            <span className="font-bold">Gửi yêu cầu hủy lớp tới Lễ tân</span>
          </div>
        }
        footer={[
          <Button key="back" disabled={submittingCancel} onClick={() => setCancelTarget(null)}>
            Giữ lại lớp
          </Button>,
          <Button
            key="submit"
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
              message="Hủy lớp cần qua bước xác nhận hỗ trợ"
              description={`Bạn đang yêu cầu hủy lớp "${cancelTarget.cls.name}" (${cancelTarget.cls.dayOfWeek}${cancelTarget.cls.sessionDate ? ` · ${cancelTarget.cls.sessionDate}` : ''}, ${cancelTarget.cls.startTime}–${cancelTarget.cls.endTime}). Lễ tân sẽ tiếp nhận và xử lý hủy chỗ cho bạn.`}
            />
            <div>
              <label className="mb-1.5 block text-xs font-semibold text-slate-700">
                Lý do muốn hủy lớp <span className="text-red-500">*</span>
              </label>
              <Input.TextArea
                rows={3}
                value={cancelReason}
                onChange={(e) => setCancelReason(e.target.value)}
                placeholder="VD: Có lịch công tác đột xuất / Bị chấn thương nhẹ nên không tham gia được..."
              />
            </div>
          </div>
        )}
      </Modal>

      {/* Modal Thông tin Huấn luyện viên */}
      <Modal
        open={Boolean(coachModal)}
        onCancel={() => setCoachModal(null)}
        footer={[
          <Button key="close" type="primary" onClick={() => setCoachModal(null)}>
            Đóng
          </Button>,
        ]}
        title="Thông tin Huấn luyện viên"
      >
        {coachModal && (
          <div className="space-y-4 pt-2">
            <div className="flex items-center gap-4">
              <Avatar size={60} style={{ backgroundColor: '#10b981' }}>
                {coachModal.avatar}
              </Avatar>
              <div>
                <h3 className="text-lg font-bold text-slate-900">{coachModal.fullName}</h3>
                <Tag color="green" className="mt-1">
                  {coachModal.specialty || 'Huấn luyện viên chuyên nghiệp'}
                </Tag>
              </div>
            </div>
            <div className="rounded-xl bg-slate-50 p-4 text-sm text-slate-700 space-y-1.5">
              {coachModal.yearsOfExperience != null && (
                <p><strong>Kinh nghiệm:</strong> {coachModal.yearsOfExperience} năm giảng dạy</p>
              )}
              {coachModal.certification && (
                <p><strong>Chứng chỉ:</strong> {coachModal.certification}</p>
              )}
              {coachModal.biography && (
                <p><strong>Giới thiệu:</strong> {coachModal.biography}</p>
              )}
              {coachModal.email && (
                <p><strong>Email liên hệ:</strong> {coachModal.email}</p>
              )}
              {coachModal.phone && (
                <p><strong>Số điện thoại:</strong> {coachModal.phone}</p>
              )}
              <p>
                <strong>Số lớp đang phụ trách:</strong>{' '}
                {classes.filter((c) => c.coachId === coachModal.id || c.coachName === coachModal.fullName).length} lớp sắp diễn ra tại trung tâm
              </p>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
