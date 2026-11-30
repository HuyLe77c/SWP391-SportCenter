import { useMemo, useState } from 'react';
import { Button, Card, Input, Select, Table, Tag } from 'antd';
import { Download, Search } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { exportToCsv } from '@/utils/format';

const MODULE_COLORS = {
  Users: 'blue',
  Membership: 'green',
  Schedule: 'purple',
  Payment: 'gold',
  Permission: 'volcano',
};

export default function ManagerAuditLogsPage() {
  const { auditLogs } = useData();
  const [moduleFilter, setModuleFilter] = useState('ALL');
  const [keyword, setKeyword] = useState('');

  const filtered = useMemo(() => {
    return auditLogs.filter((log) => {
      if (moduleFilter !== 'ALL' && log.module !== moduleFilter) return false;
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
  }, [auditLogs, moduleFilter, keyword]);

  const handleExport = () => {
    exportToCsv(
      'sporthub-audit-logs.csv',
      ['Thời gian', 'Người thực hiện', 'Phân hệ', 'Hành động', 'Chi tiết'],
      filtered.map((l) => [l.timestamp, l.actor, l.module, l.action, l.detail])
    );
  };

  const columns = [
    {
      title: 'Thời gian',
      dataIndex: 'timestamp',
      key: 'timestamp',
      width: 170,
      render: (t) => <span className="font-mono text-xs text-slate-600">{t}</span>,
    },
    {
      title: 'Người thực hiện',
      dataIndex: 'actor',
      key: 'actor',
      width: 220,
      render: (a) => <span className="font-medium text-slate-800">{a}</span>,
    },
    {
      title: 'Phân hệ',
      dataIndex: 'module',
      key: 'module',
      width: 130,
      render: (m) => <Tag color={MODULE_COLORS[m] || 'default'}>{m}</Tag>,
    },
    {
      title: 'Hành động',
      dataIndex: 'action',
      key: 'action',
      render: (a) => <span className="font-semibold text-slate-900">{a}</span>,
    },
    {
      title: 'Chi tiết thay đổi',
      dataIndex: 'detail',
      key: 'detail',
      render: (d) => <span className="text-xs text-slate-500">{d || '—'}</span>,
    },
  ];

  return (
    <div>
      <PageHeader
        title="Lịch sử thao tác hệ thống (Audit Logs)"
        subtitle="Tự động ghi nhận mọi thao tác quan trọng về tài khoản, gói tập, lịch học, phân quyền và thanh toán"
        extra={
          <Button icon={<Download className="h-4 w-4" />} onClick={handleExport}>
            Xuất CSV
          </Button>
        }
      />

      <Card className="rounded-2xl border-slate-200/80 shadow-sm">
        <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <Input
            allowClear
            prefix={<Search className="h-4 w-4 text-slate-400" />}
            placeholder="Tìm theo người thực hiện, hành động hoặc nội dung..."
            value={keyword}
            onChange={(e) => setKeyword(e.target.value)}
            className="sm:max-w-md"
          />
          <Select
            value={moduleFilter}
            onChange={setModuleFilter}
            style={{ width: 200 }}
            options={[
              { value: 'ALL', label: 'Tất cả phân hệ' },
              { value: 'Users', label: 'Users (Tài khoản)' },
              { value: 'Membership', label: 'Membership (Gói tập)' },
              { value: 'Schedule', label: 'Schedule (Lớp & Lịch)' },
              { value: 'Payment', label: 'Payment (Thanh toán)' },
              { value: 'Permission', label: 'Permission (Phân quyền)' },
            ]}
          />
        </div>

        <Table
          rowKey="id"
          columns={columns}
          dataSource={filtered}
          pagination={{ pageSize: 10, showTotal: (t) => `Tổng ${t} bản ghi` }}
          scroll={{ x: 860 }}
        />
      </Card>
    </div>
  );
}
