import { useEffect, useMemo, useRef, useState } from 'react';
import { Alert, Button, Card, Checkbox, Empty, Input, Modal, Pagination, Progress, Select, Spin, Tag } from 'antd';
import {
  CalendarCheck,
  Clock,
  MapPin,
  Plus,
  RotateCcw,
  Search,
  Trash2,
  UserCheck,
} from 'lucide-react';
import dayjs from 'dayjs';
import { classesApi } from '@/api';
import { allowsSingle } from '@/utils/registrationType';
import { ENV } from '@/config/env';
import DateRangeFilter from '@/components/common/DateRangeFilter';
import { filterFrontDeskSchedule, summarizeCourses } from '@/utils/frontDeskSchedule';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { ROLES } from '@/constants/roles';
import { formatDate } from '@/utils/format';
import { useMemberEntitlement } from '@/hooks/useMemberEntitlement';
import { membershipLabels, membershipName } from '@/utils/membership';
import { translateEntitlementReason } from '@/utils/viTranslator';
import { notify } from '@/utils/notify';

const PAGE_SIZE = 8;
const DEFAULT_FILTERS = { keyword: '', sort: 'upcoming', availability: 'all', hideBooked: false };
const sessionLabels = {
  Scheduled: 'Chưa mở đăng ký',
  Open: 'Đang mở đăng ký',
  Full: 'Đã đủ sĩ số',
  InProgress: 'Đang diễn ra',
  Completed: 'Đã hoàn thành',
  Cancelled: 'Đã hủy',
};
const sessionColors = { Open: 'green', Full: 'red', Cancelled: 'red', InProgress: 'blue' };

