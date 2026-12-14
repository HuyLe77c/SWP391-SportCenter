import { useEffect, useMemo, useRef, useState } from 'react';
import {
  Alert,
  Button,
  Card,
  Divider,
  Form,
  Input,
  InputNumber,
  Modal,
  Select,
  Space,
  Spin,
  Table,
  Tag,
} from 'antd';
import dayjs from 'dayjs';
import { notify } from '@/utils/notify';
import {
  Activity,
  CheckCircle2,
  CreditCard,
  Download,
  Plus,
  Printer,
  QrCode,
  Receipt,
  Search,
  Wallet,
} from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import StatCard from '@/components/common/StatCard';
import OnlineCheckoutModal from '@/components/payment/OnlineCheckoutModal';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ROLES } from '@/constants/roles';
import { exportToCsv, formatDate, formatVND } from '@/utils/format';
import { paymentsApi } from '@/api/paymentsApi';
import { mapPaymentDto, paymentMethodLabel } from '@/api/mappers';
import { ENV } from '@/config/env';

const PAYMENT_STATUSES = {
  Paid: { label: 'Đã thanh toán', color: 'green' },
  Pending: { label: 'Chờ thanh toán', color: 'gold' },
  Failed: { label: 'Thất bại', color: 'red' },
  Expired: { label: 'Hết hạn', color: 'default' },
  Cancelled: { label: 'Đã hủy', color: 'default' },
  Unknown: { label: 'Chưa xác định', color: 'default' },
};

