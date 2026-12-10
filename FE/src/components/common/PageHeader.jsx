export default function PageHeader({ title, subtitle, extra }) {
  return (
    <div className="mb-6 flex flex-col gap-3 border-b border-slate-200/80 pb-5 dark:border-[#1E2330] sm:flex-row sm:items-end sm:justify-between">
      <div>
        <h1 className="text-[24px] font-extrabold tracking-[-0.025em] text-slate-900 leading-snug dark:text-[#F9FAFB]">
          {title}
        </h1>
        {subtitle && (
          <p className="mt-1 text-[13.5px] font-medium leading-relaxed text-slate-500 dark:text-[#9CA3AF]">
            {subtitle}
          </p>
        )}
      </div>
      {extra && <div className="flex flex-wrap items-center gap-2">{extra}</div>}
    </div>
  );
}
