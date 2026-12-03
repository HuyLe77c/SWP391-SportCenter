import { DatePicker } from 'antd';

/**
 * Bộ lọc khoảng ngày gồm 2 ô riêng biệt (Từ ngày / Đến ngày) dễ nhìn & hỗ trợ Light/Dark Mode.
 * value: [startDayjs | null, endDayjs | null] | null
 */
export default function DateRangeFilter({ value, onChange }) {
  const startDate = value?.[0] || null;
  const endDate = value?.[1] || null;

  const handleStartChange = (nextStart) => {
    // Nếu ngày bắt đầu lớn hơn ngày kết thúc hiện tại -> tự động xóa ngày kết thúc
    const nextEnd = nextStart && endDate && nextStart.isAfter(endDate, 'day') ? null : endDate;
    if (!nextStart && !nextEnd) onChange?.(null);
    else onChange?.([nextStart, nextEnd]);
  };

  const handleEndChange = (nextEnd) => {
    if (!startDate && !nextEnd) onChange?.(null);
    else onChange?.([startDate, nextEnd]);
  };

  return (
    <div className="flex flex-wrap items-center gap-2">
      <div className="flex items-center gap-1.5">
        <span className="shrink-0 text-xs font-medium text-[#4B5563] dark:text-[#9CA3AF]">
          Từ ngày
        </span>
        <DatePicker
          value={startDate}
          onChange={handleStartChange}
          format="DD/MM/YYYY"
          placeholder="DD/MM/YYYY"
          allowClear
          className="w-[142px]"
          disabledDate={(current) => (endDate ? current && current.isAfter(endDate, 'day') : false)}
        />
      </div>

      <div className="flex items-center gap-1.5">
        <span className="shrink-0 text-xs font-medium text-[#4B5563] dark:text-[#9CA3AF]">
          Đến ngày
        </span>
        <DatePicker
          value={endDate}
          onChange={handleEndChange}
          format="DD/MM/YYYY"
          placeholder="DD/MM/YYYY"
          allowClear
          className="w-[142px]"
          disabledDate={(current) => (startDate ? current && current.isBefore(startDate, 'day') : false)}
        />
      </div>
    </div>
  );
}
