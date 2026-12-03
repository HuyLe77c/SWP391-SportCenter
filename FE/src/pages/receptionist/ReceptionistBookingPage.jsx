import { useMemo, useState } from 'react';
import { Alert, Button, Card, Empty, Input, Popconfirm, Progress, Select, Tag } from 'antd';
import dayjs from 'dayjs';
import {
  CalendarCheck,
  Clock,
  MapPin,
  Plus,
  Search,
  Trash2,
  UserCheck,
} from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { ROLES } from '@/constants/roles';
import { formatDate } from '@/utils/format';
import { notify } from '@/utils/notify';

export default function ReceptionistBookingPage() {
  const { users, classes, sports, bookings, bookClass, cancelBooking } = useData();

  const members = useMemo(
    () =>
      users
        .filter((u) => u.role === ROLES.MEMBER)
        .map((m) => {
          const isExpired =
            !m.membershipExpiry || dayjs(m.membershipExpiry).isBefore(dayjs(), 'day');
          return { ...m, isExpired };
        }),
    [users]
  );

  const [selectedMemberId, setSelectedMemberId] = useState(() => members[0]?.id || null);
  const [keyword, setKeyword] = useState('');
  const [sportFilter, setSportFilter] = useState('ALL');

  const selectedMember = useMemo(
    () => members.find((m) => m.id === selectedMemberId) || members[0] || null,
    [members, selectedMemberId]
  );

  const memberBookedIds = useMemo(() => {
    if (!selectedMember) return [];
    return bookings
      .filter((b) => b.memberId === selectedMember.id && b.status === 'Confirmed')
      .map((b) => b.classId);
  }, [bookings, selectedMember]);

  const memberBookedClasses = useMemo(
    () => classes.filter((c) => memberBookedIds.includes(c.id)),
    [classes, memberBookedIds]
  );

  const filteredClasses = useMemo(() => {
    return classes.filter((c) => {
      if (sportFilter !== 'ALL' && c.sportId !== sportFilter) return false;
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
  }, [classes, sportFilter, keyword]);

  const handleBookForMember = async (classId) => {
    if (!selectedMember) return;
    const res = await bookClass(selectedMember.id, classId);
    if (!res?.ok) {
      notify.error(res?.message || 'Đăng ký lớp hộ thất bại.');
      return;
    }
    notify.success(`Đã đặt lớp hộ ${selectedMember.fullName}: ${res.message}`);
  };

  const handleCancelForMember = async (classId) => {
    if (!selectedMember) return;
    const res = await cancelBooking(selectedMember.id, classId);
    if (res?.ok) {
      notify.info(`Đã hủy lớp hộ ${selectedMember.fullName}: ${res.message}`);
    } else if (res?.message) {
      notify.error(res.message);
    }
  };

  return (
    <div>
      <PageHeader
        title="Hỗ trợ Đặt / Hủy lớp hộ thành viên"
        subtitle="Chọn hội viên ở cột trái và thao tác đăng ký hoặc hủy chỗ lớp học hộ tại quầy (tự động kiểm tra trùng giờ & hạn gói)"
      />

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
              onChange={setSelectedMemberId}
              className="mb-4 w-full"
              size="large"
              placeholder="Chọn hội viên..."
              options={members.map((m) => ({
                value: m.id,
                label: `${m.fullName} (HV-${String(m.id).padStart(3, '0')}) — ${
                  m.isExpired ? 'Hết hạn' : 'Còn hạn'
                }`,
              }))}
            />

            {selectedMember && (
              <Alert
                type={selectedMember.isExpired ? 'error' : 'success'}
                showIcon
                className="mb-5"
                message={
                  selectedMember.isExpired
                    ? `Gói của ${selectedMember.fullName} đã hết hạn!`
                    : `${selectedMember.membershipPackage || 'Gói thành viên'} — Hạn: ${formatDate(
                        selectedMember.membershipExpiry
                      )}`
                }
                description={
                  selectedMember.isExpired
                    ? 'Vui lòng gia hạn gói tại mục Hội viên & Đăng ký trước khi đặt lớp hộ.'
                    : `Đang có ${memberBookedClasses.length} lớp đã xác nhận. Hệ thống sẽ tự kiểm tra trùng giờ.`
                }
              />
            )}

            <h4 className="mb-3 text-xs font-bold uppercase tracking-wider text-[#6B7280] dark:text-[#9CA3AF]">
              Các lớp hội viên đã đăng ký ({memberBookedClasses.length})
            </h4>

            {memberBookedClasses.length === 0 ? (
              <Empty
                image={Empty.PRESENTED_IMAGE_SIMPLE}
                description="Hội viên chưa đăng ký lớp học nào"
              />
            ) : (
              <div className="space-y-2.5">
                {memberBookedClasses.map((cls) => (
                  <div
                    key={cls.id}
                    className="flex items-center justify-between gap-3 rounded-xl border border-[#E5E7EB] bg-[#F9FAFB] p-3.5 dark:border-[#242938] dark:bg-[#141822]"
                  >
                    <div className="min-w-0">
                      <p className="truncate text-sm font-bold text-[#111827] dark:text-white">
                        {cls.name}
                      </p>
                      <p className="mt-0.5 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                        {cls.dayOfWeek} · {cls.startTime}–{cls.endTime}
                      </p>
                      <p className="mt-0.5 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                        {cls.roomName} · HLV {cls.coachName}
                      </p>
                    </div>
                    <Popconfirm
                      title={`Hủy lớp "${cls.name}" hộ ${selectedMember?.fullName}?`}
                      onConfirm={() => handleCancelForMember(cls.id)}
                      okText="Xác nhận hủy"
                      cancelText="Giữ lại"
                    >
                      <Button danger size="small" icon={<Trash2 className="h-3.5 w-3.5" />}>
                        Hủy hộ
                      </Button>
                    </Popconfirm>
                  </div>
                ))}
              </div>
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
            <div className="mb-4 flex flex-col gap-2.5 sm:flex-row">
              <Input
                allowClear
                prefix={<Search className="h-4 w-4 text-[#9CA3AF]" />}
                placeholder="Tìm tên lớp, bộ môn hoặc HLV..."
                value={keyword}
                onChange={(e) => setKeyword(e.target.value)}
                className="flex-1"
              />
              <Select
                value={sportFilter}
                onChange={setSportFilter}
                style={{ width: 190 }}
                options={[
                  { value: 'ALL', label: 'Tất cả bộ môn' },
                  ...sports.map((s) => ({ value: s.id, label: s.name })),
                ]}
              />
            </div>

            {filteredClasses.length === 0 ? (
              <Empty description="Không tìm thấy lớp học phù hợp." />
            ) : (
              <div className="grid grid-cols-1 gap-3.5 sm:grid-cols-2">
                {filteredClasses.map((cls) => {
                  const isBooked = memberBookedIds.includes(cls.id);
                  const isFull = cls.enrolled >= cls.capacity || cls.status === 'Full';
                  const pct = Math.min(100, Math.round((cls.enrolled / (cls.capacity || 1)) * 100));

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
                          <Tag color={isFull ? 'red' : 'green'} className="m-0 font-semibold">
                            {isFull ? 'Hết chỗ' : `Còn ${cls.capacity - cls.enrolled} chỗ`}
                          </Tag>
                        </div>

                        <h4 className="mt-2.5 text-sm font-bold text-[#111827] dark:text-white">
                          {cls.name}
                        </h4>

                        <div className="mt-2 space-y-1 text-xs text-[#4B5563] dark:text-[#9CA3AF]">
                          <p className="flex items-center gap-1.5">
                            <Clock className="h-3.5 w-3.5 text-[#0F766E] dark:text-[#2DD4BF]" />
                            {cls.dayOfWeek} · {cls.startTime}–{cls.endTime}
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
                              {cls.enrolled}/{cls.capacity}
                            </span>
                          </div>
                          <Progress
                            percent={pct}
                            size="small"
                            showInfo={false}
                            strokeColor={isFull ? '#EF4444' : '#0F766E'}
                          />
                        </div>
                      </div>

                      <div className="mt-4">
                        {isBooked ? (
                          <Button block disabled icon={<CalendarCheck className="h-4 w-4" />}>
                            Hội viên đã đăng ký lớp này
                          </Button>
                        ) : (
                          <Button
                            type="primary"
                            block
                            icon={<Plus className="h-4 w-4" />}
                            disabled={isFull || selectedMember?.isExpired}
                            onClick={() => handleBookForMember(cls.id)}
                          >
                            {isFull
                              ? 'Lớp đã đủ sĩ số'
                              : selectedMember?.isExpired
                              ? 'Gói hội viên hết hạn'
                              : 'Đặt lớp hộ'}
                          </Button>
                        )}
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </Card>
        </div>
      </div>
    </div>
  );
}
