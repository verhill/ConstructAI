import { useEffect, useRef } from 'react';
import type { ChatMessage } from '../types';
import { MessageBubble } from './MessageBubble';
import { LoadingIndicator } from './LoadingIndicator';
import { SuggestedQuestions } from './SuggestedQuestions';

interface MessagesListProps {
  messages: ChatMessage[];
  isLoading: boolean;
  onSuggestedQuestion: (question: string) => void;
  onStreamingComplete: (id: string) => void;
}

export function MessagesList({
  messages,
  isLoading,
  onSuggestedQuestion,
  onStreamingComplete,
}: MessagesListProps) {
  const bottomRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [messages.length, isLoading]);

  const isEmpty = messages.length === 0 && !isLoading;

  return (
    <div className="flex flex-1 flex-col gap-3 overflow-y-auto px-4 py-4">
      {isEmpty ? (
        <SuggestedQuestions onSelect={onSuggestedQuestion} />
      ) : (
        <>
          {messages.map(message => (
            <MessageBubble
              key={message.id}
              message={message}
              onStreamingComplete={onStreamingComplete}
            />
          ))}
          {isLoading && <LoadingIndicator />}
        </>
      )}
      <div ref={bottomRef} />
    </div>
  );
}
