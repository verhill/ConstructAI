import { useEffect, useRef, useCallback } from 'react';
import type { ChatMessage } from '../types';
import { ChatHeader } from './ChatHeader';
import { MessagesList } from './MessagesList';
import { InputArea } from './InputArea';

interface ChatPanelProps {
  isOpen: boolean;
  messages: ChatMessage[];
  isLoading: boolean;
  onClose: () => void;
  onClear: () => void;
  onSend: (question: string) => void;
  onStreamingComplete: (id: string) => void;
}

export function ChatPanel({
  isOpen,
  messages,
  isLoading,
  onClose,
  onClear,
  onSend,
  onStreamingComplete,
}: ChatPanelProps) {
  const inputFocusRef = useRef<HTMLDivElement>(null);

  // Escape-tangent stänger panelen
  const handleKeyDown = useCallback(
    (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    },
    [onClose]
  );

  useEffect(() => {
    if (!isOpen) return;
    document.addEventListener('keydown', handleKeyDown);
    return () => document.removeEventListener('keydown', handleKeyDown);
  }, [isOpen, handleKeyDown]);

  if (!isOpen) return null;

  return (
    <div
      ref={inputFocusRef}
      role="dialog"
      aria-modal="true"
      aria-label="Bygglov-assistent"
      className={[
        'chat-panel-enter',
        'fixed bottom-[88px] right-4 sm:right-6',
        'z-[9998] flex flex-col',
        'w-[min(400px,90vw)]',
        'overflow-hidden rounded-2xl bg-white',
        'shadow-[0_24px_64px_rgba(0,0,0,0.18)]',
      ].join(' ')}
      style={{ height: 'min(600px, 80vh)' }}
    >
      <ChatHeader onClose={onClose} onClear={onClear} />
      <MessagesList
        messages={messages}
        isLoading={isLoading}
        onSuggestedQuestion={onSend}
        onStreamingComplete={onStreamingComplete}
      />
      <InputArea onSend={onSend} isLoading={isLoading} />
    </div>
  );
}
