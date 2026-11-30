import { Card, Col, Row, Table, Tag } from 'antd';
import {
  Area,
  AreaChart,
  Bar,
  BarChart,
  CartesianGrid,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { CalendarDays, CreditCard, TrendingUp, Users } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import StatCard from '@/components/common/StatCard';
import {
  MOCK_CLASSES,
  MOCK_REVENUE_SERIES,
  MOCK_TRANSACTIONS,
  MOCK_USERS,
} from '@/mocks/mockData';
import { ROLES } from '@/constants/roles';

const formatVND = (value) =>
  new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' }).format(value);

export default function ManagerDashboardPage() {
  const memberCount = MOCK_USERS.filter((u) => u.role === ROLES.MEMBER).length;
  const totalRevenueMonth = MOCK_REVENUE_SERIES[MOCK_REVENUE_SERIES.length - 1].revenue;
  const openClasses = MOCK_CLASSES.length;
  const totalEnrolled = MOCK_CLASSES.reduce((sum, c) => sum + c.enrolled, 0);

  const txColumns = [
    { title: 'Mã hóa đơn', dataIndex: 'id', key: 'id', render: (v) => <span className="font-semibold">{v}</span> },
    { title: 'Thành viên', dataIndex: 'memberName', key: 'memberName' },
    { title: 'Nội dung', dataIndex: 'itemName', key: 'itemName' },
    {
      title: 'Số tiền',
      dataIndex: 'amount',
      key: 'amount',
      render: (v) => <span className="font-semibold text-emerald-600">{formatVND(v)}</span>,
    },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      key: 'status',
      render: (status) => (
        <Tag color={status === 'Paid' ? 'green' : 'gold'}>
          {status === 'Paid' ? 'Đã thanh toán' : 'Chờ xử lý'}
        </Tag>
      ),
    },
  ];

  return (
    <div>
      <PageHeader
        title="Tổng quan Trung tâm & Báo cáo"
        subtitle="Theo dõi số lượng thành viên, tình trạng đăng ký lớp và doanh thu theo thời gian"
      />

      {/* KPI Row */}
      <div className="mb-6 grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          title="Doanh thu tháng 11"
          value={formatVND(totalRevenueMonth)}
          subtitle="+13.1% so với tháng trước"
          icon={TrendingUp}
          accent="emerald"
        />
        <StatCard
          title="Tổng hội viên hoạt động"
          value="301"
          subtitle={`${memberCount} tài khoản mẫu đang hiển thị`}
          icon={Users}
          accent="blue"
        />
        <StatCard
          title="Lớp học đang mở"
          value={openClasses}
          subtitle={`${totalEnrolled} lượt học viên đã đăng ký`}
          icon={CalendarDays}
          accent="indigo"
        />
        <StatCard
          title="Gói tập hiệu lực"
          value="289"
          subtitle="14 gói sắp hết hạn trong 7 ngày"
          icon={CreditCard}
          accent="amber"
        />
      </div>

      {/* Charts Row */}
      <Row gutter={[16, 16]} className="mb-6">
        <Col xs={24} lg={14}>
          <Card
            title={<span className="font-bold text-slate-800">Biểu đồ Doanh thu 6 tháng gần nhất</span>}
            className="rounded-2xl border-slate-200/80 shadow-sm"
          >
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <AreaChart data={MOCK_REVENUE_SERIES}>
                  <defs>
                    <linearGradient id="revGrad" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="5%" stopColor="#10b981" stopOpacity={0.3} />
                      <stop offset="95%" stopColor="#10b981" stopOpacity={0} />
                    </linearGradient>
                  </defs>
                  <CartesianGrid strokeDasharray="3 3" stroke="#e2e8f0" />
                  <XAxis dataKey="month" stroke="#64748b" fontSize={12} />
                  <YAxis
                    stroke="#64748b"
                    fontSize={12}
                    tickFormatter={(v) => `${(v / 1000000).toFixed(0)}tr`}
                  />
                  <Tooltip formatter={(val) => formatVND(val)} />
                  <Area
                    type="monotone"
                    dataKey="revenue"
                    name="Doanh thu"
                    stroke="#059669"
                    strokeWidth={2.5}
                    fillOpacity={1}
                    fill="url(#revGrad)"
                  />
                </AreaChart>
              </ResponsiveContainer>
            </div>
          </Card>
        </Col>

        <Col xs={24} lg={10}>
          <Card
            title={<span className="font-bold text-slate-800">Lượt đăng ký lớp & Hội viên</span>}
            className="rounded-2xl border-slate-200/80 shadow-sm"
          >
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <BarChart data={MOCK_REVENUE_SERIES}>
                  <CartesianGrid strokeDasharray="3 3" stroke="#e2e8f0" />
                  <XAxis dataKey="month" stroke="#64748b" fontSize={12} />
                  <YAxis stroke="#64748b" fontSize={12} />
                  <Tooltip />
                  <Bar dataKey="bookings" name="Lượt đặt lớp" fill="#0ea5e9" radius={[6, 6, 0, 0]} />
                  <Bar dataKey="members" name="Hội viên" fill="#6366f1" radius={[6, 6, 0, 0]} />
                </BarChart>
              </ResponsiveContainer>
            </div>
          </Card>
        </Col>
      </Row>

      {/* Recent Transactions */}
      <Card
        title={<span className="font-bold text-slate-800">Giao dịch thanh toán gần đây</span>}
        className="rounded-2xl border-slate-200/80 shadow-sm"
      >
        <Table
          rowKey="id"
          columns={txColumns}
          dataSource={MOCK_TRANSACTIONS}
          pagination={false}
          scroll={{ x: 640 }}
        />
      </Card>
    </div>
  );
}
