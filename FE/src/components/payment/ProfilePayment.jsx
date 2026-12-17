import { useRef, useState } from 'react';
import { Alert, Modal } from 'antd';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { createIdempotencyKey } from '@/api/axiosClient';
import { ENV } from '@/config/env';
import { formatVND } from '@/utils/format';
import { notify } from '@/utils/notify';
import { expiryPreview, termLabel, validCash } from '@/utils/plan';

export default function ProfilePayment({ intent, onClose }) {
  const { saveMembershipAtCounter, createTransaction } = useData();
  const { user } = useAuth();
  const [sending, setSending] = useState(false);
  const [error, setError] = useState('');
  const busy = useRef(false);
  const { plan, memberId, name } = intent;
  const amount = plan?.price;
  const valid = validCash(amount, plan?.price);

  const confirm = async () => {
    if (!valid || !memberId || busy.current) return;
    busy.current = true;
    setSending(true);
    const storageKey = ['sporthub', 'cash', user.userId ?? user.id, memberId, plan.id, amount].join(':');
    try {
      let result;
      if (ENV.USE_MOCK) {
        result = await createTransaction({ memberId, memberName: name, packageId: plan.id,
          amount, itemName: plan.name, method: 'Tiền mặt', status: 'Paid' }, user.fullName);
      } else {
        const key = sessionStorage.getItem(storageKey) || createIdempotencyKey('counter-membership');
        sessionStorage.setItem(storageKey, key);
        result = await saveMembershipAtCounter({ memberId, planId: plan.id, receivedAmount: amount, key });
        if (result.ok || (result.status >= 400 && result.status < 500 &&
            ![401, 403, 408, 409, 429].includes(result.status))) sessionStorage.removeItem(storageKey);
      }
      if (result?.ok === false) {
        setError(result.message || 'Chưa xác minh được giao dịch. Không thu tiền lại.');
        return;
      }
      notify.success('Đã xác nhận thanh toán gói thành viên.');
      onClose();
    } catch {
      setError('Chưa xác minh được giao dịch. Kiểm tra lịch sử trước khi thử lại, không thu thêm tiền.');
    } finally {
      busy.current = false;
      setSending(false);
    }
  };
  return (
    <Modal open title="Xác nhận thanh toán tại quầy" okText="Xác nhận số tiền đã nhận"
      cancelText="Để sau" onCancel={() => { if (!busy.current) onClose(); }} onOk={confirm}
      confirmLoading={sending} okButtonProps={{ disabled: !valid }}>
      <Alert showIcon type="info" message="Hồ sơ đã lưu. Chỉ xác nhận khi đã nhận đủ tiền." />
      <p className="my-4"><strong>{name}</strong> · {plan.name} · {termLabel(plan)}</p>
      <p className="mb-2">Dự kiến hết hiệu lực nếu thanh toán ngay · {expiryPreview(plan)}</p>
      <p className="mb-2">Số tiền thu tại quầy: <strong className="text-[#0F766E] dark:text-[#2DD4BF]">{formatVND(plan.price)}</strong></p>
      {error && <Alert type="error" className="mt-3" message={error} />}
    </Modal>
  );
}
