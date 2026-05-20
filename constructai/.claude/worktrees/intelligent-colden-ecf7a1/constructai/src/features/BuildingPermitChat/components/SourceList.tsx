import type { ChatSource } from '../types';

interface SourceListProps {
  sources: ChatSource[];
}

export function SourceList({ sources }: SourceListProps) {
  if (sources.length === 0) return null;

  return (
    <div className="mt-2">
      <p className="mb-1.5 text-[11px] font-semibold uppercase tracking-wide text-[#9CA3AF]">
        Källor
      </p>
      <div className="flex flex-wrap gap-1.5">
        {sources.map((source, index) => (
          <span
            key={index}
            className="rounded-full border border-[#E5E7EB] bg-white px-2.5 py-1 text-[11px] text-[#4B5563]"
          >
            {source.sourceReference}
          </span>
        ))}
      </div>
    </div>
  );
}
