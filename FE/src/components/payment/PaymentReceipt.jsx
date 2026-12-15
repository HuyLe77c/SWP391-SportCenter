import { createPortal } from 'react-dom';
import { Activity, CheckCircle2 } from 'lucide-react';
import { formatVND } from '@/utils/format';
import './PaymentReceipt.css';

function ReceiptSheet({ tx }) {
  return (
    <article className="sh-receipt" lang="vi">
      <header>
        <div className="sh-brand"><Activity size={28} aria-hidden="true" /> SportHub</div>
        <span className="sh-status"><CheckCircle2 size={15} /> Đã thanh toán</span>
      </header>
      {tx.isTest && <div className="sh-test">GIAO DỊCH THỬ NGHIỆM</div>}
      <h2>Biên nhận thanh toán</h2>
      <div className="sh-meta">
        <span>Số biên nhận <b>{tx.id}</b></span>
        <span>Ngày lập <b>{tx.createdAt}</b></span>
      </div>
      <dl>
        <div><dt>Hội viên</dt><dd>{tx.memberName || '—'}</dd></div>
        <div><dt>Phương thức thanh toán</dt><dd>{tx.method}</dd></div>
        <div><dt>Mã giao dịch</dt><dd>{tx.paymentNumber || tx.id}</dd></div>
        <div><dt>Thời gian thanh toán</dt><dd>{tx.paidAt || '—'}</dd></div>
      </dl>
      <table>
        <thead><tr><th>Nội dung thanh toán</th><th>Số tiền (VND)</th></tr></thead>
        <tbody><tr><td>{tx.itemName}</td><td>{formatVND(tx.amount)}</td></tr></tbody>
      </table>
      <div className="sh-total">
        <strong>Tổng đã thu</strong>
        <b>{formatVND(tx.amount)}</b>
      </div>
      <footer>
        {tx.cashier && <div>Người thu tiền <b>{tx.cashier}</b></div>}
        <p>Cảm ơn bạn đã sử dụng dịch vụ tại SportHub.</p>
        <small>Biên nhận nội bộ, không thay thế hóa đơn điện tử.</small>
      </footer>
    </article>
  );
}

export default function PaymentReceipt({ tx }) {
  return (
    <>
      <ReceiptSheet tx={tx} />
      {createPortal(
        <div className="sh-receipt-print" aria-hidden="true"><ReceiptSheet tx={tx} /></div>,
        document.body
      )}
    </>
  );
}
