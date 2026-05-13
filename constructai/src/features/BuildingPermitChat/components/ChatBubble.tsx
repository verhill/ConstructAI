import { ChatBubbleLeftRightIcon, XMarkIcon } from '@heroicons/react/24/outline';

interface ChatBubbleProps {
  isOpen: boolean;
  onClick: () => void;
}

export function ChatBubble({ isOpen, onClick }: ChatBubbleProps) {
  return (
    <button
      onClick={onClick}
      aria-label={isOpen ? 'Stäng chat' : 'Öppna bygglov-assistent'}
      className={[
        'fixed bottom-4 right-4 sm:bottom-6 sm:right-6',
        'z-[9999] flex h-[60px] w-[60px] items-center justify-center',
        'rounded-full bg-sky-500 text-white',
        'shadow-[0_8px_24px_rgba(0,0,0,0.25)]',
        'transition-all duration-150',
        'hover:scale-105 hover:shadow-[0_12px_32px_rgba(0,0,0,0.35)]',
        'focus:outline-none focus-visible:ring-2 focus-visible:ring-sky-300 focus-visible:ring-offset-2',
      ].join(' ')}
    >
      {isOpen ? (
        <XMarkIcon className="h-6 w-6" aria-hidden="true" />
      ) : (
        <ChatBubbleLeftRightIcon className="h-6 w-6" aria-hidden="true" />
      )}
    </button>
  );
}
