import { useMemo, useState } from 'react';
import { Button, Card, Col, Row, Segmented, Table, Tag } from 'antd';
import {
  Area,
  AreaChart,
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  Legend,
  Pie,
  PieChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { CalendarDays, CreditCard, Download, TrendingUp, Users } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import StatCard from '@/components/common/StatCard';
import { useData } from '@/contexts/DataContext';
import { ROLES } from '@/constants/roles';
import { exportToCsv, formatVND } from '@/utils/format';

const PIE_COLORS = ['#10b981', '#0ea5e9', '#6366f1', '#f59e0b'];

export default function ManagerDashboardPage() {
  const { users, packages, classes, transactions, revenueSeries } = useData();
  const [period, setPeriod] = useState('6M');

  const chartSeries = useMemo(() => {
    if (period === '3M') return revenueSeries.slice(-3);
    return revenueSeries;
  }, [revenueSeries, period]);

  const totalRevenueLatest = revenueSeries[revenueSeries.length - 1]?.revenue || 0;
  const memberCount = users.filter((u) => u.role === ROLES.MEMBER).length;
  const activeMembersByPackages = packages.reduce((s, p) => s + (p.activeMembers || 0), 0);
  const totalCapacity = classes.reduce((s, c) => s + (c.capacity || 0), 0);
  const totalEnrolled = classes.reduce((s, c) => s + (c.enrolled || 0), 0);
  const occupancyRate = totalCapacity > 0 ? Math.round((totalEnrolled / totalCapacity) * 100) : 0;

  const classOccupancyData = useMemo(
    () =>
      classes.map((c) => ({
        name: c.name.length > 18 ? `${c.name.slice(0, 18)}…` : c.name,
        enrolled: c.enrolled,
        remaining: Math.max(0, c.capacity - c.enrolled),
      })),
    [classes]
  );

  const packageShareData = useMemo(
    () =>
      packages
        .filter((p) => p.activeMembers > 0)
        .map((p) => ({
          name: p.name,
          value: p.activeMembers,
        })),
    [packages]
  );

  const handleExportReport = () => {
    exportToCsv(
      `sporthub-report-${period}.csv`,
      ['Tháng', 'Doanh thu (VNĐ)', 'Số hội viên', 'Lượt đăng ký lớp'],
      chartSeries.map((item) => [item.month, item.revenue, item.members, item.bookings])
    );
  };

  const txColumns = [
    {
      title: 'Mã hóa đơn',
      dataIndex: 'id',
      key: 'id',
      render: (v) => <span className="font-mono text-xs font-bold">{v}</span>,
    },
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
        title="Tổng quan Trung tâm & Báo cáo Thống kê"
        subtitle="Theo dõi tăng trưởng thành viên, tỷ lệ lấp đầy lớp học và doanh thu theo thời gian"
        extra={
          <div className="flex items-center gap-2">
            <Segmented
              value={period}
              onChange={setPeriod}
              options={[
                { value: '3M', label: '3 tháng gần nhất' },
                { value: '6M', label: '6 tháng gần nhất' },
              ]}
            />
            <Button icon={<Download className="h-4 w-4" />} onClick={handleExportReport}>
              Xuất báo cáo CSV
            </Button>
          </div>
        }
      />

      {/* KPI Row */}
      <div className="mb-6 grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          title="Doanh thu tháng hiện tại"
          value={formatVND(totalRevenueLatest)}
          subtitle="Tự động cộng khi phát sinh hóa đơn Paid"
          icon={TrendingUp}
          accent="emerald"
        />
        <StatCard
          title="Tổng hội viên hoạt động"
          value={activeMembersByPackages}
          subtitle={`${memberCount} tài khoản chi tiết trong danh sách`}
          icon={Users}
          accent="blue"
        />
        <StatCard
          title="Tỷ lệ lấp đầy lớp học"
          value={`${occupancyRate}%`}
          subtitle={`${totalEnrolled}/${totalCapacity} chỗ trên ${classes.length} lớp`}
          icon={CalendarDays}
          accent="indigo"
        />
        <StatCard
          title="Tổng giao dịch ghi nhận"
          value={transactions.length}
          subtitle={`${transactions.filter((t) => t.status === 'Paid').length} giao dịch đã thanh toán`}
          icon={CreditCard}
          accent="amber"
        />
      </div>

      {/* Charts Row 1 */}
      <Row gutter={[16, 16]} className="mb-6">
        <Col xs={24} lg={15}>
          <Card
            title={<span className="font-bold text-slate-800">Biểu đồ Doanh thu theo thời gian</span>}
            className="rounded-2xl border-slate-200/80 shadow-sm"
          >
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <AreaChart data={chartSeries}>
                  <defs>
                    <linearGradient id="revGrad" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="5%" stopColor="#10b981" stopOpacity={0.32} />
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

        <Col xs={24} lg={9}>
          <Card
            title={<span className="font-bold text-slate-800">Cơ cấu hội viên theo Gói tập</span>}
            className="rounded-2xl border-slate-200/80 shadow-sm"
          >
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <PieChart>
                  <Pie
                    data={packageShareData}
                    dataKey="value"
                    nameKey="name"
                    cx="50%"
                    cy="48%"
                    innerRadius={52}
                    outerRadius={88}
                    paddingAngle={4}
                  >
                    {packageShareData.map((_, idx) => (
                      <Cell key={idx} fill={PIE_COLORS[idx % PIE_COLORS.length]} />
                    ))}
                  </Pie>
                  <Tooltip formatter={(val) => `${val} hội viên`} />
                  <Legend wrapperStyle={{ fontSize: 12 }} />
                </PieChart>
              </ResponsiveContainer>
            </div>
          </Card>
        </Col>
      </Row>

      {/* Charts Row 2 + Recent Transactions */}
      <Row gutter={[16, 16]}>
        <Col xs={24} lg={11}>
          <Card
            title={<span className="font-bold text-slate-800">Tình trạng đăng ký từng lớp học</span>}
            className="rounded-2xl border-slate-200/80 shadow-sm"
          >
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <BarChart data={classOccupancyData} layout="vertical" margin={{ left: 10 }}>
                  <CartesianGrid strokeDasharray="3 3" stroke="#e2e8f0" />
                  <XAxis type="number" stroke="#64748b" fontSize={12} />
                  <YAxis type="category" dataKey="name" width={125} stroke="#475569" fontSize={11} />
                  <Tooltip />
                  <Legend />
                  <Bar dataKey="enrolled" name="Đã đăng ký" stackId="a" fill="#10b981" radius={[0, 0, 0, 0]} />
                  <Bar dataKey="remaining" name="Còn trống" stackId="a" fill="#cbd5e1" radius={[0, 6, 6, 0]} />
                </BarChart>
              </ResponsiveContainer>
            </div>
          </Card>
        </Col>

        <Col xs={24} lg={13}>
          <Card
            title={<span className="font-bold text-slate-800">Giao dịch thanh toán gần nhất</span>}
            className="rounded-2xl border-slate-200/80 shadow-sm"
          >
            <Table
              rowKey="id"
              columns={txColumns}
              dataSource={transactions.slice(0, 5)}
              pagination={false}
              scroll={{ x: 560 }}
            />
          </Card>
        </Col>
      </Row>
    </div>
  );
}
