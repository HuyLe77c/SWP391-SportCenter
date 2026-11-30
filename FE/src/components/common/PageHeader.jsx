export default function PageHeader({ title, subtitle, extra }) {
  return (
    <div className="mb-6 flex flex-col gap-3 border-b border-[#E5E7EB]/80 pb-5 dark:border-[#1E2330] sm:flex-row sm:items-end sm:justify-between">
      <div>
        <h1 className="text-[22px] font-bold tracking-[-0.02em] text-[#111827] leading-snug dark:text-[#F9FAFB]">
          {title}
        </h1>
        {subtitle && (
          <p className="mt-1 text-[13.5px] leading-relaxed text-[#6B7280] dark:text-[#9CA3AF]">
            {subtitle}
          </p>
        )}
      </div>
      {extra && <div className="flex flex-wrap items-center gap-2">{extra}</div>}
    </div>
  );
}
