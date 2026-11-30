import { Card, Tag, List } from 'antd';
import { CheckCircle2, Wrench } from 'lucide-react';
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
            <Tag color={owner === 'FE1' ? 'green' : 'orange'} className="m-0 px-3 py-0.5 text-xs font-semibold">
              Phụ trách: {owner === 'FE1' ? 'FE1 (Bạn)' : 'FE2 (Đồng đội)'}
            </Tag>
            <Tag color="blue" className="m-0 px-3 py-0.5 text-xs font-semibold">
              {flow}
            </Tag>
            <Tag className="m-0 px-3 py-0.5 text-xs">Hạn: {deadline}</Tag>
          </div>
        }
      />

      <Card className="rounded-2xl border-slate-200 shadow-sm">
        <div className="mb-4 flex items-center gap-3 text-slate-700">
          <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-slate-100 text-slate-600">
            <Wrench className="h-5 w-5" />
          </div>
          <div>
            <h3 className="text-base font-semibold text-slate-900">Màn hình đã được định tuyến sẵn</h3>
            <p className="text-xs text-slate-500">
              Các chức năng cần hoàn thiện cho màn hình này theo đúng yêu cầu đề bài:
            </p>
          </div>
        </div>

        <List
          dataSource={tasks}
          renderItem={(item) => (
            <List.Item className="border-slate-100 px-0 py-2.5">
              <div className="flex items-center gap-2.5 text-sm text-slate-700">
                <CheckCircle2 className="h-4 w-4 shrink-0 text-emerald-500" />
                <span>{item}</span>
              </div>
            </List.Item>
          )}
        />
      </Card>
    </div>
  );
}
