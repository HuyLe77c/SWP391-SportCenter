import { Card, List, Tag } from 'antd';
import { CheckCircle2, Layers } from 'lucide-react';
import PageHeader from './PageHeader';

export default function ModulePlaceholder({
  title,
  subtitle,
  owner = 'FE1',
  flow = 'Flow 1',
  deadline = 'Tuần 1',
  tasks = [],
}) {
  return (
    <div>
      <PageHeader
        title={title}
        subtitle={subtitle}
        extra={
          <div className="flex items-center gap-2">
            <Tag className="m-0 border-[#E5E7EB] bg-[#F9FAFB] px-2.5 py-0.5 text-xs font-medium text-[#374151]">
              Phân công: {owner === 'FE1' ? 'FE1' : 'FE2'}
            </Tag>
            <Tag className="m-0 border-[#E5E7EB] bg-[#F9FAFB] px-2.5 py-0.5 text-xs font-medium text-[#374151]">
              {flow} · {deadline}
            </Tag>
          </div>
        }
      />

      <Card>
        <div className="mb-4 flex items-center gap-3">
          <div className="flex h-9 w-9 items-center justify-center rounded-lg border border-[#E5E7EB] bg-[#F9FAFB] text-[#374151] dark:border-[#242938] dark:bg-[#161A24] dark:text-[#D1D5DB]">
            <Layers className="h-4 w-4" />
          </div>
          <div>
            <h3 className="text-sm font-semibold text-[#111827] dark:text-[#F3F4F6]">Phân hệ đang chờ triển khai giao diện</h3>
            <p className="text-xs text-[#6B7280] dark:text-[#9CA3AF]">
              Danh sách hạng mục chức năng cần hoàn thiện cho màn hình này:
            </p>
          </div>
        </div>

        <List
          dataSource={tasks}
          renderItem={(item) => (
            <List.Item className="border-[#F1F3F5] px-0 py-2.5 dark:border-[#1E2330]">
              <div className="flex items-center gap-2.5 text-[13.5px] text-[#374151] dark:text-[#D1D5DB]">
                <CheckCircle2 className="h-4 w-4 shrink-0 text-[#0F766E] dark:text-[#2DD4BF]" />
                <span>{item}</span>
              </div>
            </List.Item>
          )}
        />
      </Card>
    </div>
  );
}
