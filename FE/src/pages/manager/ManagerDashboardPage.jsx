import { centreTime } from '@/utils/centreTime';
import { useEffect, useMemo, useState } from 'react';
import { Button, Card, Col, Row, Segmented, Spin, Table, Tag } from 'antd';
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
import DateRangeFilter from '@/components/common/DateRangeFilter';
import { useData } from '@/contexts/DataContext';
import { useTheme } from '@/contexts/ThemeContext';
import { reportsApi } from '@/api';
import { mapRevenueReportToSeries } from '@/api/mappers';
import { ENV } from '@/config/env';
import { ROLES } from '@/constants/roles';
import { exportToCsv, formatVND } from '@/utils/format';
import { notify } from '@/utils/notify';

export default function ManagerDashboardPage() {
  const { users, packages, classes, transactions, revenueSeries, collectionErrors = [] } = useData();
  const { isDark } = useTheme();
  const [period, setPeriod] = useState('6M');
  const [dateRange, setDateRange] = useState(null);
  const [liveReports, setLiveReports] = useState(null);
  const [reportsLoading, setReportsLoading] = useState(false);

  const reportWindow = useMemo(() => {
    if (dateRange?.[0] && dateRange?.[1]) {
      return {
        from: dateRange[0].format('YYYY-MM-DD'),
        to: dateRange[1].format('YYYY-MM-DD'),
      };
    }
    const today = dayjs(centreTime(new Date()));
    const start =
      period === '1M'
        ? today.startOf('month')
        : period === '3M'
          ? today.subtract(3, 'month').startOf('day')
          : today.subtract(6, 'month').startOf('day');
    return {
      from: start.format('YYYY-MM-DD'),
      to: today.format('YYYY-MM-DD'),
    };
  }, [dateRange, period]);

  useEffect(() => {
    if (ENV.USE_MOCK) return undefined;
    let cancelled = false;
    setReportsLoading(true);
    setLiveReports(null);
    Promise.allSettled([
      reportsApi.getDashboard(reportWindow),
      reportsApi.getRevenueReport(reportWindow),
      reportsApi.getClassesReport(reportWindow),
      reportsApi.getMembersReport(reportWindow),
    ])
      .then(([dashRes, revRes, clsRes, memRes]) => {
        if (cancelled) return;
        setLiveReports({
          period: reportWindow,
          dashboard: dashRes.status === 'fulfilled' ? dashRes.value : null,
          revenue: revRes.status === 'fulfilled' ? revRes.value : null,
          classes: clsRes.status === 'fulfilled' ? clsRes.value : null,
          members: memRes.status === 'fulfilled' ? memRes.value : null,
        });
      })
      .finally(() => {
        if (!cancelled) setReportsLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [reportWindow]);

  const chartPalette = isDark
    ? {
        grid: '#1E2330',
        axis: '#9CA3AF',
        primary: '#F9FAFB',
        accent: '#2DD4BF',
        enrolledBar: '#14B8A6',
        mutedBar: '#64748B',
        legendText: '#E5E7EB',
        pie: ['#2DD4BF', '#60A5FA', '#A78BFA', '#FBBF24'],
        tooltipStyle: {
          backgroundColor: '#171B24',
          borderColor: '#2B3142',
          color: '#F3F4F6',
          borderRadius: 8,
        },
        tooltipItemStyle: { color: '#F3F4F6', fontWeight: 500 },
        tooltipLabelStyle: { color: '#9CA3AF', marginBottom: 4 },
      }
    : {
        grid: '#F1F3F5',
        axis: '#6B7280',
        primary: '#111827',
        accent: '#0F766E',
        enrolledBar: '#0F766E',
        mutedBar: '#CBD5E1',
        legendText: '#374151',
        pie: ['#111827', '#0F766E', '#475569', '#B45309'],
        tooltipStyle: {
          backgroundColor: '#FFFFFF',
          borderColor: '#E5E7EB',
          color: '#111827',
          borderRadius: 8,
        },
        tooltipItemStyle: { color: '#111827', fontWeight: 500 },
        tooltipLabelStyle: { color: '#4B5563', marginBottom: 4 },
      };

  const chartSeries = useMemo(() => {
    if (!ENV.USE_MOCK && liveReports?.revenue) {
      return mapRevenueReportToSeries(liveReports.revenue);
    }
    if (period === '1M') return revenueSeries.slice(-1);
    if (period === '3M') return revenueSeries.slice(-3);
    return revenueSeries;
  }, [liveReports, revenueSeries, period]);

  const filteredTransactions = useMemo(() => transactions.filter((t) => {
    const date = t.createdAt?.slice(0, 10);
    return date >= reportWindow.from && date <= reportWindow.to;
  }), [transactions, reportWindow]);

  const unavailable = !ENV.USE_MOCK && (
    !Array.isArray(liveReports?.revenue?.rows) ||
    liveReports?.period !== reportWindow || !liveReports.dashboard || !liveReports.revenue ||
    !liveReports.classes || !liveReports.members || collectionErrors.includes('payments') ||
    collectionErrors.includes('plans')
  );

  const totalRevenueInPeriod =
    !ENV.USE_MOCK && liveReports?.revenue
      ? Number(liveReports.revenue.collectedAmount || 0)
      : !ENV.USE_MOCK && liveReports?.dashboard?.revenue
        ? Number(liveReports.dashboard.revenue.collectedAmount || 0)
        : chartSeries.reduce((sum, item) => sum + Number(item.revenue || 0), 0);

  const succeededPaymentCount =
    !ENV.USE_MOCK && liveReports?.revenue
      ? Number(liveReports.revenue.succeededCount || 0)
      : filteredTransactions.filter((t) => t.status === 'Paid').length;

  const memberCount =
    !ENV.USE_MOCK && liveReports?.members
      ? Number(liveReports.members.totalMembers || 0)
      : users.filter((u) => u.role === ROLES.MEMBER).length;
  const newMembersInPeriod =
    !ENV.USE_MOCK && liveReports?.members ? Number(liveReports.members.newMembers || 0) : null;
  const activeMembersByPackages =
    !ENV.USE_MOCK && liveReports?.dashboard?.memberships
      ? Number(liveReports.dashboard.memberships.active || 0)
      : packages.reduce((s, p) => s + (p.activeMembers || 0), 0);

  const totalCapacity =
    !ENV.USE_MOCK && liveReports?.classes
      ? Number(liveReports.classes.capacity || 0)
      : classes.reduce((s, c) => s + (c.capacity || 0), 0);
  const totalEnrolled =
    !ENV.USE_MOCK && liveReports?.classes
      ? Number(liveReports.classes.confirmedBookings || 0)
      : classes.reduce((s, c) => s + (c.enrolled || 0), 0);
  const totalSessionsCount =
    !ENV.USE_MOCK && liveReports?.classes
      ? Number(liveReports.classes.totalSessions || 0)
      : classes.length;
  const occupancyRate =
    !ENV.USE_MOCK && liveReports?.classes
      ? Math.round(Number(liveReports.classes.occupancyRate || 0))
      : totalCapacity > 0
        ? Math.round((totalEnrolled / totalCapacity) * 100)
        : 0;

  const classOccupancyData = useMemo(() => {
    if (!ENV.USE_MOCK) {
      if (!Array.isArray(liveReports?.classes?.byClass)) return [];
      return liveReports.classes.byClass.map((c) => ({
        name: c.className.length > 18 ? `${c.className.slice(0, 18)}…` : c.className,
        enrolled: Number(c.confirmedBookings || 0),
        remaining: Math.max(0, Number(c.capacity || 0) - Number(c.confirmedBookings || 0)),
      }));
    }
    return classes.map((c) => ({
      name: c.name.length > 18 ? `${c.name.slice(0, 18)}…` : c.name,
      enrolled: c.enrolled,
      remaining: Math.max(0, c.capacity - c.enrolled),
    }));
  }, [liveReports, classes]);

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
    const report = liveReports?.revenue;
    if (!ENV.USE_MOCK && !Array.isArray(report?.rows)) {
      notify.error('Chưa tải được báo cáo doanh thu. Vui lòng thử lại.');
      return;
    }
    const rows = ENV.USE_MOCK
      ? chartSeries.map((r) => [r.month, r.revenue, r.members, r.bookings])
      : report.rows.map((r) => [r.date, r.salesCount, r.salesAmount, r.succeededCount, r.collectedAmount]);
    if (!rows.length) {
      notify.info('Không có dữ liệu trong kỳ đã chọn.');
      return;
    }
    exportToCsv(
      `SportHub_Doanh-thu_${reportWindow.from}_${reportWindow.to}.csv`,
      ENV.USE_MOCK
        ? ['Tháng', 'Doanh thu (VND)', 'Số hội viên', 'Lượt đăng ký lớp']
        : ['Ngày', 'Số đơn phát sinh', 'Doanh số theo ngày tạo đơn (VND)', 'Số giao dịch thành công', 'Thực thu theo ngày thanh toán (VND)'],
      rows
    );
    notify.success(`Đã xuất báo cáo doanh thu gồm ${rows.length} dòng.`);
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
      render: (status) => {
        const statusMap = {
          Paid: { label: 'Đã thanh toán', color: 'green' },
          Pending: { label: 'Chờ thanh toán', color: 'gold' },
          Failed: { label: 'Thất bại', color: 'red' },
          Expired: { label: 'Hết hạn', color: 'default' },
          Cancelled: { label: 'Đã hủy', color: 'default' },
        };
        const meta = statusMap[status] || { label: status || 'Chưa xác định', color: 'default' };
        return <Tag color={meta.color}>{meta.label}</Tag>;
      },
    },
  ];

  return (
    <div>
      <PageHeader
        title="Tổng quan Trung tâm & Báo cáo Thống kê"
        subtitle="Báo cáo số lượng thành viên, tình trạng đăng ký lớp và doanh thu theo thời gian"
        extra={
          <Button type="primary" icon={<Download className="h-4 w-4" />} disabled={reportsLoading || unavailable} onClick={handleExportReport}>
            Xuất báo cáo CSV
          </Button>
        }
      />

      {/* Thanh bộ lọc thời gian cân đối, không bị rớt dòng */}
      <div className="mb-5 flex flex-col justify-between gap-3 rounded-xl border border-[#E5E7EB] bg-white px-4 py-3 shadow-[0_1px_2px_rgba(16,24,40,0.04)] dark:border-[#242938] dark:bg-[#11141B] md:flex-row md:items-center">
        <DateRangeFilter value={dateRange} onChange={setDateRange} />
        <div className="flex items-center gap-2">
          <span className="text-xs font-medium text-[#6B7280] dark:text-[#9CA3AF]">Kỳ biểu đồ:</span>
          <Segmented
            value={period}
            onChange={(val) => {
              setDateRange(null);
              setPeriod(val);
            }}
            options={[
              { value: '1M', label: 'Tháng này' },
              { value: '3M', label: '3 tháng' },
              { value: '6M', label: '6 tháng' },
            ]}
          />
          {reportsLoading && <Spin size="small" />}
        </div>
      </div>

      {unavailable ? (
        reportsLoading ? <Spin /> : <div role="alert">Chưa tải đủ báo cáo trong kỳ. Vui lòng chọn lại kỳ hoặc tải lại trang.</div>
      ) : <>
      {/* KPI Row */}
      <div className="mb-6 grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          title="Thực thu trong kỳ"
          value={formatVND(totalRevenueInPeriod)}
          subtitle={`${succeededPaymentCount} giao dịch đã thanh toán (${reportWindow.from} → ${reportWindow.to})`}
          icon={TrendingUp}
          accent="emerald"
        />
        <StatCard
          title="Số gói đang hoạt động"
          value={activeMembersByPackages}
          subtitle={
            newMembersInPeriod !== null
              ? `${memberCount} hội viên tổng · +${newMembersInPeriod} mới trong kỳ`
              : `${memberCount} tài khoản chi tiết trong danh sách`
          }
          icon={Users}
          accent="blue"
        />
        <StatCard
          title="Tỷ lệ lấp đầy lớp học"
          value={`${occupancyRate}%`}
          subtitle={`${totalEnrolled}/${totalCapacity} chỗ trên ${totalSessionsCount} buổi học`}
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
            title={<span className="font-bold text-slate-800">Thực thu theo thời gian</span>}
            className="rounded-2xl border-slate-200/80 shadow-sm"
          >
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <AreaChart data={chartSeries}>
                  <defs>
                    <linearGradient id="revGrad" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="5%" stopColor={chartPalette.accent} stopOpacity={0.28} />
                      <stop offset="95%" stopColor={chartPalette.accent} stopOpacity={0} />
                    </linearGradient>
                  </defs>
                  <CartesianGrid strokeDasharray="3 3" stroke={chartPalette.grid} vertical={false} />
                  <XAxis dataKey="month" stroke={chartPalette.axis} fontSize={12} tickLine={false} axisLine={false} />
                  <YAxis
                    stroke={chartPalette.axis}
                    fontSize={12}
                    tickLine={false}
                    axisLine={false}
                    tickFormatter={(v) =>
                      v === 0
                        ? '0đ'
                        : v >= 1000000
                          ? `${(v / 1000000).toFixed(1).replace(/\.0$/, '')}tr`
                          : `${Math.round(v / 1000)}k`
                    }
                  />
                  <Tooltip
                    formatter={(val) => formatVND(val)}
                    contentStyle={chartPalette.tooltipStyle}
                    itemStyle={chartPalette.tooltipItemStyle}
                    labelStyle={chartPalette.tooltipLabelStyle}
                  />
                  <Area
                    type="monotone"
                    dataKey="revenue"
                    name="Doanh thu"
                    stroke={chartPalette.accent}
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
            title={<span className="font-bold text-slate-800">{ENV.USE_MOCK ? 'Thành viên và lượt đăng ký lớp' : 'Giao dịch thành công và đơn hàng phát sinh'}</span>}
            className="rounded-2xl border-slate-200/80 shadow-sm"
          >
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <LineChart data={chartSeries}>
                  <CartesianGrid strokeDasharray="3 3" stroke={chartPalette.grid} vertical={false} />
                  <XAxis dataKey="month" stroke={chartPalette.axis} fontSize={12} tickLine={false} axisLine={false} />
                  <YAxis stroke={chartPalette.axis} fontSize={12} tickLine={false} axisLine={false} />
                  <Tooltip
                    contentStyle={chartPalette.tooltipStyle}
                    itemStyle={chartPalette.tooltipItemStyle}
                    labelStyle={chartPalette.tooltipLabelStyle}
                  />
                  <Legend wrapperStyle={{ fontSize: 12 }} />
                  <Line
                    type="monotone"
                    dataKey="members"
                    name={ENV.USE_MOCK ? 'Số lượng thành viên' : 'Giao dịch thành công'}
                    stroke={chartPalette.primary}
                    strokeWidth={2.25}
                    dot={{ r: 3.5, fill: chartPalette.primary }}
                  />
                  <Line
                    type="monotone"
                    dataKey="bookings"
                    name={ENV.USE_MOCK ? 'Lượt đăng ký lớp' : 'Đơn hàng phát sinh'}
                    stroke={chartPalette.accent}
                    strokeWidth={2.25}
                    dot={{ r: 3.5, fill: chartPalette.accent }}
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
                  <CartesianGrid strokeDasharray="3 3" stroke={chartPalette.grid} horizontal={false} />
                  <XAxis type="number" stroke={chartPalette.axis} fontSize={12} tickLine={false} axisLine={false} />
                  <YAxis type="category" dataKey="name" width={145} stroke={chartPalette.axis} fontSize={11.5} tickLine={false} axisLine={false} />
                  <Tooltip
                    contentStyle={chartPalette.tooltipStyle}
                    itemStyle={chartPalette.tooltipItemStyle}
                    labelStyle={chartPalette.tooltipLabelStyle}
                    cursor={{ fill: isDark ? 'rgba(255,255,255,0.04)' : 'rgba(17,24,39,0.04)' }}
                  />
                  <Legend
                    formatter={(value) => (
                      <span style={{ color: chartPalette.legendText, fontSize: 12.5 }}>{value}</span>
                    )}
                  />
                  <Bar dataKey="enrolled" name="Đã đăng ký" stackId="a" fill={chartPalette.enrolledBar} radius={[4, 0, 0, 4]} barSize={18} />
                  <Bar dataKey="remaining" name="Còn trống" stackId="a" fill={chartPalette.mutedBar} radius={[0, 4, 4, 0]} barSize={18} />
                </BarChart>
              </ResponsiveContainer>
            </div>
          </Card>
        </Col>

        <Col xs={24} lg={10}>
          <Card
            title={<span className="font-bold text-slate-800">Cơ cấu hội viên theo gói hiện tại</span>}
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
                      <Cell key={idx} fill={chartPalette.pie[idx % chartPalette.pie.length]} />
                    ))}
                  </Pie>
                  <Tooltip
                    formatter={(val) => `${val} hội viên`}
                    contentStyle={chartPalette.tooltipStyle}
                    itemStyle={chartPalette.tooltipItemStyle}
                    labelStyle={chartPalette.tooltipLabelStyle}
                  />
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
          dataSource={filteredTransactions}
          pagination={{ pageSize: 6, showSizeChanger: false, simple: true }}
          scroll={{ x: 'max-content' }}
        />
      </Card>
      </>}
    </div>
  );
}