export default function PaymentTransactionsPage() {
  const { transactions, users, packages, createTransaction, confirmTransactionPaid, refreshFromApi } = useData();
  const { user, role } = useAuth();

  const isStaff = role === ROLES.MANAGER || role === ROLES.RECEPTIONIST;
  const members = useMemo(() => users.filter((u) => u.role === ROLES.MEMBER && u.status === 'Active'), [users]);

  const [keyword, setKeyword] = useState('');
  const [statusFilter, setStatusFilter] = useState('ALL');
  const [methodFilter, setMethodFilter] = useState('ALL');

  const [createOpen, setCreateOpen] = useState(false);
  const [onlineCheckoutOpen, setOnlineCheckoutOpen] = useState(false);
  const [invoiceTx, setInvoiceTx] = useState(null);
  const [payTx, setPayTx] = useState(null);
  const [payTxLoading, setPayTxLoading] = useState(false);
  const [payTxQrError, setPayTxQrError] = useState(false);
  const [checkingPayTx, setCheckingPayTx] = useState(false);
  const [payMethod, setPayMethod] = useState('Quét mã VietQR');
  const payTxRequestIdRef = useRef(0);
  const payTxOpenRef = useRef(false);
  const [form] = Form.useForm();
  const [cashTarget, setCashTarget] = useState(null);
  const [receivedAmount, setReceivedAmount] = useState(null);
  const [writing, setWriting] = useState(false);
  const [loadingReceiptId, setLoadingReceiptId] = useState(null);
  const writeInProgress = useRef(false);
  const receiptRequest = useRef(null);
  const selectedMethod = Form.useWatch('method', form);
  const selectedStatus = Form.useWatch('status', form);
  const selectedPlanId = Form.useWatch('packageId', form);
  const selectedPlan = packages.find((plan) => plan.id === selectedPlanId);

  useEffect(() => () => receiptRequest.current?.abort(), []);

  const openReceipt = async (transaction) => {
    if (transaction?.status !== 'Paid') return;
    if (ENV.USE_MOCK) {
      setInvoiceTx(transaction);
      return;
    }
    if (!transaction.paymentId) {
      notify.error('Chưa xác định được mã giao dịch để tải biên nhận.');
      return;
    }
    receiptRequest.current?.abort();
    const controller = new AbortController();
    receiptRequest.current = controller;
    setInvoiceTx(null);
    setLoadingReceiptId(transaction.paymentId);
    try {
      const receipt = await paymentsApi.getReceipt(transaction.paymentId, controller.signal);
      if (controller.signal.aborted) return;
      if (receipt?.paymentId !== transaction.paymentId || !receipt.receiptCode || !receipt.issuedAt ||
          receipt.amount == null || !receipt.method) {
        notify.error('Dữ liệu biên nhận chưa đầy đủ hoặc không khớp giao dịch.');
        return;
      }
      setInvoiceTx({
        id: receipt.receiptCode,
        memberName: receipt.memberName,
        createdAt: formatDate(receipt.issuedAt),
        method: paymentMethodLabel(receipt.method),
        status: 'Paid',
        itemName: receipt.orderNumber ? `Đơn hàng ${receipt.orderNumber}` : 'Thanh toán dịch vụ',
        amount: receipt.amount,
        cashier: receipt.receivedByName,
        isTest: receipt.isTest,
      });
    } catch (error) {
      if (!controller.signal.aborted) notify.error(error.message || 'Không tải được biên nhận.');
    } finally {
      if (!controller.signal.aborted) setLoadingReceiptId(null);
    }
  };

  // Member chỉ xem giao dịch của mình; Staff xem tất cả
  const visibleTransactions = useMemo(() => {
    const base = isStaff ? transactions : transactions.filter((t) => t.memberId === (ENV.USE_MOCK ? user?.id : user?.memberId));
    return base.filter((t) => {
      if (statusFilter !== 'ALL' && t.status !== statusFilter) return false;
      if (methodFilter !== 'ALL' && t.method !== methodFilter) return false;
      if (keyword.trim()) {
        const q = keyword.trim().toLowerCase();
        const hit =
          t.id?.toLowerCase().includes(q) ||
          t.receiptCode?.toLowerCase().includes(q) ||
          t.memberName?.toLowerCase().includes(q) ||
          t.itemName?.toLowerCase().includes(q);
        if (!hit) return false;
      }
      return true;
    });
  }, [transactions, isStaff, user, statusFilter, methodFilter, keyword]);

  const stats = useMemo(() => {
    const paidList = visibleTransactions.filter((t) => t.status === 'Paid');
    const pendingList = visibleTransactions.filter((t) => t.status === 'Pending');
    return {
      totalPaid: paidList.reduce((sum, t) => sum + Number(t.amount || 0), 0),
      paidCount: paidList.length,
      pendingAmount: pendingList.reduce((sum, t) => sum + Number(t.amount || 0), 0),
      pendingCount: pendingList.length,
    };
  }, [visibleTransactions]);

  const handleSelectPackage = (pkgId) => {
    const pkg = packages.find((p) => p.id === pkgId);
    if (pkg) {
      form.setFieldsValue({
        itemName: `Đăng ký / Gia hạn ${pkg.name}`,
        amount: ENV.USE_MOCK ? pkg.price : undefined,
      });
    }
  };

  const handleCreatePayment = async () => {
    if (writeInProgress.current) return;
    const values = await form.validateFields().catch(() => null);
    if (!values || writeInProgress.current) return;
    const member = members.find((item) => item.id === values.memberId);
    if (!member || (!ENV.USE_MOCK && !member.memberId)) {
      notify.error('Chưa xác định được hội viên.');
      return;
    }
    writeInProgress.current = true;
    setWriting(true);
    try {
      const created = await createTransaction({
        ...values,
        memberId: ENV.USE_MOCK ? member.id : member.memberId,
        memberName: member.fullName,
      }, `${user?.fullName} (${role})`);
      if (!created?.ok) {
        notify.error(created?.message || 'Tạo giao dịch thất bại.');
        if (!created?.paymentId) return;
      } else {
        notify.success(created.status === 'Paid'
          ? 'Đã xác nhận thu tiền.'
          : `Đã tạo giao dịch ${created.id}.`);
      }
      setCreateOpen(false);
      form.resetFields();
      if (created.status === 'Paid') await openReceipt(created);
    } finally {
      writeInProgress.current = false;
      setWriting(false);
    }
  };

  const closePayTxModal = () => {
    payTxOpenRef.current = false;
    payTxRequestIdRef.current += 1;
    setPayTx(null);
    setPayTxLoading(false);
    setPayTxQrError(false);
  };

  const handleOpenPendingPayment = async (record) => {
    payTxOpenRef.current = true;
    const reqId = ++payTxRequestIdRef.current;
    setPayTxQrError(false);
    setPayTx(record);
    if (ENV.USE_MOCK || !record?.paymentId) return;
    setPayTxLoading(true);
    try {
      const latest = await paymentsApi.getPaymentById(record.paymentId);
      if (!payTxOpenRef.current || reqId !== payTxRequestIdRef.current) return;
      if (latest) {
        setPayTx(mapPaymentDto(latest));
      }
    } catch {
      // Giữ nguyên dữ liệu hiện có nếu không gọi lại được
    } finally {
      if (reqId === payTxRequestIdRef.current) {
        setPayTxLoading(false);
      }
    }
  };

  const handleCheckPendingPaymentStatus = async () => {
    if (!payTx?.paymentId) return;
    setCheckingPayTx(true);
    try {
      const latest = await paymentsApi.getPaymentById(payTx.paymentId);
      await refreshFromApi();
      if (latest?.status === 'Succeeded') {
        notify.success(`Giao dịch ${payTx.id} đã được xác nhận thanh toán thành công!`);
        closePayTxModal();
        return;
      }
      if (latest && ['Expired', 'Failed', 'Cancelled'].includes(latest.status)) {
        notify.warning(`Giao dịch ${payTx.id} đã chuyển trạng thái: ${PAYMENT_STATUSES[latest.status]?.label || latest.status}.`);
        closePayTxModal();
        return;
      }
      notify.info(`Giao dịch ${payTx.id} vẫn đang chờ xác nhận chuyển khoản từ ngân hàng.`);
    } catch (err) {
      notify.error(err?.message || 'Không kiểm tra được trạng thái giao dịch.');
    } finally {
      setCheckingPayTx(false);
    }
  };

  const handleConfirmPaid = async (transaction, methodOverride, actualAmount) => {
    if (!transaction || writeInProgress.current) return;
    writeInProgress.current = true;
    setWriting(true);
    try {
      const result = await confirmTransactionPaid(
        ENV.USE_MOCK ? transaction.id : transaction.paymentId,
        methodOverride || transaction.method,
        `${user?.fullName} (${role})`,
        actualAmount,
      );
      if (!result?.ok) {
        notify.error(result?.message || 'Xác nhận thanh toán thất bại.');
        return;
      }
      notify.success(`Đã xác nhận thanh toán giao dịch ${transaction.id}.`);
      closePayTxModal();
      setCashTarget(null);
    } finally {
      writeInProgress.current = false;
      setWriting(false);
    }
  };

  const handleExportCsv = () => {
    exportToCsv(
      'sporthub-transactions.csv',
      ['Mã hóa đơn', 'Thành viên', 'Nội dung', 'Số tiền', 'Phương thức', 'Trạng thái', 'Thời gian', 'Thu ngân'],
      visibleTransactions.map((t) => [
        t.id,
        t.memberName,
        t.itemName,
        t.amount,
        t.method,
        t.status,
        t.createdAt,
        t.cashier,
      ])
    );
    notify.success(`Đã xuất ${visibleTransactions.length} giao dịch ra file CSV!`);
  };

  const columns = [
    {
      title: 'Mã HĐ & Thời gian',
      dataIndex: 'id',
      key: 'id',
      width: 155,
      render: (id, r) => (
        <div>
          <p className="font-mono text-xs font-bold text-slate-900">{id}</p>
          <p className="text-[11px] text-slate-500">{r.createdAt}</p>
        </div>
      ),
    },
    ...(isStaff
      ? [
          {
            title: 'Thành viên',
            dataIndex: 'memberName',
            key: 'memberName',
            width: 155,
            render: (v) => <span className="font-semibold text-slate-800">{v}</span>,
          },
        ]
      : []),
    {
      title: 'Nội dung thanh toán',
      dataIndex: 'itemName',
      key: 'itemName',
      render: (item, r) => (
        <div>
          <p className="text-sm text-slate-800">{item}</p>
          <Tag color="blue" className="mt-1 m-0 text-[11px]">
            {r.method}
          </Tag>
        </div>
      ),
    },
    {
      title: 'Số tiền',
      dataIndex: 'amount',
      key: 'amount',
      width: 130,
      render: (v) => <span className="font-bold text-emerald-600">{v == null ? '—' : formatVND(v)}</span>,
    },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      key: 'status',
      width: 120,
      render: (status) => {
        const display = Object.hasOwn(PAYMENT_STATUSES, status) ? PAYMENT_STATUSES[status] : PAYMENT_STATUSES.Unknown;
        return <Tag color={display.color} className="m-0">{display.label}</Tag>;
      },
    },
    {
      title: 'Thao tác',
      key: 'actions',
      align: 'center',
      width: 190,
      render: (_, record) => (
        <Space size="small">
          {record.status === 'Pending' && isStaff &&
            (ENV.USE_MOCK ? record.method === 'Tiền mặt' : record.raw?.method === 'Cash' && record.paymentId) && (
            <Button
              size="small"
              type="primary"
              icon={<CheckCircle2 className="h-3.5 w-3.5" />}
              onClick={() => {
                setReceivedAmount(null);
                setCashTarget(record);
              }}
            >
              Thu tiền
            </Button>
          )}
          {record.status === 'Pending' &&
            !isStaff &&
            (ENV.USE_MOCK || (record.raw?.method === 'BankTransfer' && Boolean(record.paymentId))) && (
            <Button
              size="small"
              type="primary"
              icon={ENV.USE_MOCK ? <CreditCard className="h-3.5 w-3.5" /> : <QrCode className="h-3.5 w-3.5" />}
              onClick={() => handleOpenPendingPayment(record)}
            >
              {ENV.USE_MOCK ? 'Thanh toán' : 'Xem mã QR'}
            </Button>
          )}
          {record.status === 'Paid' && (ENV.USE_MOCK || record.receiptCode) && (
            <Button
              size="small"
              loading={Boolean(loadingReceiptId && loadingReceiptId === record.paymentId)}
              icon={<Printer className="h-3.5 w-3.5" />}
              onClick={() => openReceipt(record)}
            >
              Biên nhận
            </Button>
          )}
        </Space>
      ),
    },
  ];

  return (
    <div>
      <div className="no-print">
        <PageHeader
          title={isStaff ? 'Ghi nhận Thanh toán & In Hóa đơn' : 'Lịch sử Thanh toán & Hóa đơn'}
          subtitle={
            isStaff
              ? 'Thu phí tại quầy, xác nhận giao dịch và in/xuất PDF hóa đơn cho thành viên'
              : 'Theo dõi các khoản phí đã đóng, thanh toán hóa đơn chờ và tải biên lai điện tử'
          }
          extra={
            <Space>
              <Button icon={<Download className="h-4 w-4" />} onClick={handleExportCsv}>
                Xuất CSV
              </Button>
              {isStaff ? (
                <Button
                  type="primary"
                  size="large"
                  icon={<Plus className="h-4 w-4" />}
                  onClick={() => {
                    form.resetFields();
                    form.setFieldsValue({ method: 'Tiền mặt', status: ENV.USE_MOCK ? 'Paid' : 'Pending' });
                    setCreateOpen(true);
                  }}
                >
                  Ghi nhận thanh toán mới
                </Button>
              ) : (
                <Button
                  type="primary"
                  size="large"
                  icon={<CreditCard className="h-4 w-4" />}
                  onClick={() => setOnlineCheckoutOpen(true)}
                >
                  Đăng ký / Gia hạn gói online
                </Button>
              )}
            </Space>
          }
        />

        <div className="mb-6 grid grid-cols-1 gap-4 sm:grid-cols-3">
          <StatCard
            title="Tổng đã thanh toán"
            value={formatVND(stats.totalPaid)}
            subtitle={`${stats.paidCount} hóa đơn hoàn tất`}
            icon={Wallet}
            accent="emerald"
          />
          <StatCard
            title="Đang chờ thanh toán"
            value={formatVND(stats.pendingAmount)}
            subtitle={`${stats.pendingCount} hóa đơn chưa thu`}
            icon={Receipt}
            accent="amber"
          />
          <StatCard
            title="Tổng số giao dịch"
            value={visibleTransactions.length}
            subtitle="Theo bộ lọc hiện tại"
            icon={CreditCard}
            accent="indigo"
          />
        </div>

        <Card className="rounded-2xl border-slate-200/80 shadow-sm">
          <div className="mb-4 flex flex-col gap-3 md:flex-row md:items-center">
            <Input
              allowClear
              prefix={<Search className="h-4 w-4 text-slate-400" />}
              placeholder="Tìm mã hóa đơn, tên hội viên hoặc nội dung..."
              value={keyword}
              onChange={(e) => setKeyword(e.target.value)}
              className="flex-1"
            />
            <Select
              value={statusFilter}
              onChange={setStatusFilter}
              style={{ width: 175 }}
              options={[
                { value: 'ALL', label: 'Tất cả trạng thái' },
                ...Object.entries(PAYMENT_STATUSES).map(([value, { label }]) => ({ value, label })),
              ]}
            />
            <Select
              value={methodFilter}
              onChange={setMethodFilter}
              style={{ width: 190 }}
              options={[
                { value: 'ALL', label: 'Mọi phương thức' },
                { value: 'Quét mã VietQR', label: 'Quét mã VietQR' },
                { value: 'Thẻ quốc tế / Visa', label: 'Thẻ quốc tế / Visa' },
                { value: 'Thẻ nội địa', label: 'Thẻ nội địa' },
                { value: 'Tiền mặt', label: 'Tiền mặt' },
              ]}
            />
          </div>

          <Table
            rowKey="id"
            columns={columns}
            dataSource={visibleTransactions}
            pagination={{ pageSize: 8, showSizeChanger: false, simple: true }}
            scroll={{ x: 'max-content' }}
          />
        </Card>
      </div>

      {/* Modal Ghi nhận thanh toán tại quầy (Staff) */}
      <Modal
        open={createOpen}
        title="Ghi nhận thanh toán & Xuất hóa đơn"
        onCancel={() => setCreateOpen(false)}
        onOk={handleCreatePayment}
        confirmLoading={writing}
        closable={!writing}
        maskClosable={!writing}
        cancelButtonProps={{ disabled: writing }}
        okText="Lưu & Xem hóa đơn"
        cancelText="Hủy"
        width={560}
      >
        <Form
          form={form}
          layout="vertical"
          className="mt-4"
          onValuesChange={(changed) => {
            if (!ENV.USE_MOCK && 'method' in changed) {
              form.setFieldsValue({ status: 'Pending', amount: undefined });
            }
          }}
        >
          <Form.Item
            name="memberId"
            label="Chọn thành viên"
            rules={[{ required: true, message: 'Vui lòng chọn thành viên' }]}
          >
            <Select
              showSearch
              optionFilterProp="label"
              placeholder="Tìm theo tên hoặc SĐT hội viên"
              options={members.map((m) => ({
                value: m.id,
                label: `${m.fullName} — ${m.phone}`,
              }))}
            />
          </Form.Item>

          <Form.Item
            name="packageId"
            label="Gói thành viên"
            rules={ENV.USE_MOCK ? [] : [{ required: true, message: 'Vui lòng chọn gói thành viên.' }]}
          >
            <Select
              allowClear
              placeholder="Chọn gói tập"
              onChange={handleSelectPackage}
              options={packages
                .filter((p) => p.status === 'Active')
                .map((p) => ({
                  value: p.id,
                  label: `${p.name} — ${formatVND(p.price)} (${p.durationDays} ngày)`,
                }))}
            />
          </Form.Item>

          {!ENV.USE_MOCK && selectedPlan?.price != null && (
            <p className="mb-4">Giá gói niêm yết: {formatVND(selectedPlan.price)}</p>
          )}
          {ENV.USE_MOCK && <Form.Item
            name="itemName"
            label="Nội dung thu phí"
            rules={[{ required: true, message: 'Nhập nội dung thanh toán' }]}
          >
            <Input placeholder="VD: Đăng ký Gói Pro 3 Tháng / Phí PT cá nhân" />
          </Form.Item>}

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            {(ENV.USE_MOCK || (selectedMethod === 'Tiền mặt' && selectedStatus === 'Paid')) && <Form.Item
              name="amount"
              label="Số tiền thực nhận (VND)"
              preserve={false}
              rules={[{ required: true, message: 'Nhập số tiền' }]}
            >
              <InputNumber
                className="w-full"
                min={0}
                precision={2}
                stringMode={!ENV.USE_MOCK}
              />
            </Form.Item>}

            <Form.Item name="method" label="Phương thức thanh toán" rules={[{ required: true }]}>
              <Select
                options={[
                  { value: 'Tiền mặt', label: 'Tiền mặt' },
                  { value: 'Quét mã VietQR', label: 'Quét mã VietQR' },
                  ...(ENV.USE_MOCK ? [
                    { value: 'Thẻ quốc tế / Visa', label: 'Thẻ quốc tế (Visa / Mastercard)' },
                    { value: 'Thẻ nội địa', label: 'Thẻ nội địa (ATM / Napas)' },
                  ] : []),
                ]}
              />
            </Form.Item>
          </div>

          <Form.Item name="status" label="Trạng thái thanh toán">
            <Select
              options={[
                { value: 'Paid', label: 'Đã nhận tiền mặt', disabled: !ENV.USE_MOCK && selectedMethod !== 'Tiền mặt' },
                { value: 'Pending', label: 'Tạo hóa đơn chờ thanh toán' },
              ]}
            />
          </Form.Item>
        </Form>
      </Modal>

      {/* Modal Member thanh toán / xem mã QR hóa đơn chờ */}
      <Modal
        open={Boolean(payTx)}
        title={`Thanh toán hóa đơn ${payTx?.id || ''}`}
        onCancel={closePayTxModal}
        onOk={() => (ENV.USE_MOCK ? handleConfirmPaid(payTx, payMethod) : handleCheckPendingPaymentStatus())}
        confirmLoading={ENV.USE_MOCK ? writing : checkingPayTx}
        okText={ENV.USE_MOCK ? 'Xác nhận đã chuyển khoản' : 'Kiểm tra trạng thái thanh toán'}
        cancelText="Đóng"
      >
        {payTx && (
          <div className="space-y-4 pt-2">
            <div className="rounded-xl bg-emerald-50 p-4 text-center">
              <p className="text-xs font-medium text-emerald-700">Số tiền cần thanh toán</p>
              <p className="mt-1 text-3xl font-extrabold text-emerald-600">{formatVND(payTx.amount)}</p>
              <p className="mt-1 text-xs text-slate-600">{payTx.itemName}</p>
            </div>

            {ENV.USE_MOCK ? (
              <>
                <div>
                  <label className="mb-1.5 block text-sm font-medium text-slate-700">Phương thức thanh toán</label>
                  <Select
                    value={payMethod}
                    onChange={setPayMethod}
                    className="w-full"
                    options={[
                      { value: 'Quét mã VietQR', label: 'Quét mã VietQR' },
                      { value: 'Thẻ quốc tế / Visa', label: 'Thẻ quốc tế (Visa / Mastercard)' },
                      { value: 'Thẻ nội địa', label: 'Thẻ nội địa (ATM / Napas)' },
                    ]}
                  />
                </div>
                <div className="rounded-xl border border-dashed border-slate-300 bg-slate-50 p-4 text-xs text-slate-600 space-y-1">
                  <p className="font-bold text-slate-800">Thông tin thụ hưởng (Chế độ mô phỏng):</p>
                  <p>Nội dung CK: <strong>{payTx.id}</strong></p>
                </div>
              </>
            ) : payTxLoading ? (
              <div className="flex justify-center py-6">
                <Spin />
              </div>
            ) : payTx?.raw?.paymentInstructions ? (
              (() => {
                const instr = payTx.raw.paymentInstructions;
                const expiresAt = payTx.raw?.expiresAt;
                return (
                  <div className="flex flex-col items-center gap-4 rounded-xl border border-dashed border-emerald-400 bg-emerald-50/40 p-4 sm:flex-row">
                    {instr.qrUrl && (
                      <div className="flex w-56 shrink-0 flex-col items-center justify-center rounded-xl border border-slate-200 bg-white p-3">
                        {!payTxQrError ? (
                          <img
                            src={instr.qrUrl}
                            alt="VietQR"
                            onError={() => setPayTxQrError(true)}
                            className="h-48 w-48 object-contain"
                          />
                        ) : (
                          <div className="flex h-48 w-48 flex-col items-center justify-center rounded-lg bg-amber-50 p-3 text-center">
                            <QrCode className="mb-2 h-10 w-10 text-amber-600" />
                            <p className="text-xs font-bold text-amber-800">Không tải được ảnh mã QR</p>
                            <p className="mt-1 text-[11px] leading-snug text-amber-700">
                              Vui lòng chuyển khoản thủ công theo đúng STK và nội dung chuyển khoản bên dưới.
                            </p>
                          </div>
                        )}
                      </div>
                    )}
                    <div className="space-y-1 text-xs text-slate-700">
                      <p className="text-sm font-bold text-slate-900">Thông tin chuyển khoản VietQR</p>
                      <p>Ngân hàng: <strong>{instr.bankCode}</strong></p>
                      <p>Số tài khoản: <strong className="font-mono">{instr.accountNumber}</strong></p>
                      <p>Chủ tài khoản: <strong>{instr.accountHolder}</strong></p>
                      <p>
                        Nội dung CK:{' '}
                        <strong className="rounded bg-white px-1.5 py-0.5 font-mono text-slate-900">
                          {instr.transferContent}
                        </strong>
                      </p>
                      {expiresAt && (
                        <p className="pt-1 font-semibold text-amber-700">
                          Hết hạn lúc: {dayjs(expiresAt).format('HH:mm DD/MM/YYYY')}
                        </p>
                      )}
                    </div>
                  </div>
                );
              })()
            ) : (
              <Alert
                type="warning"
                showIcon
                message="Không tìm thấy thông tin mã VietQR cho giao dịch này"
                description="Giao dịch có thể đã hết hạn hoặc không hỗ trợ quét mã VietQR. Vui lòng tạo đơn thanh toán mới."
              />
            )}
          </div>
        )}
      </Modal>

      {/* Modal Member đăng ký & thanh toán gói tập online */}
      <OnlineCheckoutModal
        open={onlineCheckoutOpen}
        onClose={() => setOnlineCheckoutOpen(false)}
        onSuccess={(createdTx) => {
          if (createdTx?.status === 'Paid') void openReceipt(createdTx);
        }}
      />

      <Modal
        open={Boolean(cashTarget)}
        title="Xác nhận thu tiền mặt"
        onCancel={() => setCashTarget(null)}
        onOk={() => handleConfirmPaid(cashTarget, 'Tiền mặt', receivedAmount)}
        confirmLoading={writing}
        closable={!writing}
        maskClosable={!writing}
        cancelButtonProps={{ disabled: writing }}
        okButtonProps={{ disabled: !ENV.USE_MOCK && receivedAmount == null }}
      >
        <p>{cashTarget?.id} · {cashTarget?.memberName}</p>
        {cashTarget?.amount != null && <p>Số tiền cần thu: {formatVND(cashTarget.amount)}</p>}
        {!ENV.USE_MOCK && (
          <label>
            Số tiền thực nhận (VND)
            <InputNumber className="mt-1 w-full" min={0} precision={2} stringMode
              value={receivedAmount} onChange={setReceivedAmount} disabled={writing} />
          </label>
        )}
      </Modal>

      {/* Modal Xem & In Hóa Đơn */}
      <Modal
        open={Boolean(invoiceTx)}
        onCancel={() => setInvoiceTx(null)}
        width={640}
        footer={[
          <Button key="close" className="no-print" onClick={() => setInvoiceTx(null)}>
            Đóng
          </Button>,
          <Button
            key="print"
            type="primary"
            className="no-print"
            icon={<Printer className="h-4 w-4" />}
            onClick={() => window.print()}
          >
            In / Xuất PDF biên nhận
          </Button>,
        ]}
      >
        {invoiceTx && (
          <div className="p-2 sm:p-4">
            <div className="flex items-start justify-between">
              <div className="flex items-center gap-2.5">
                <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-[#111827] text-white dark:bg-[#14B8A6] dark:text-[#080B12]">
                  <Activity className="h-5 w-5" />
                </div>
                <div>
                  <h2 className="text-lg font-extrabold tracking-[0.06em] text-[#111827] dark:text-white">SPORTHUB</h2>
                  <p className="text-xs text-[#6B7280] dark:text-[#9CA3AF]">Hệ thống Trung tâm Thể thao Enterprise</p>
                </div>
              </div>
              <div className="text-right">
                <p className="text-xs font-bold uppercase tracking-wider text-[#0F766E] dark:text-[#2DD4BF]">Biên nhận thu tiền nội bộ</p>
                <p className="font-mono text-xs text-[#6B7280] dark:text-[#9CA3AF]">#{invoiceTx.id}</p>
              </div>
            </div>

            <Divider className="my-4" />

            <div className="grid grid-cols-2 gap-4 text-sm">
              <div>
                <p className="text-xs text-slate-400">Khách hàng / Hội viên</p>
                <p className="font-bold text-slate-900">{invoiceTx.memberName}</p>
              </div>
              <div className="text-right">
                <p className="text-xs text-slate-400">Ngày phát hành</p>
                <p className="font-semibold text-slate-800">{invoiceTx.createdAt}</p>
              </div>
              <div>
                <p className="text-xs text-slate-400">Phương thức thanh toán</p>
                <p className="font-medium text-slate-800">{invoiceTx.method}</p>
              </div>
              <div className="text-right">
                <p className="text-xs text-slate-400">Trạng thái</p>
                <Tag color={invoiceTx.status === 'Paid' ? 'green' : 'gold'} className="mr-0">
                  {invoiceTx.status === 'Paid' ? 'ĐÃ THANH TOÁN' : 'CHỜ THANH TOÁN'}
                </Tag>
              </div>
            </div>

            <div className="my-5 overflow-hidden rounded-xl border border-slate-200">
              <table className="w-full text-left text-sm">
                <thead className="bg-slate-50 text-xs uppercase text-slate-500">
                  <tr>
                    <th className="px-4 py-2.5">Mô tả dịch vụ / Gói tập</th>
                    <th className="px-4 py-2.5 text-right">Thành tiền</th>
                  </tr>
                </thead>
                <tbody>
                  <tr className="border-t border-slate-200">
                    <td className="px-4 py-3 font-medium text-slate-800">{invoiceTx.itemName}</td>
                    <td className="px-4 py-3 text-right font-bold text-slate-900">
                      {formatVND(invoiceTx.amount)}
                    </td>
                  </tr>
                </tbody>
              </table>
            </div>

            <div className="flex items-center justify-between rounded-xl bg-slate-900 px-4 py-3 text-white">
              <span className="text-sm font-medium">Tổng thanh toán</span>
              <span className="text-xl font-extrabold text-emerald-400">{formatVND(invoiceTx.amount)}</span>
            </div>

            <div className="mt-5 flex items-center justify-between text-xs text-slate-500">
              <span>Nhân viên lập phiếu: <strong>{invoiceTx.cashier || '—'}</strong></span>
              <span>{invoiceTx.isTest ? 'Giao dịch thử nghiệm' : 'Chứng từ thu tiền nội bộ'}</span>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
