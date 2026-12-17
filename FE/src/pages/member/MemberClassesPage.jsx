import { excludesGroupClasses } from '@/utils/membership';
import { useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  Alert,
  Avatar,
  Button,
  Card,
  Empty,
  Input,
  Modal,
  Pagination,
  Popconfirm,
  Progress,
  Select,
  Tag,
} from 'antd';
import { notify } from '@/utils/notify';
import { CalendarDays, CheckCircle2, Clock, Image as ImageIcon, MapPin, Search, UserCheck, Users, Wand2 } from 'lucide-react';
import dayjs from 'dayjs';
import WeeklyTimetable from '@/components/common/WeeklyTimetable';
import { allowsCourse, allowsSingle, registrationLabels } from '@/utils/registrationType';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { formatDate } from '@/utils/format';
import { resolveFacilityImage } from '@/utils/roomMedia';

export default function MemberClassesPage() {
  const { classes, sports, rooms, users, bookings, bookClass, bookCourse, cancelBooking, getMemberMembership } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  const [keyword, setKeyword] = useState('');
  const [sportFilter, setSportFilter] = useState('ALL');
  const [availabilityFilter, setAvailabilityFilter] = useState('ALL');
  const [page, setPage] = useState(1);
  const [bookingCourseId, setBookingCourseId] = useState(null);
  const [scheduleClass, setScheduleClass] = useState(null);
  const [coachModal, setCoachModal] = useState(null);
  const [roomPreview, setRoomPreview] = useState(null);

  // Lấy thông tin mới nhất của member từ store
  const currentMember = useMemo(
    () => users.find((u) => u.id === user?.id) || user,
    [users, user]
  );

  const membership = getMemberMembership(currentMember);
  const activeRecord = membership.selected;
  const isSuspended = membership.status === 'Suspended';
  const isCancelled = membership.status === 'Cancelled';
  const isExpired =
    membership.status === 'Expired' ||
    (membership.status !== 'Active' &&
      !isSuspended &&
      !isCancelled &&
      Boolean(currentMember?.membershipExpiry) &&
      dayjs(currentMember.membershipExpiry).isBefore(dayjs(), 'day'));
  const activePlanName =
    activeRecord?.planNameAtPurchase ||
    activeRecord?.planName ||
    currentMember?.membershipPackage ||
    null;
  const activeExpiry = activeRecord?.endAt || currentMember?.membershipExpiry || null;

  const myBookedClassIds = useMemo(
    () =>
      bookings
        .filter((b) => b.memberId === currentMember?.id && b.status === 'Confirmed')
        .map((b) => b.classId),
    [bookings, currentMember]
  );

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

  const gymOnly = excludesGroupClasses(membership.selected);
  const hasActivePackage =
    membership.status === 'Active' ||
    (membership.status === 'Loading' && Boolean(currentMember?.membershipPackage) && !isExpired);

  const handleBook = async (classId) => {
    if (!hasActivePackage) {
      notify.error(
        isSuspended
          ? 'Gói thành viên của bạn đang bị tạm ngưng. Vui lòng liên hệ lễ tân để khôi phục trước khi đặt lớp!'
          : isCancelled
            ? 'Gói thành viên của bạn đã bị hủy. Vui lòng đăng ký gói mới trước khi đặt lớp!'
            : isExpired
              ? 'Gói thành viên của bạn đã hết hạn. Vui lòng gia hạn gói trước khi đăng ký lớp!'
              : 'Bạn chưa đăng ký gói thành viên nào. Vui lòng đăng ký gói tập trước khi đặt lớp!'
      );
      return;
    }
    const res = await bookClass(currentMember.id, classId);
    if (res?.ok) notify.success(res.message);
    else notify.error(res?.message || 'Đăng ký lớp thất bại.');
  };

  const handleBookCourse = async (classId) => {
    if (bookingCourseId) return;
    setBookingCourseId(classId);
    try {
      const { createdCount, alreadyBookedCount } = await bookCourse(classId);
      notify.success(createdCount
        ? 'Đăng ký thành công ' + createdCount + ' buổi mới. Đã đặt tổng cộng ' + (createdCount + alreadyBookedCount) + ' buổi sắp tới.'
        : 'Bạn đã đăng ký tất cả các buổi sắp tới của lớp này.');
    } catch (err) {
      const messages = {
        MEMBERSHIP_EXPIRED: 'Gói tập cần còn hiệu lực đến buổi cuối của khóa.',
        MEMBERSHIP_INSUFFICIENT_CREDIT: 'Gói tập không đủ lượt để đăng ký cả khóa.',
        CLASS_SESSION_FULL: 'Có buổi đã đủ chỗ. Không có buổi mới nào được đặt.',
        BOOKING_TIME_CONFLICT: 'Có buổi trùng lịch. Không có buổi mới nào được đặt.',
        CONCURRENCY_CONFLICT: 'Lịch vừa thay đổi. Vui lòng tải lại và thử lại.',
      };
      notify.error(messages[err.code] || err.message || 'Không thể đăng ký cả khóa.');
    } finally {
      setBookingCourseId(null);
    }
  };

  const courseButton = (cls) => {
    if (!cls?.classId || !allowsCourse(cls)) return null;
    const upcoming = classes.filter((c) => c.classId === cls.classId && !c.isPast &&
      c.status !== 'Closed' && c.sessionStatus !== 'Cancelled');
    const remaining = upcoming.filter((c) => !myBookedClassIds.includes(c.id)).length;
    if ((upcoming.length < 2 && allowsSingle(cls)) || !remaining) return null;
    return (
      <Popconfirm
        title={'Đăng ký cả khóa ' + cls.name + '?'}
        description={'Đặt tất cả các buổi sắp tới chưa đăng ký (hiện có ' + remaining + ' buổi). Nếu một buổi không đủ điều kiện, các buổi đã đặt trước đó vẫn được giữ.'}
        onConfirm={() => handleBookCourse(cls.classId)}
        okText="Đăng ký cả khóa"
        cancelText="Quay lại"
        overlayStyle={{ maxWidth: 360 }}
      >
        <Button block type={allowsSingle(cls) ? 'default' : 'primary'} className="mt-2" size="large" disabled={gymOnly || !hasActivePackage || Boolean(bookingCourseId)}
          loading={bookingCourseId === cls.classId}>
          Đăng ký cả khóa · {remaining} buổi mới
        </Button>
      </Popconfirm>
    );
  };

  const handleCancel = async (classId) => {
    const res = await cancelBooking(currentMember.id, classId);
    if (res?.ok) notify.info(res.message);
    else notify.error(res?.message || 'Hủy đăng ký lớp thất bại.');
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
        extra={
          <Button
            type="primary"
            size="large"
            icon={<Wand2 className="h-4 w-4" />}
            onClick={() => navigate('/member/auto-planner')}
          >
            AI Tự xếp lịch tuần
          </Button>
        }
      />

      {/* Membership Banner */}
      <Alert
        type={isExpired || isCancelled ? 'error' : isSuspended ? 'warning' : hasActivePackage ? 'success' : 'warning'}
        showIcon
        className="mb-5 rounded-2xl"
        action={
          !hasActivePackage ? (
            <Button type="primary" size="small" onClick={() => navigate('/member/packages')}>
              Xem gói thành viên
            </Button>
          ) : undefined
        }
        message={
          isSuspended
            ? `Gói "${activePlanName || 'Thành viên'}" đang tạm ngưng`
            : isCancelled
              ? 'Gói thành viên của bạn đã bị hủy'
              : isExpired
                ? 'Gói thành viên của bạn đã hết hạn!'
                : hasActivePackage && activePlanName
                  ? `Gói hiện tại: ${activePlanName} — Còn hiệu lực đến ${formatDate(activeExpiry)}`
                  : 'Bạn chưa đăng ký gói thành viên nào'
        }
        description={
          gymOnly ? 'Gói hiện tại chỉ cho phép tập gym. Hãy chọn gói có quyền học nhóm để đăng ký lớp.' : isSuspended
            ? 'Bạn tạm thời không thể đăng ký lớp mới khi gói đang tạm ngưng. Vui lòng liên hệ lễ tân để mở lại.'
            : isExpired || isCancelled
              ? 'Vui lòng gia hạn hoặc đăng ký gói mới tại mục Gói thành viên để tiếp tục đặt lớp.'
              : `Bạn đã đăng ký ${myBookedClassIds.length} buổi học. Hệ thống sẽ tự động kiểm tra trùng giờ khi bạn đăng ký lớp mới.`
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
        <>
          <div className="grid grid-cols-1 gap-5 md:grid-cols-2 xl:grid-cols-3">
            {filteredClasses
              .slice(
                (Math.min(page, Math.max(1, Math.ceil(filteredClasses.length / 6))) - 1) * 6,
                Math.min(page, Math.max(1, Math.ceil(filteredClasses.length / 6))) * 6
              )
              .map((cls) => {
            const isBooked = myBookedClassIds.includes(cls.id);
            const isFull = cls.enrolled >= cls.capacity || cls.status === 'Full';
            const pct = Math.round((cls.enrolled / (cls.capacity || 1)) * 100);
            const sport = sports.find((s) => s.id === cls.sportId);
            const roomObj = (rooms || []).find(
              (rm) => rm.id === cls.roomId || rm.roomId === cls.roomId || rm.name === cls.roomName
            );
            const roomImage = resolveFacilityImage({
              room: roomObj,
              roomName: cls.roomName,
              sportName: cls.sportName,
              className: cls.name,
            });

            return (
              <Card
                key={cls.id}
                className="relative flex flex-col justify-between overflow-hidden rounded-2xl border-slate-200/90 shadow-sm transition duration-200 hover:-translate-y-0.5 hover:shadow-md"
              >
                <div
                  className="absolute inset-x-0 top-0 z-10 h-1.5"
                  style={{ backgroundColor: sport?.color || '#f97316' }}
                />
                <div>
                  <button
                    type="button"
                    onClick={() =>
                      setRoomPreview({
                        name: cls.roomName || roomObj?.name || cls.sportName,
                        sportName: cls.sportName,
                        imageUrl: roomImage,
                        capacity: roomObj?.capacity || cls.capacity,
                        description: roomObj?.description || '',
                      })
                    }
                    className="group relative mb-3 block h-36 w-full cursor-pointer overflow-hidden rounded-xl border border-slate-200/80 bg-slate-100 text-left"
                    title="Bấm để phóng to ảnh phòng tập"
                  >
                    <img
                      src={roomImage}
                      alt={cls.roomName || cls.sportName}
                      className="h-full w-full object-cover transition duration-300 group-hover:scale-105"
                      loading="lazy"
                    />
                    <span className="absolute right-2 bottom-2 inline-flex items-center gap-1 rounded-full bg-slate-900/75 px-2.5 py-1 text-[11px] font-semibold text-white backdrop-blur-xs">
                      <ImageIcon className="h-3 w-3" /> Xem ảnh phòng
                    </span>
                  </button>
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
                  <Tag color="blue" className="mt-1">{registrationLabels[cls.registrationType ?? 'Both']}</Tag>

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

                  <Button block className="mt-3" onClick={() => setScheduleClass(cls)}>
                    Xem lịch cả lớp
                  </Button>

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
                    <Popconfirm
                      title="Hủy đăng ký buổi này?"
                      description="Chỗ của bạn sẽ được mở lại cho hội viên khác."
                      onConfirm={() => handleCancel(cls.id)}
                      okText="Xác nhận hủy"
                      cancelText="Giữ lại"
                      okButtonProps={{ danger: true }}
                    >
                      <Button danger block size="large" className="font-semibold">
                        Hủy đăng ký buổi này
                      </Button>
                    </Popconfirm>
                  ) : allowsSingle(cls) && (
                    <Button
                      type="primary"
                      block
                      size="large"
                      disabled={isFull || gymOnly || !hasActivePackage}
                      onClick={() => handleBook(cls.id)}
                      className="font-semibold"
                    >
                      {isFull
                        ? 'Lớp đã đầy'
                        : !hasActivePackage
                          ? membership.status === 'None'
                            ? 'Cần đăng ký gói thành viên'
                            : 'Cần gói tập đang hoạt động'
                          : gymOnly ? 'Gói không bao gồm lớp' : 'Đăng ký buổi này'}
                    </Button>
                  )}
                  {courseButton(cls)}
                </div>
              </Card>
            );
          })}
          </div>
          <Pagination
            simple
            current={Math.min(page, Math.max(1, Math.ceil(filteredClasses.length / 6)))}
            pageSize={6}
            total={filteredClasses.length}
            showSizeChanger={false}
            onChange={setPage}
          />
        </>
      )}

      <Modal
        open={Boolean(scheduleClass)}
        title={'Lịch học · ' + (scheduleClass?.name || '')}
        onCancel={() => setScheduleClass(null)}
        width={1150}
        footer={courseButton(scheduleClass)}
        destroyOnClose
      >
        {scheduleClass && (
          <WeeklyTimetable
            classes={classes.filter((c) => (c.classId ?? c.id) === (scheduleClass.classId ?? scheduleClass.id)
              && c.status !== 'Closed' && c.sessionStatus !== 'Cancelled')}
            sports={sports}
            bookedIds={myBookedClassIds}
            showEnrolledCount
          />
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

      <Modal
        open={Boolean(roomPreview)}
        onCancel={() => setRoomPreview(null)}
        footer={null}
        title={roomPreview ? `Không gian phòng tập — ${roomPreview.name}` : 'Ảnh phòng tập'}
        width={680}
      >
        {roomPreview && (
          <div className="space-y-3">
            <img
              src={roomPreview.imageUrl}
              alt={roomPreview.name}
              className="max-h-[420px] w-full rounded-xl object-cover"
            />
            <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl bg-slate-50 px-4 py-2.5 text-sm text-slate-700">
              <span><strong>Bộ môn:</strong> {roomPreview.sportName || '—'}</span>
              {roomPreview.capacity && <span><strong>Sức chứa:</strong> {roomPreview.capacity} học viên</span>}
            </div>
            {roomPreview.description && (
              <p className="text-sm text-slate-600">{roomPreview.description}</p>
            )}
          </div>
        )}
      </Modal>
    </div>
  );
}
