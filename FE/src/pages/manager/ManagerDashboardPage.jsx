import { useMemo, useState } from 'react';
import { Button, Card, Col, DatePicker, Row, Segmented, Table, Tag } from 'antd';
import dayjs from 'dayjs';
import {
  Area,
  AreaChart,
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  Legend,
  Line,
  LineChart,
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
import { notify } from '@/utils/notify';

const { RangePicker } = DatePicker;
const PIE_COLORS = ['#111827', '#0F766E', '#475569', '#B45309'];

export default function ManagerDashboardPage() {
  const { users, packages, classes, transactions, revenueSeries } = useData();
  const [period, setPeriod] = useState('6M');
  const [dateRange, setDateRange] = useState(null);

  const chartSeries = useMemo(() => {
    if (period === '3M') return revenueSeries.slice(-3);
    return revenueSeries;
  }, [revenueSeries, period]);

  const filteredTransactions = useMemo(() => {
    if (!dateRange || !dateRange[0] || !dateRange[1]) return transactions;
    const [start, end] = dateRange;
    return transactions.filter((t) => {
      const d = dayjs(t.createdAt);
      return d.isValid() && !d.isBefore(start, 'day') && !d.isAfter(end, 'day');
    });
  }, [transactions, dateRange]);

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
    notify.success(`Đã xuất file báo cáo sporthub-report-${period}.csv thành công!`);
  };

  const txColumns = [
    {
      title: 'Mã hóa đơn',
      dataIndex: 'id',
      key: 'id',
      render: (v) => <span className="font-mono text-xs font-bold">{v}</span>,
    },
    { title: 'Thành viên', dataIndex: 'memberName', key: 'memberName' },
    { title: 'Nội dung', dataIndex: 'itemName', key: 'itemName', ellipsis: true },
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
        subtitle="Báo cáo số lượng thành viên, tình trạng đăng ký lớp và doanh thu theo thời gian"
        extra={
          <div className="flex flex-wrap items-center gap-2">
            <RangePicker
              format="DD/MM/YYYY"
              placeholder={['Từ ngày', 'Đến ngày']}
              value={dateRange}
              onChange={setDateRange}
              allowClear
            />
            <Segmented
              value={period}
              onChange={setPeriod}
              options={[
                { value: '3M', label: '3 tháng' },
                { value: '6M', label: '6 tháng' },
              ]}
            />
            <Button type="primary" ghost icon={<Download className="h-4 w-4" />} onClick={handleExportReport}>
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
          title="Giao dịch trong kỳ lọc"
          value={filteredTransactions.length}
          subtitle={`${filteredTransactions.filter((t) => t.status === 'Paid').length} giao dịch đã thanh toán`}
          icon={CreditCard}
          accent="amber"
        />
      </div>

      {/* Charts Row 1: Doanh thu & Tăng trưởng Thành viên theo thời gian */}
      <Row gutter={[16, 16]} className="mb-6">
        <Col xs={24} lg={12}>
          <Card
            title={<span className="font-bold text-slate-800">Doanh thu theo thời gian</span>}
            className="rounded-2xl border-slate-200/80 shadow-sm"
          >
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <AreaChart data={chartSeries}>
                  <defs>
                    <linearGradient id="revGrad" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="5%" stopColor="#0F766E" stopOpacity={0.22} />
                      <stop offset="95%" stopColor="#0F766E" stopOpacity={0} />
                    </linearGradient>
                  </defs>
                  <CartesianGrid strokeDasharray="3 3" stroke="#f1f3f5" vertical={false} />
                  <XAxis dataKey="month" stroke="#6b7280" fontSize={12} tickLine={false} axisLine={false} />
                  <YAxis
                    stroke="#6b7280"
                    fontSize={12}
                    tickLine={false}
                    axisLine={false}
                    tickFormatter={(v) => `${(v / 1000000).toFixed(0)}tr`}
                  />
                  <Tooltip formatter={(val) => formatVND(val)} />
                  <Area
                    type="monotone"
                    dataKey="revenue"
                    name="Doanh thu"
                    stroke="#0F766E"
                    strokeWidth={2.25}
                    fillOpacity={1}
                    fill="url(#revGrad)"
                  />
                </AreaChart>
              </ResponsiveContainer>
            </div>
          </Card>
        </Col>

        <Col xs={24} lg={12}>
          <Card
            title={<span className="font-bold text-slate-800">Số lượng thành viên & Lượt đăng ký lớp theo thời gian</span>}
            className="rounded-2xl border-slate-200/80 shadow-sm"
          >
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <LineChart data={chartSeries}>
                  <CartesianGrid strokeDasharray="3 3" stroke="#f1f3f5" vertical={false} />
                  <XAxis dataKey="month" stroke="#6b7280" fontSize={12} tickLine={false} axisLine={false} />
                  <YAxis stroke="#6b7280" fontSize={12} tickLine={false} axisLine={false} />
                  <Tooltip />
                  <Legend wrapperStyle={{ fontSize: 12 }} />
                  <Line
                    type="monotone"
                    dataKey="members"
                    name="Số lượng thành viên"
                    stroke="#111827"
                    strokeWidth={2.25}
                    dot={{ r: 3.5, fill: '#111827' }}
                  />
                  <Line
                    type="monotone"
                    dataKey="bookings"
                    name="Lượt đăng ký lớp"
                    stroke="#0F766E"
                    strokeWidth={2.25}
                    dot={{ r: 3.5, fill: '#0F766E' }}
                  />
                </LineChart>
              </ResponsiveContainer>
            </div>
          </Card>
        </Col>
      </Row>

      {/* Charts Row 2: Tình trạng lớp + Cơ cấu gói tập */}
      <Row gutter={[16, 16]} className="mb-6">
        <Col xs={24} lg={14}>
          <Card
            title={<span className="font-bold text-slate-800">Tình trạng đăng ký từng lớp học</span>}
            className="rounded-2xl border-slate-200/80 shadow-sm"
          >
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <BarChart data={classOccupancyData} layout="vertical" margin={{ left: 10 }}>
                  <CartesianGrid strokeDasharray="3 3" stroke="#f1f3f5" horizontal={false} />
                  <XAxis type="number" stroke="#6b7280" fontSize={12} tickLine={false} axisLine={false} />
                  <YAxis type="category" dataKey="name" width={135} stroke="#374151" fontSize={11.5} tickLine={false} axisLine={false} />
                  <Tooltip />
                  <Legend />
                  <Bar dataKey="enrolled" name="Đã đăng ký" stackId="a" fill="#111827" barSize={18} />
                  <Bar dataKey="remaining" name="Còn trống" stackId="a" fill="#E5E7EB" radius={[0, 4, 4, 0]} barSize={18} />
                </BarChart>
              </ResponsiveContainer>
            </div>
          </Card>
        </Col>

        <Col xs={24} lg={10}>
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
                    outerRadius={86}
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

      {/* Recent Transactions */}
      <Card
        title={<span className="font-bold text-slate-800">Giao dịch thanh toán gần nhất</span>}
        className="rounded-2xl border-slate-200/80 shadow-sm"
      >
        <Table
          rowKey="id"
          columns={txColumns}
          dataSource={filteredTransactions.slice(0, 6)}
          pagination={false}
          scroll={{ x: 'max-content' }}
        />
      </Card>
    </div>
  );
}
