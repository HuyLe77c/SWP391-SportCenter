import { useMemo, useState } from 'react';
import { Button, Card, Input, Select, Table, Tag } from 'antd';
import dayjs from 'dayjs';
import { Download, Search } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import DateRangeFilter from '@/components/common/DateRangeFilter';
import { useData } from '@/contexts/DataContext';
import { exportToCsv } from '@/utils/format';
import { notify } from '@/utils/notify';
import { AUDIT_MODULE_LABELS_VI } from '@/utils/viTranslator';

const MODULE_COLORS = {
  Users: 'blue',
  Membership: 'green',
  Schedule: 'purple',
  Payment: 'gold',
  Permission: 'volcano',
  Training: 'cyan',
  Support: 'geekblue',
};

export default function ManagerAuditLogsPage() {
  const { collectionErrors = [], refreshFromApi, auditLogs } = useData();
  const [moduleFilter, setModuleFilter] = useState('ALL');
  const [keyword, setKeyword] = useState('');
  const [dateRange, setDateRange] = useState(null);

  const filtered = useMemo(() => {
    return auditLogs.filter((log) => {
      if (moduleFilter !== 'ALL' && log.module !== moduleFilter) return false;
      const start = dateRange?.[0];
      const end = dateRange?.[1];
      if (start || end) {
        const d = dayjs(log.timestamp);
        if (!d.isValid()) return false;
        if (start && d.isBefore(start, 'day')) return false;
        if (end && d.isAfter(end, 'day')) return false;
      }
      if (keyword.trim()) {
        const q = keyword.trim().toLowerCase();
        const hit =
          log.actor?.toLowerCase().includes(q) ||
          log.action?.toLowerCase().includes(q) ||
          log.detail?.toLowerCase().includes(q);
        if (!hit) return false;
      }
      return true;
    });
  }, [auditLogs, moduleFilter, dateRange, keyword]);

  const handleExport = () => {
    exportToCsv(
      `SportHub_Nhat-ky-hoat-dong_${dayjs().format('YYYY-MM-DD_HHmm')}.csv`,
      ['STT', 'Thời gian', 'Người thực hiện', 'Phân hệ', 'Hành động', 'Chi tiết'],
      filtered.map((l, i) => [i + 1, l.timestamp, l.actor, AUDIT_MODULE_LABELS_VI[l.module] || l.module, l.action, l.detail])
    );
    notify.success(`Đã xuất ${filtered.length} bản ghi lịch sử thao tác ra file CSV!`);
  };

  const columns = [
    {
      title: 'Thời gian',
      dataIndex: 'timestamp',
      key: 'timestamp',
      width: 140,
      render: (t) => <span className="font-mono text-xs text-slate-600">{t}</span>,
    },
    {
      title: 'Người thực hiện',
      dataIndex: 'actor',
      key: 'actor',
      width: 195,
      render: (a) => <span className="text-sm font-medium text-slate-800">{a}</span>,
    },
    {
      title: 'Phân hệ',
      dataIndex: 'module',
      key: 'module',
      width: 110,
      render: (m) => <Tag color={MODULE_COLORS[m] || 'default'}>{AUDIT_MODULE_LABELS_VI[m] || m}</Tag>,
    },
    {
      title: 'Hành động & Chi tiết thay đổi',
      dataIndex: 'action',
      key: 'action',
      render: (action, record) => (
        <div>
          <p className="font-semibold text-slate-900">{action}</p>
          {record.detail && (
            <p className="mt-0.5 text-xs text-slate-500">
              {record.detail}
            </p>
          )}
        </div>
      ),
    },
  ];

  if (["auditLogs"].some(key => collectionErrors.includes(key))) {
    return <div role="alert">Không tải đủ dữ liệu. <Button onClick={() => refreshFromApi()}>Thử lại</Button></div>;
  }

  return (
    <div>
      <PageHeader
        title="Lịch sử thao tác hệ thống"
        subtitle="Tự động ghi nhận mọi thao tác quan trọng về tài khoản, gói tập, lịch học, phân quyền và thanh toán"
        extra={
          <Button type="primary" ghost icon={<Download className="h-4 w-4" />} disabled={!filtered.length} onClick={handleExport}>
            Xuất CSV
          </Button>
        }
      />

      <Card className="rounded-2xl border-slate-200/80 shadow-sm">
        <div className="mb-4 flex flex-col gap-3 lg:flex-row lg:items-center">
          <Input
            allowClear
            prefix={<Search className="h-4 w-4 text-slate-400" />}
            placeholder="Tìm theo người thực hiện, hành động hoặc nội dung..."
            value={keyword}
            onChange={(e) => setKeyword(e.target.value)}
            className="flex-1"
          />
          <DateRangeFilter value={dateRange} onChange={setDateRange} />
          <Select
            value={moduleFilter}
            onChange={setModuleFilter}
            style={{ width: 195 }}
            options={[
              { value: 'ALL', label: 'Tất cả phân hệ' },
              { value: 'Users', label: 'Tài khoản' },
              { value: 'Membership', label: 'Gói tập' },
              { value: 'Schedule', label: 'Lớp & Lịch' },
              { value: 'Payment', label: 'Thanh toán' },
              { value: 'Permission', label: 'Phân quyền' },
              { value: 'Training', label: 'Huấn luyện' },
              { value: 'Support', label: 'Hỗ trợ' },
            ]}
          />
        </div>

        <Table
          rowKey="id"
          columns={columns}
          dataSource={filtered}
          pagination={{ pageSize: 10, showSizeChanger: false, simple: true }}
          scroll={{ x: 'max-content' }}
        />
      </Card>
    </div>
  );
}
