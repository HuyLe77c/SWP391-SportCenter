import { Alert } from 'antd';
import { formatVND, formatMembershipTime } from '@/utils/format';
import { planName } from '@/utils/membership';

export default function UpgradeNotice({ current, target }) {
  return (
    <Alert
      type="warning"
      showIcon
      className="mb-4"
      message={<strong>Nâng cấp ngay từ {planName(current)} lên {target.name}</strong>}
      description={
        <div className="space-y-1">
          <p>Thanh toán đủ <strong>{formatVND(target.price)}</strong>. Kỳ mới bắt đầu khi thanh toán thành công.</p>
          <p>Gói cũ sẽ kết thúc ngay. Thời gian còn lại đến {formatMembershipTime(current.endAt)} không được bảo lưu hay khấu trừ.</p>
          <p>Các buổi đã đặt còn hiệu lực sẽ chuyển sang gói mới và được tính vào hạn mức của gói mới.</p>
        </div>
      }
    />
  );
}