export default function ReceptionistBookingPage() {
  const { users, classes, sports, bookings, bookClass, bookCourse, cancelBookingById, getMemberMembership, membershipSnapshot } = useData();

  const members = useMemo(
    () => users.filter((u) => u.role === ROLES.MEMBER && u.status === 'Active')
      .map((member) => ({ ...member, membership: getMemberMembership(member) })),
    [users, getMemberMembership],
  );

  const [selectedMemberId, setSelectedMemberId] = useState(null);
  const [filters, setFilters] = useState(DEFAULT_FILTERS);
  const [bookingPage, setBookingPage] = useState(1);
  const [page, setPage] = useState(1);
  const [revision, setRevision] = useState(0);
  const [memberBookings, setMemberBookings] = useState(null);
  const [availabilityResult, setAvailabilityResult] = useState(null);
  const [cancelTarget, setCancelTarget] = useState(null);
  const [courseTarget, setCourseTarget] = useState(null);
  const [pending, setPending] = useState(null);
  const busy = useRef(false);

  const selectedMember = useMemo(
    () => members.find((m) => m.id === selectedMemberId) || null,
    [members, selectedMemberId]
  );

  const entitlement = useMemberEntitlement(selectedMember?.memberId, 'GroupClass', membershipSnapshot);

  const memberId = selectedMember?.memberId;
  useEffect(() => {
    if (ENV.USE_MOCK || !memberId) return;
    const controller = new AbortController();
    classesApi.getMemberBookings(memberId, controller.signal).then(
      (rows) => {
        if (!controller.signal.aborted) setMemberBookings({ memberId, revision, rows });
      },
      (error) => {
        if (!controller.signal.aborted) setMemberBookings({ memberId, revision, error: error.message });
      },
    );
    return () => controller.abort();
  }, [memberId, revision]);

  const currentBookings = memberBookings?.memberId === memberId && memberBookings?.revision === revision
    ? memberBookings
    : null;
  const bookingRows = useMemo(() => ENV.USE_MOCK
    ? bookings.filter((booking) => booking.memberId === selectedMember?.id && booking.status === 'Confirmed')
        .map((booking) => {
          const session = classes.find((item) => item.id === booking.classId);
          return { ...booking, bookingId: booking.id, sessionId: booking.classId,
            className: session?.name, startAt: session?.startTime, endAt: session?.endTime,
            location: session?.roomName };
        })
    : currentBookings?.rows || [], [bookings, selectedMember?.id, classes, currentBookings]);
  const bookingsLoading = !ENV.USE_MOCK && Boolean(memberId) && !currentBookings;

  const sessions = useMemo(() => classes.filter((c) => ENV.USE_MOCK || c.sessionId), [classes]);
  const coaches = useMemo(() => [...new Map(sessions.filter((c) => c.coachId != null)
    .map((c) => [c.coachId, { value: c.coachId, label: c.coachName }])).values()]
    .sort((a, b) => a.label.localeCompare(b.label, 'vi')), [sessions]);

  const changeFilters = (patch) => {
    setFilters((prev) => ({ ...prev, ...patch }));
    setPage(1);
    setBookingPage(1);
  };
  const { classes: filteredClasses, bookings: filteredBookings, bookedIds } =
    useMemo(() => filterFrontDeskSchedule(sessions, bookingRows, filters), [sessions, bookingRows, filters]);
  const courses = useMemo(() => summarizeCourses(sessions, bookedIds), [sessions, bookedIds]);
  const targetId = ENV.USE_MOCK ? selectedMember?.id : memberId;
  const canBookCourse = Boolean(targetId && !bookingsLoading && !currentBookings?.error &&
    (ENV.USE_MOCK || entitlement.data?.allowed === true));
  const currentBookingPage = Math.min(bookingPage, Math.max(1, Math.ceil(filteredBookings.length / PAGE_SIZE)));
  const visibleBookings = filteredBookings.slice((currentBookingPage - 1) * PAGE_SIZE, currentBookingPage * PAGE_SIZE);
  const visiblePage = Math.min(page, Math.max(1, Math.ceil(filteredClasses.length / PAGE_SIZE)));
  const visibleClasses = filteredClasses.slice((visiblePage - 1) * PAGE_SIZE, visiblePage * PAGE_SIZE);
  const sessionKey = visibleClasses.map((session) => session.sessionId).join(',');
  useEffect(() => {
    if (ENV.USE_MOCK || !sessionKey) return;
    const controller = new AbortController();
    Promise.all(sessionKey.split(',').map(async (sessionId) => {
      try {
        const data = await classesApi.getAvailability(sessionId, controller.signal);
        if (data?.sessionId !== sessionId || typeof data.isBookable !== 'boolean' ||
            ![data.remainingSeats, data.capacity, data.confirmedCount].every(Number.isInteger)) {
          throw new Error('Thông tin khả dụng của buổi học không hợp lệ.');
        }
        return [sessionId, { data }];
      } catch (error) {
        return [sessionId, { error: error.message }];
      }
    })).then((entries) => {
      if (!controller.signal.aborted) {
        setAvailabilityResult({ sessionKey, revision, entries: new Map(entries) });
      }
    });
    return () => controller.abort();
  }, [sessionKey, revision]);

  const availability = availabilityResult?.sessionKey === sessionKey &&
    availabilityResult?.revision === revision ? availabilityResult.entries : null;

  const getBookingBlockReason = (session, status, data, remaining) => {
    if (!selectedMember) return 'Vui lòng chọn hội viên trước khi đặt lớp.';
    if (selectedMember.status !== 'Active') {
      return `Hội viên "${selectedMember.fullName}" đang bị khóa, không thể đặt lớp.`;
    }
    if (!ENV.USE_MOCK && entitlement.loading) {
      return 'Đang kiểm tra trạng thái gói thành viên, vui lòng thử lại sau giây lát.';
    }
    if (!ENV.USE_MOCK && entitlement.error) {
      return `Không kiểm tra được quyền gói tập: ${entitlement.error}`;
    }
    if (!ENV.USE_MOCK && entitlement.data?.allowed !== true) {
      return `Hội viên "${selectedMember.fullName}" chưa đăng ký gói thành viên hợp lệ hoặc gói đã hết hạn. Vui lòng đăng ký/gia hạn gói trước!`;
    }
    if (status === 'Cancelled') return 'Buổi học này đã bị hủy, không thể đặt lớp.';
    if (status === 'Completed' || status === 'InProgress') {
      return 'Buổi học này đang diễn ra hoặc đã kết thúc, không thể đăng ký.';
    }
    if (!ENV.USE_MOCK && session.classStatus && session.classStatus !== 'Published') {
      return 'Lớp học này chưa được phát hành (Published), chưa mở đăng ký.';
    }
    const startAt = data?.startAt || session.raw?.startAt;
    if (!ENV.USE_MOCK && startAt && dayjs(startAt).isBefore(dayjs())) {
      return `Buổi học này đã qua thời gian bắt đầu (${dayjs(startAt).format('DD/MM/YYYY HH:mm')}), không thể đặt lớp.`;
    }
    if (remaining !== undefined && remaining <= 0) {
      return 'Lớp học này đã đủ sĩ số, không còn chỗ trống.';
    }
    if (allowsSingle(session) && !ENV.USE_MOCK && data && data.isBookable === false) {
      return 'Buổi học này hiện không thể đặt (đã qua giờ hoặc đã đóng đăng ký).';
    }
    return null;
  };

  const handleBookForMember = async (session, blockReason = null) => {
    if (busy.current) return;
    if (blockReason) {
      notify.error(blockReason);
      return;
    }
    if (!selectedMember) {
      notify.error('Vui lòng chọn hội viên trước khi đặt lớp.');
      return;
    }
    busy.current = true;
    setPending({ sessionId: session.id });
    try {
      const result = await bookClass(ENV.USE_MOCK ? selectedMember.id : selectedMember.memberId, session.id);
      if (result?.ok) notify.success(`Đã đặt lớp hộ ${selectedMember.fullName}.`);
      else notify.error(result?.message || 'Đăng ký lớp hộ thất bại.');
    } finally {
      setRevision((value) => value + 1);
      setPending(null);
      busy.current = false;
    }
  };

  const handleBookCourse = async () => {
    if (busy.current || !canBookCourse || !courseTarget || courseTarget.memberId !== targetId) return;
    busy.current = true;
    setPending({ classId: courseTarget.classId });
    try {
      const { createdCount, alreadyBookedCount } = await bookCourse(courseTarget.classId, targetId);
      notify.success(`${selectedMember.fullName}: đặt mới ${createdCount} buổi, đã có ${alreadyBookedCount} buổi trong khóa.`);
      setBookingPage(1);
    } catch (error) {
      const reasons = {
        MEMBERSHIP_EXPIRED: 'Gói cần còn hiệu lực đến buổi cuối cần đặt.',
        MEMBERSHIP_INSUFFICIENT_CREDIT: 'Khóa học vượt hạn mức tuần hoặc số lượt còn lại của gói.',
        CLASS_SESSION_FULL: 'Có buổi trong khóa đã hết chỗ.',
        BOOKING_TIME_CONFLICT: 'Có buổi trùng với lịch của hội viên.',
      };
      const reason = reasons[error.code];
      notify.error(reason ? reason + ' Không đặt thêm buổi nào.' :
        error.message || 'Chưa xác nhận được kết quả. Vui lòng kiểm tra lại lịch hội viên.');
    } finally {
      setCourseTarget(null);
      setRevision((value) => value + 1);
      setPending(null);
      busy.current = false;
    }
  };

  const handleCancelForMember = async () => {
    if (!cancelTarget || busy.current) return;
    busy.current = true;
    setPending({ bookingId: cancelTarget.bookingId });
    try {
      const result = await cancelBookingById(cancelTarget);
      if (result?.ok) notify.info(`Đã hủy lớp hộ ${cancelTarget.memberName}.`);
      else notify.error(result?.message || 'Hủy đăng ký lớp thất bại.');
    } finally {
      setCancelTarget(null);
      setRevision((value) => value + 1);
      setPending(null);
      busy.current = false;
    }
  };

  const formatSessionTime = (value) => ENV.USE_MOCK
    ? value
    : value ? dayjs(value).format('DD/MM/YYYY HH:mm') : '—';

  return (
    <div>
      <PageHeader
        title="Hỗ trợ Đặt / Hủy lớp hộ thành viên"
        subtitle="Chọn hội viên ở cột trái và thao tác đăng ký hoặc hủy chỗ lớp học hộ tại quầy (tự động kiểm tra trùng giờ & hạn gói)"
      />

      <Card className="mb-5 rounded-xl">
        <div className="mb-3 flex items-center justify-between gap-2">
          <h3 className="font-bold">Lọc lịch học và lượt đặt</h3>
          <Button type="text" icon={<RotateCcw className="h-4 w-4" />} onClick={() => {
            setFilters(DEFAULT_FILTERS);
            setPage(1);
            setBookingPage(1);
          }}>Đặt lại bộ lọc</Button>
        </div>
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 xl:grid-cols-4">
          <Input allowClear prefix={<Search className="h-4 w-4 text-slate-400" />}
            aria-label="Tìm lớp hoặc lượt đặt" placeholder="Tên lớp, phòng, mã đặt…"
            value={filters.keyword} onChange={(e) => changeFilters({ keyword: e.target.value })} />
          <Select allowClear showSearch optionFilterProp="label" aria-label="Bộ môn"
            placeholder="Tất cả bộ môn" value={filters.sport} onChange={(sport) => changeFilters({ sport })}
            options={sports.map((s) => ({ value: s.id, label: s.name }))} />
          <Select allowClear showSearch optionFilterProp="label" aria-label="Huấn luyện viên"
            placeholder="Tất cả HLV" value={filters.coach} onChange={(coach) => changeFilters({ coach })}
            options={coaches} />
          <Select aria-label="Sắp xếp lịch học" value={filters.sort} onChange={(sort) => changeFilters({ sort })}
            options={[
              { value: 'upcoming', label: 'Ưu tiên buổi sắp tới' },
              { value: 'asc', label: 'Ngày học tăng dần' },
              { value: 'desc', label: 'Ngày học giảm dần' },
              { value: 'name', label: 'Tên lớp A – Z' },
            ]} />
        </div>
        {!ENV.USE_MOCK && (
          <div className="mt-3 flex flex-wrap items-center gap-2">
            <DateRangeFilter value={filters.dates} onChange={(dates) => changeFilters({ dates })} />
            <Button onClick={() => changeFilters({ dates: [dayjs(), dayjs()] })}>Hôm nay</Button>
            <Button onClick={() => changeFilters({ dates: [dayjs(), dayjs().add(6, 'day')] })}>7 ngày tới</Button>
          </div>
        )}
      </Card>

      <div className="grid grid-cols-1 gap-5 lg:grid-cols-12">
        {/* LEFT COLUMN: Member Selector & Currently Booked Classes */}
        <div className="lg:col-span-5">
          <Card
            title={<span className="font-bold">1. Chọn hội viên cần hỗ trợ</span>}
            className="rounded-xl"
          >
            <Select
              showSearch
              optionFilterProp="label"
              value={selectedMember?.id}
              disabled={Boolean(pending || courseTarget)}
              onChange={(id) => { setSelectedMemberId(id); setPage(1); setBookingPage(1); }}
              className="mb-4 w-full"
              size="large"
              placeholder="Chọn hội viên..."
              options={members.map((m) => ({
                value: m.id,
                label: `${m.fullName} (${m.memberNumber || `HV-${String(m.id).padStart(3, '0')}`}) — ${
                  membershipLabels[m.membership.status]
                }`,
              }))}
            />

            {membershipSnapshot?.memberError && (
              <Alert type="error" showIcon className="mb-4" message={membershipSnapshot.memberError} />
            )}
            {selectedMember && (
              <Alert
                type={membershipSnapshot?.error || entitlement.error ? 'error' : entitlement.data?.allowed === false ? 'warning' : 'info'}
                showIcon
                className="mb-5"
                message={`${membershipName(selectedMember.membership)} · ${membershipLabels[selectedMember.membership.status]} · Hạn: ${formatDate(selectedMember.membership.selected?.endAt)}`}
                description={entitlement.loading
                  ? 'Đang kiểm tra quyền đặt lớp…'
                  : entitlement.error || membershipSnapshot?.error || translateEntitlementReason(entitlement.data?.reason)}
              />
            )}

            <h4 className="mb-3 text-xs font-bold uppercase tracking-wider text-[#6B7280] dark:text-[#9CA3AF]">
              Buổi đã đăng ký ({filteredBookings.length}/{bookingRows.length})
            </h4>

            {bookingsLoading && <Spin tip="Đang tải lượt đặt…"><div className="py-8" /></Spin>}
            {currentBookings?.error && (
              <Alert type="error" showIcon message="Không tải được lượt đặt" description={currentBookings.error} />
            )}
            {!bookingsLoading && !currentBookings?.error && filteredBookings.length === 0 && (
              <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={!selectedMember ? 'Chọn hội viên để xem lịch đã đặt'
                : bookingRows.length ? 'Không có lượt đặt phù hợp với bộ lọc' : 'Hội viên chưa có lượt đặt đã xác nhận'} />
            )}
            <div className="space-y-2.5">
              {visibleBookings.map((booking) => (
                <div
                  key={booking.bookingId}
                  className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#E5E7EB] bg-[#F9FAFB] p-3.5 dark:border-[#242938] dark:bg-[#141822]"
                >
                  <div className="min-w-0">
                    <p className="text-sm font-bold text-[#111827] dark:text-white">{booking.className}</p>
                    <p className="mt-0.5 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                      {formatSessionTime(booking.startAt)} – {formatSessionTime(booking.endAt)}
                      {booking.location && ` · ${booking.location}`}
                    </p>
                  </div>
                  <Button
                    type="primary"
                    danger
                    size="small"
                    icon={<Trash2 className="h-3.5 w-3.5" />}
                    disabled={Boolean(pending) || !booking.bookingId || !booking.sessionId ||
                      booking.memberId !== (ENV.USE_MOCK ? selectedMember?.id : memberId)}
                    onClick={() => setCancelTarget({
                      ...booking,
                      memberName: selectedMember.fullName,
                    })}
                  >
                    Hủy hộ
                  </Button>
                </div>
              ))}
            </div>
            {filteredBookings.length > PAGE_SIZE && (
              <Pagination simple className="mt-4" current={currentBookingPage} pageSize={PAGE_SIZE}
                total={filteredBookings.length} showSizeChanger={false} onChange={setBookingPage} />
            )}
          </Card>
        </div>

        {/* RIGHT COLUMN: Available Classes Grid */}
        <div className="lg:col-span-7">
          <Card
            title={
              <span className="font-bold">
                2. Chọn lớp học để đặt hộ {selectedMember ? `cho ${selectedMember.fullName}` : ''}
              </span>
            }
            className="rounded-xl"
          >
            <div className="mb-4 flex flex-wrap items-center gap-3">
              <Select className="w-full sm:w-52" aria-label="Tình trạng lớp để đặt hộ"
                value={filters.availability} onChange={(availability) => { setFilters({ ...filters, availability }); setPage(1); }}
                options={[
                  { value: 'all', label: 'Tất cả buổi học' },
                  { value: 'open', label: 'Còn chỗ · Đặt từng buổi' },
                  { value: 'full', label: 'Đã đủ sĩ số' },
                  { value: 'course', label: 'Chỉ đăng ký cả khóa' },
                  { value: 'allowsCourse', label: 'Cho phép đặt cả khóa' },
                ]} />
              <Checkbox checked={filters.hideBooked} disabled={!selectedMember}
                onChange={(e) => { setFilters({ ...filters, hideBooked: e.target.checked }); setPage(1); }}>
                Ẩn buổi đã đặt
              </Checkbox>
              <span className="ml-auto text-xs text-slate-500">{filteredClasses.length} buổi</span>
            </div>

            {filteredClasses.length === 0 ? (
              <Empty description="Không tìm thấy lớp học phù hợp." />
            ) : (
              <div className="grid grid-cols-1 gap-3.5 sm:grid-cols-2">
                {visibleClasses.map((cls) => {
                  const isBooked = bookedIds.has(cls.sessionId ?? cls.id);
                  const course = courses.get(cls.classId);
                  const result = availability?.get(cls.sessionId);
                  const data = result?.data;
                  const rawStatus = ENV.USE_MOCK ? cls.status : data ? data.status : cls.sessionStatus;
                  const status = Object.hasOwn(sessionLabels, rawStatus) ? rawStatus : null;
                  const remaining = ENV.USE_MOCK ? Math.max(0, cls.capacity - cls.enrolled) : data?.remainingSeats;
                  const enrolled = data?.confirmedCount ?? cls.enrolled;
                  const capacity = data?.capacity ?? cls.capacity;
                  const pct = Math.min(100, Math.round((enrolled / (capacity || 1)) * 100));
                  const canBook = ENV.USE_MOCK
                    ? status === 'Open' && remaining > 0
                    : status === 'Open' && data?.isBookable === true && remaining > 0 &&
                      cls.classStatus === 'Published' && entitlement.data?.allowed === true;
                  const blockReason = getBookingBlockReason(cls, status, data, remaining);
                  const sessionDateLabel = (data?.startAt || cls.raw?.startAt)
                    ? dayjs(data?.startAt || cls.raw?.startAt).format('DD/MM')
                    : '';

                  return (
                    <div
                      key={cls.id}
                      className="flex flex-col justify-between rounded-xl border border-[#E5E7EB] bg-[#F9FAFB] p-4 dark:border-[#242938] dark:bg-[#141822]"
                    >
                      <div>
                        <div className="flex items-center justify-between gap-2">
                          <Tag color="cyan" className="m-0 font-semibold">
                            {cls.sportName}
                          </Tag>
                          <Tag color={sessionColors[status]} className="m-0 font-semibold">
                            {sessionLabels[status] || 'Chưa xác định'}
                          </Tag>
                        </div>

                        <h4 className="mt-2.5 text-sm font-bold text-[#111827] dark:text-white">
                          {cls.name}
                        </h4>

                        <div className="mt-2 space-y-1 text-xs text-[#4B5563] dark:text-[#9CA3AF]">
                          <p className="flex items-center gap-1.5">
                            <Clock className="h-3.5 w-3.5 text-[#0F766E] dark:text-[#2DD4BF]" />
                            {cls.dayOfWeek}{sessionDateLabel ? ` (${sessionDateLabel})` : ''} · {cls.startTime}–{cls.endTime}
                          </p>
                          <p className="flex items-center gap-1.5">
                            <MapPin className="h-3.5 w-3.5" /> {cls.roomName}
                          </p>
                          <p className="flex items-center gap-1.5">
                            <UserCheck className="h-3.5 w-3.5" /> HLV {cls.coachName}
                          </p>
                        </div>

                        <div className="mt-3">
                          <div className="mb-1 flex justify-between text-[11.5px]">
                            <span className="text-[#6B7280]">Sĩ số</span>
                            <span className="font-bold">
                              {enrolled}/{capacity}
                            </span>
                          </div>
                          <Progress
                            percent={pct}
                            size="small"
                            showInfo={false}
                            strokeColor={remaining === 0 ? '#EF4444' : '#0F766E'}
                          />
                        </div>
                      </div>

                      {!ENV.USE_MOCK && (
                        <p className={`mt-2 text-xs ${blockReason && !isBooked ? 'font-medium text-[#BE123C] dark:text-[#FB7185]' : 'text-[#6B7280] dark:text-[#9CA3AF]'}`}>
                          {!result
                            ? 'Đang tải khả dụng…'
                            : result.error
                              ? result.error
                              : !isBooked && blockReason
                                ? blockReason
                                : `Còn ${remaining} chỗ · ${allowsSingle(cls) ? 'Đặt từng buổi' : 'Chỉ đăng ký cả khóa'}`}
                        </p>
                      )}

                      <div className="mt-4 space-y-2">
                        {isBooked ? (
                          <Button block disabled icon={<CalendarCheck className="h-4 w-4" />}>
                            Hội viên đã đăng ký buổi này
                          </Button>
                        ) : allowsSingle(cls) && (
                          <Button
                            type={canBook ? 'primary' : 'default'}
                            danger={!canBook}
                            block
                            icon={<Plus className="h-4 w-4" />}
                            disabled={Boolean(pending) || bookingsLoading}
                            loading={pending?.sessionId === cls.id}
                            onClick={() => handleBookForMember(cls, blockReason)}
                          >
                            Đặt lớp hộ
                          </Button>
                        )}
                        {course && !cls.isPast && status !== 'Cancelled' && (
                          <Button
                            type={allowsSingle(cls) ? 'default' : 'primary'}
                            block
                            disabled={Boolean(pending) || !canBookCourse || !course.pending}
                            loading={pending?.classId === cls.classId}
                            onClick={() => setCourseTarget({ ...course, classId: cls.classId, name: cls.name, memberId: targetId })}
                          >
                            {!course.pending ? 'Đã đặt đủ cả khóa' : 'Đặt cả khóa hộ'}
                          </Button>
                        )}
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
            {filteredClasses.length > 0 && (
              <Pagination
                simple
                current={visiblePage}
                pageSize={PAGE_SIZE}
                total={filteredClasses.length}
                showSizeChanger={false}
                onChange={setPage}
              />
            )}
          </Card>
        </div>
      </div>
      <Modal
        open={Boolean(courseTarget)}
        title="Xác nhận đặt cả khóa hộ"
        okText="Xác nhận đặt cả khóa"
        cancelText="Quay lại"
        okButtonProps={{ disabled: !canBookCourse || courseTarget?.memberId !== targetId }}
        confirmLoading={Boolean(pending?.classId)}
        onOk={handleBookCourse}
        onCancel={() => { if (!busy.current) setCourseTarget(null); }}
      >
        {courseTarget && (
          <div className="space-y-2">
            <p>Hội viên: <strong>{selectedMember?.fullName} · {selectedMember?.memberNumber}</strong></p>
            <p>Lớp: <strong>{courseTarget.name}</strong></p>
            <p>Dự kiến đặt thêm <strong>{courseTarget.pending} buổi</strong>, giữ nguyên {courseTarget.booked} buổi đã đặt.</p>
            <Alert type="info" showIcon message="Áp dụng cho tất cả buổi sắp tới của lớp, kể cả ngoài bộ lọc. Nếu có buổi không đủ điều kiện, hệ thống sẽ không đặt thêm buổi nào." />
          </div>
        )}
      </Modal>
      <Modal
        open={Boolean(cancelTarget)}
        title="Xác nhận hủy lượt đặt"
        okText="Xác nhận hủy"
        cancelText="Giữ lại"
        okButtonProps={{ danger: true }}
        confirmLoading={Boolean(pending?.bookingId)}
        onOk={handleCancelForMember}
        onCancel={() => { if (!busy.current) setCancelTarget(null); }}
      >
        {cancelTarget && (
          <>
            <p><strong>{cancelTarget.memberName}</strong> · {cancelTarget.className}</p>
            <p>{formatSessionTime(cancelTarget.startAt)} – {formatSessionTime(cancelTarget.endAt)}</p>
            <p>{cancelTarget.bookingNumber}</p>
          </>
        )}
      </Modal>
    </div>
  );
}
