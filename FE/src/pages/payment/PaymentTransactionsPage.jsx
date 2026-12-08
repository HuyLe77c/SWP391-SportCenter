import { useMemo, useState } from 'react';
import {
  Button,
  Card,
  Divider,
  Form,
  Input,
  InputNumber,
  Modal,
  Popconfirm,
  Select,
  Space,
  Table,
  Tag,
} from 'antd';
import { notify } from '@/utils/notify';
import {
  Activity,
  CheckCircle2,
  CreditCard,
  Download,
  Plus,
  Printer,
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
import { exportToCsv, formatVND } from '@/utils/format';

export default function PaymentTransactionsPage() {
  const { transactions, users, packages, createTransaction, confirmTransactionPaid } = useData();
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
  const [payMethod, setPayMethod] = useState('Quét mã VietQR');
  const [form] = Form.useForm();

  // Member chỉ xem giao dịch của mình; Staff xem tất cả
  const visibleTransactions = useMemo(() => {
    const base = isStaff ? transactions : transactions.filter((t) => t.memberId === user?.id);
    return base.filter((t) => {
      if (statusFilter !== 'ALL' && t.status !== statusFilter) return false;
      if (methodFilter !== 'ALL' && t.method !== methodFilter) return false;
      if (keyword.trim()) {
        const q = keyword.trim().toLowerCase();
        const hit =
          t.id?.toLowerCase().includes(q) ||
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
        amount: pkg.price,
      });
    }
  };

  const handleCreatePayment = async () => {
    try {
      const values = await form.validateFields();
      const member = members.find((m) => m.id === values.memberId);
      const created = await createTransaction(
        {
          ...values,
          memberName: member?.fullName || 'Khách lẻ',
        },
        `${user?.fullName} (${role})`
      );
      if (created && created.ok === false) {
        notify.error(created.message || 'Tạo hóa đơn thất bại.');
        return;
      }
      notify.success(`Đã tạo hóa đơn ${created.id} thành công!`);
      setCreateOpen(false);
      form.resetFields();
      setInvoiceTx(created);
    } catch {
      // validation error
    }
  };

  const handleConfirmPaid = async (tx, methodOverride) => {
    const res = await confirmTransactionPaid(tx.id, methodOverride || tx.method, `${user?.fullName} (${role})`);
    if (res && !res.ok) {
      notify.error(res.message || 'Xác nhận thanh toán thất bại.');
      return;
    }
    notify.success(`Hóa đơn ${tx.id} đã được xác nhận thanh toán!`);
    setPayTx(null);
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
      render: (v) => <span className="font-bold text-emerald-600">{formatVND(v)}</span>,
    },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      key: 'status',
      width: 120,
      render: (s) => (
        <Tag color={s === 'Paid' ? 'green' : 'gold'} className="m-0">
          {s === 'Paid' ? 'Đã thanh toán' : 'Chờ thanh toán'}
        </Tag>
      ),
    },
    {
      title: 'Thao tác',
      key: 'actions',
      align: 'center',
      width: 190,
      render: (_, record) => (
        <Space size="small">
          {record.status === 'Pending' && isStaff && (
            <Popconfirm
              title="Xác nhận đã thu đủ tiền cho hóa đơn này?"
              onConfirm={() => handleConfirmPaid(record)}
              okText="Xác nhận"
              cancelText="Hủy"
            >
              <Button size="small" type="primary" icon={<CheckCircle2 className="h-3.5 w-3.5" />}>
                Thu tiền
              </Button>
            </Popconfirm>
          )}
          {record.status === 'Pending' && !isStaff && (
            <Button
              size="small"
              type="primary"
              icon={<CreditCard className="h-3.5 w-3.5" />}
              onClick={() => setPayTx(record)}
            >
              Thanh toán
            </Button>
          )}
          <Button
            size="small"
            icon={<Printer className="h-3.5 w-3.5" />}
            onClick={() => setInvoiceTx(record)}
          >
            Hóa đơn
          </Button>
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
                    form.setFieldsValue({ method: 'Tiền mặt', status: 'Paid' });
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
                { value: 'Paid', label: 'Đã thanh toán' },
                { value: 'Pending', label: 'Chờ thanh toán' },
              ]}
            />
            <Select
              value={methodFilter}
              onChange={setMethodFilter}
              style={{ width: 175 }}
              options={[
                { value: 'ALL', label: 'Mọi phương thức' },
                { value: 'Tiền mặt', label: 'Tiền mặt' },
                { value: 'Chuyển khoản', label: 'Chuyển khoản' },
                { value: 'Thẻ tín dụng', label: 'Thẻ tín dụng' },
                { value: 'Chuyển khoản QR', label: 'Chuyển khoản QR' },
                { value: 'VNPay', label: 'VNPay' },
                { value: 'Ví MoMo', label: 'Ví MoMo' },
              ]}
            />
          </div>

          <Table
            rowKey="id"
            columns={columns}
            dataSource={visibleTransactions}
            pagination={{ pageSize: 8 }}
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
        okText="Lưu & Xem hóa đơn"
        cancelText="Hủy"
        width={560}
      >
        <Form form={form} layout="vertical" className="mt-4">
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

          <Form.Item name="packageId" label="Chọn nhanh Gói thành viên (tự động điền học phí & gia hạn gói)">
            <Select
              allowClear
              placeholder="Chọn gói tập (hoặc bỏ qua nếu thu dịch vụ khác)"
              onChange={handleSelectPackage}
              options={packages
                .filter((p) => p.status === 'Active')
                .map((p) => ({
                  value: p.id,
                  label: `${p.name} — ${formatVND(p.price)} (${p.durationDays} ngày)`,
                }))}
            />
          </Form.Item>

          <Form.Item
            name="itemName"
            label="Nội dung thu phí"
            rules={[{ required: true, message: 'Nhập nội dung thanh toán' }]}
          >
            <Input placeholder="VD: Đăng ký Gói Pro 3 Tháng / Phí PT cá nhân" />
          </Form.Item>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <Form.Item
              name="amount"
              label="Số tiền (VNĐ)"
              rules={[{ required: true, message: 'Nhập số tiền' }]}
            >
              <InputNumber
                className="w-full"
                min={0}
                step={50000}
                formatter={(v) => `${v}`.replace(/\B(?=(\d{3})+(?!\d))/g, ',')}
                parser={(v) => v.replace(/,/g, '')}
              />
            </Form.Item>

            <Form.Item name="method" label="Phương thức thanh toán" rules={[{ required: true }]}>
              <Select
                options={[
                  { value: 'Tiền mặt', label: 'Tiền mặt' },
                  { value: 'Chuyển khoản', label: 'Chuyển khoản ngân hàng' },
                  { value: 'Thẻ tín dụng', label: 'Quẹt thẻ / POS' },
                  { value: 'Chuyển khoản QR', label: 'VNPay / VietQR' },
                ]}
              />
            </Form.Item>
          </div>

          <Form.Item name="status" label="Trạng thái thanh toán">
            <Select
              options={[
                { value: 'Paid', label: 'Đã thu đủ tiền (kích hoạt gói ngay)' },
                { value: 'Pending', label: 'Tạo hóa đơn chờ thanh toán' },
              ]}
            />
          </Form.Item>
        </Form>
      </Modal>

      {/* Modal Member thanh toán hóa đơn chờ */}
      <Modal
        open={Boolean(payTx)}
        title={`Thanh toán hóa đơn ${payTx?.id || ''}`}
        onCancel={() => setPayTx(null)}
        onOk={() => handleConfirmPaid(payTx, payMethod)}
        okText="Xác nhận đã chuyển khoản"
        cancelText="Đóng"
      >
        {payTx && (
          <div className="space-y-4 pt-2">
            <div className="rounded-xl bg-emerald-50 p-4 text-center">
              <p className="text-xs font-medium text-emerald-700">Số tiền cần thanh toán</p>
              <p className="mt-1 text-3xl font-extrabold text-emerald-600">{formatVND(payTx.amount)}</p>
              <p className="mt-1 text-xs text-slate-600">{payTx.itemName}</p>
            </div>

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
              <p className="font-bold text-slate-800">Thông tin thụ hưởng SportHub Center:</p>
              <p>Ngân hàng: <strong>Vietcombank — CN TP.HCM</strong></p>
              <p>Số tài khoản: <strong>1029 8888 9999</strong></p>
              <p>Nội dung CK: <strong>{payTx.id}</strong></p>
            </div>
          </div>
        )}
      </Modal>

      {/* Modal Member đăng ký & thanh toán gói tập online */}
      <OnlineCheckoutModal
        open={onlineCheckoutOpen}
        onClose={() => setOnlineCheckoutOpen(false)}
        onSuccess={(createdTx) => {
          if (createdTx?.amount !== undefined) setInvoiceTx(createdTx);
        }}
      />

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
            In / Xuất PDF hóa đơn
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
                <p className="text-xs font-bold uppercase tracking-wider text-[#0F766E] dark:text-[#2DD4BF]">Hóa đơn thanh toán</p>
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
                <p className="text-xs text-slate-400">Ngày lập hóa đơn</p>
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
              <span>Nhân viên lập phiếu: <strong>{invoiceTx.cashier}</strong></span>
              <span>Cảm ơn quý khách đã đồng hành cùng SportHub!</span>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
