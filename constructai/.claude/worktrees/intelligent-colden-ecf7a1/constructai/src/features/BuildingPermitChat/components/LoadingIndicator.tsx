export function LoadingIndicator() {
  return (
    <div className="flex justify-start">
      <div className="flex items-center gap-2 rounded-2xl rounded-tl-sm bg-[#F3F4F6] px-4 py-3">
        <span className="text-[13px] text-[#6B7280]">Tänker</span>
        <div className="flex items-end gap-0.5 pb-0.5">
          <span className="chat-dot" style={{ animationDelay: '0ms' }} />
          <span className="chat-dot" style={{ animationDelay: '160ms' }} />
          <span className="chat-dot" style={{ animationDelay: '320ms' }} />
        </div>
      </div>
    </div>
  );
}
