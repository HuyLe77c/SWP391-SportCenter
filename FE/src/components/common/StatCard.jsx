export default function StatCard({ title, value, subtitle, icon: Icon, accent = 'emerald' }) {
  const stylesMap = {
    emerald: {
      bar: 'bg-emerald-500',
      dot: 'bg-emerald-500 dark:bg-emerald-400',
      icon: 'bg-emerald-50 text-emerald-600 dark:bg-emerald-500/15 dark:text-emerald-400',
    },
    blue: {
      bar: 'bg-sky-500',
      dot: 'bg-sky-500 dark:bg-sky-400',
      icon: 'bg-sky-50 text-sky-600 dark:bg-sky-500/15 dark:text-sky-400',
    },
    indigo: {
      bar: 'bg-violet-600',
      dot: 'bg-violet-600 dark:bg-violet-400',
      icon: 'bg-violet-50 text-violet-600 dark:bg-violet-500/15 dark:text-violet-400',
    },
    amber: {
      bar: 'bg-orange-500',
      dot: 'bg-orange-500 dark:bg-amber-400',
      icon: 'bg-orange-50 text-orange-600 dark:bg-amber-500/15 dark:text-amber-400',
    },
    rose: {
      bar: 'bg-rose-500',
      dot: 'bg-rose-500 dark:bg-rose-400',
      icon: 'bg-rose-50 text-rose-600 dark:bg-rose-500/15 dark:text-rose-400',
    },
  };

  const s = stylesMap[accent] || stylesMap.emerald;

  return (
    <div className="group relative overflow-hidden rounded-2xl border border-slate-200/90 bg-white p-5 shadow-[0_2px_10px_rgba(15,23,42,0.04)] transition duration-200 hover:-translate-y-0.5 hover:shadow-md dark:border-[#242938] dark:bg-[#11141B]">
      <div className={`absolute inset-x-0 top-0 h-1 ${s.bar}`} />
      <div className="flex items-center justify-between gap-2">
        <p className="text-[12.5px] font-bold uppercase tracking-wide text-slate-500 dark:text-[#9CA3AF]">
          {title}
        </p>
        {Icon && (
          <div className={`flex h-8 w-8 shrink-0 items-center justify-center rounded-xl ${s.icon}`}>
            <Icon className="h-4 w-4" strokeWidth={2.2} />
          </div>
        )}
      </div>
      <p className="tabular-nums mt-2.5 text-[28px] font-extrabold tracking-[-0.03em] text-slate-900 leading-none dark:text-[#F9FAFB]">
        {value}
      </p>
      {subtitle && (
        <div className="mt-3 flex items-center gap-1.5 text-[12px] font-medium text-slate-500 dark:text-[#9CA3AF]">
          <span className={`inline-block h-1.5 w-1.5 shrink-0 rounded-full ${s.dot}`} />
          <span className="truncate">{subtitle}</span>
        </div>
      )}
    </div>
  );
}
