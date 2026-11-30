export default function StatCard({ title, value, subtitle, icon: Icon, accent = 'emerald' }) {
  const dotMap = {
    emerald: 'bg-[#0F766E]',
    blue: 'bg-[#0369A1]',
    indigo: 'bg-[#111827]',
    amber: 'bg-[#B45309]',
    rose: 'bg-[#BE123C]',
  };

  return (
    <div className="rounded-xl border border-[#E5E7EB] bg-white p-5 shadow-[0_1px_2px_rgba(16,24,40,0.04)] transition hover:border-[#D1D5DB]">
      <div className="flex items-center justify-between gap-2">
        <p className="text-[12.5px] font-medium text-[#6B7280]">{title}</p>
        {Icon && <Icon className="h-4 w-4 shrink-0 text-[#9CA3AF]" strokeWidth={1.75} />}
      </div>
      <p className="tabular-nums mt-2.5 text-[26px] font-bold tracking-[-0.025em] text-[#111827] leading-none">
        {value}
      </p>
      {subtitle && (
        <div className="mt-2.5 flex items-center gap-1.5 text-[12px] text-[#6B7280]">
          <span className={`inline-block h-1.5 w-1.5 shrink-0 rounded-full ${dotMap[accent] || dotMap.emerald}`} />
          <span className="truncate">{subtitle}</span>
        </div>
      )}
    </div>
  );
}
