export default function StatCard({ title, value, subtitle, icon: Icon, accent = 'emerald' }) {
  const dotMap = {
    emerald: 'bg-[#0F766E] dark:bg-[#2DD4BF]',
    blue: 'bg-[#0369A1] dark:bg-[#38BDF8]',
    indigo: 'bg-[#111827] dark:bg-[#E5E7EB]',
    amber: 'bg-[#B45309] dark:bg-[#FBBF24]',
    rose: 'bg-[#BE123C] dark:bg-[#FB7185]',
  };

  return (
    <div className="rounded-xl border border-[#E5E7EB] bg-white p-5 shadow-[0_1px_2px_rgba(16,24,40,0.04)] transition hover:border-[#99F6E4] hover:shadow-sm dark:border-[#242938] dark:bg-[#11141B] dark:hover:border-[#2DD4BF]/40">
      <div className="flex items-center justify-between gap-2">
        <p className="text-[12.5px] font-medium text-[#6B7280] dark:text-[#9CA3AF]">{title}</p>
        {Icon && (
          <div className="flex h-7 w-7 shrink-0 items-center justify-center rounded-lg bg-[#F0FDF9] text-[#0F766E] dark:bg-[#0F766E]/20 dark:text-[#2DD4BF]">
            <Icon className="h-3.5 w-3.5" strokeWidth={2} />
          </div>
        )}
      </div>
      <p className="tabular-nums mt-2.5 text-[26px] font-bold tracking-[-0.025em] text-[#111827] leading-none dark:text-[#F9FAFB]">
        {value}
      </p>
      {subtitle && (
        <div className="mt-2.5 flex items-center gap-1.5 text-[12px] text-[#6B7280] dark:text-[#9CA3AF]">
          <span className={`inline-block h-1.5 w-1.5 shrink-0 rounded-full ${dotMap[accent] || dotMap.emerald}`} />
          <span className="truncate">{subtitle}</span>
        </div>
      )}
    </div>
  );
}
