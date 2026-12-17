import { useEffect, useRef, useState } from 'react';
import { paymentsApi } from '@/api/paymentsApi';
import { mapPaymentDto } from '@/api/mappers';
import { useData } from '@/contexts/DataContext';
import { ENV } from '@/config/env';

export function useTransferStatus(paymentId, onUpdate) {
  const { recordTransfer } = useData();
  const callback = useRef(onUpdate);
  callback.current = onUpdate;
  const [warning, setWarning] = useState('');

  useEffect(() => {
    setWarning('');
    if (ENV.USE_MOCK || !paymentId) return;
    const controller = new AbortController();
    let busy = false;
    let finished = false;
    let retryDelay = 1000;
    let waitForChange = true;
    let timer;
    const check = async () => {
      if (busy || finished || controller.signal.aborted || document.hidden) return;
      clearTimeout(timer);
      busy = true;
      try {
        const dto = await paymentsApi.getPaymentById(paymentId, controller.signal, waitForChange);
        if (controller.signal.aborted) return;
        if (dto?.paymentId !== paymentId || !['Pending', 'Succeeded', 'Failed', 'Expired', 'Cancelled'].includes(dto.status)) {
          throw new Error('Invalid payment response');
        }
        setWarning('');
        retryDelay = waitForChange ? 0 : 1500;
        const tx = mapPaymentDto(dto);
        // Expiry closes the QR window, but a bank webhook can arrive later and
        // still settle a transfer made within the checkout window. Keep polling
        // this payment so the UI can observe that eventual settlement.
        finished = !['Pending', 'Expired'].includes(tx.status);
        if (tx.status !== 'Pending') recordTransfer(tx);
        callback.current(tx);
      } catch {
        // Older API deployments and proxies can still use ordinary polling.
        waitForChange = false;
        retryDelay = Math.min(Math.max(retryDelay, 1000) * 1.5, 3000);
        if (!controller.signal.aborted) {
          setWarning('Chưa kiểm tra được giao dịch. Hệ thống sẽ thử lại mỗi 3 giây. Nếu đã chuyển tiền, vui lòng không chuyển thêm.');
        }
      } finally {
        busy = false;
        // Reconnect long polling immediately; back off when the API is unavailable.
        if (!finished && !controller.signal.aborted) timer = setTimeout(check, retryDelay);
      }
    };
    check();
    window.addEventListener('focus', check);
    window.addEventListener('online', check);
    document.addEventListener('visibilitychange', check);
    return () => {
      controller.abort();
      clearTimeout(timer);
      window.removeEventListener('focus', check);
      window.removeEventListener('online', check);
      document.removeEventListener('visibilitychange', check);
    };
  }, [paymentId, recordTransfer]);
  return warning;
}
