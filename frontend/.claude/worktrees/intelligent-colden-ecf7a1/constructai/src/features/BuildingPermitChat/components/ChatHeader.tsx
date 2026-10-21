import { TrashIcon, XMarkIcon } from '@heroicons/react/24/outline';

interface ChatHeaderProps {
  onClose: () => void;
  onClear: () => void;
}

export function ChatHeader({ onClose, onClear }: ChatHeaderProps) {
  return (
    <div className="flex flex-shrink-0 items-center justify-between border-b border-[#E5E7EB] px-4 py-3.5">
      <div>
        <p className="text-[14px] font-semibold leading-tight text-[#111827]">
          Bygglov-assistent
        </p>
        <p className="mt-0.5 text-[12px] leading-tight text-[#6B7280]">
          Frågor om PBL och bygglov
        </p>
      </div>
      <div className="flex items-center gap-1">
        <button
          onClick={onClear}
          aria-label="Rensa chathistorik"
          className="flex h-8 w-8 items-center justify-center rounded-lg text-[#9CA3AF] transition-colors hover:bg-[#F3F4F6] hover:text-[#374151]"
        >
          <TrashIcon className="h-4 w-4" aria-hidden="true" />
        </button>
        <button
          onClick={onClose}
          aria-label="Stäng chat"
          className="flex h-8 w-8 items-center justify-center rounded-lg text-[#9CA3AF] transition-colors hover:bg-[#F3F4F6] hover:text-[#374151]"
        >
          <XMarkIcon className="h-5 w-5" aria-hidden="true" />
        </button>
      </div>
    </div>
  );
}
