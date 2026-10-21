import { useState, useCallback } from 'react';
import type { KeyboardEvent } from 'react';
import { PaperAirplaneIcon } from '@heroicons/react/24/solid';

interface InputAreaProps {
  onSend: (question: string) => void;
  isLoading: boolean;
}

export function InputArea({ onSend, isLoading }: InputAreaProps) {
  const [value, setValue] = useState('');

  const handleSend = useCallback(() => {
    const trimmed = value.trim();
    if (!trimmed || isLoading) return;
    onSend(trimmed);
    setValue('');
  }, [value, isLoading, onSend]);

  const handleKeyDown = useCallback(
    (e: KeyboardEvent<HTMLInputElement>) => {
      if (e.key === 'Enter' && !e.shiftKey) {
        e.preventDefault();
        handleSend();
      }
    },
    [handleSend]
  );

  return (
    <div className="flex flex-shrink-0 items-center gap-2 border-t border-[#E5E7EB] px-3 py-3">
      <input
        type="text"
        value={value}
        onChange={e => setValue(e.target.value)}
        onKeyDown={handleKeyDown}
        placeholder="Fråga om bygglov..."
        disabled={isLoading}
        aria-label="Fråga om bygglov"
        className={[
          'flex-1 rounded-full border border-[#E5E7EB] bg-white',
          'px-4 py-2 text-[13px] text-[#111827] placeholder-[#9CA3AF]',
          'outline-none transition-colors',
          'focus:border-sky-400 focus:ring-1 focus:ring-sky-400',
          'disabled:opacity-50',
        ].join(' ')}
      />
      <button
        onClick={handleSend}
        disabled={!value.trim() || isLoading}
        aria-label="Skicka fråga"
        className={[
          'flex h-9 w-9 flex-shrink-0 items-center justify-center',
          'rounded-full bg-sky-500 text-white',
          'transition-colors hover:bg-sky-600',
          'disabled:cursor-not-allowed disabled:opacity-40',
          'focus:outline-none focus-visible:ring-2 focus-visible:ring-sky-300',
        ].join(' ')}
      >
        <PaperAirplaneIcon className="h-4 w-4" aria-hidden="true" />
      </button>
    </div>
  );
}
