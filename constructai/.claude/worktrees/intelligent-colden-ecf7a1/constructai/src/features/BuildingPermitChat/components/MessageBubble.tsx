import ReactMarkdown from 'react-markdown';
import type { ChatMessage } from '../types';
import { SourceList } from './SourceList';
import { useFauxStreaming } from '../useFauxStreaming';

interface MessageBubbleProps {
  message: ChatMessage;
  onStreamingComplete: (id: string) => void;
}

export function MessageBubble({ message, onStreamingComplete }: MessageBubbleProps) {
  const isUser = message.role === 'user';
  const shouldStream = message.isStreaming === true;

  const { displayedText, isStreaming: animating } = useFauxStreaming(
    shouldStream ? message.content : '',
    () => onStreamingComplete(message.id)
  );

  const displayContent = shouldStream ? displayedText : message.content;
  const showCursor = shouldStream && animating;

  if (isUser) {
    return (
      <div className="flex justify-end">
        <div className="max-w-[80%] rounded-2xl rounded-tr-sm bg-sky-500 px-4 py-2.5 text-[13px] leading-relaxed text-white">
          {message.content}
        </div>
      </div>
    );
  }

  return (
    <div className="flex flex-col items-start">
      <div className="max-w-[80%] rounded-2xl rounded-tl-sm bg-[#F3F4F6] px-4 py-2.5 text-[13px] text-[#111827]">
        <div className="chat-markdown">
          <ReactMarkdown
            disallowedElements={['img', 'iframe', 'script', 'style', 'video', 'audio']}
            unwrapDisallowed
          >
            {displayContent}
          </ReactMarkdown>
        </div>
        {showCursor && (
          <span
            className="chat-cursor ml-0.5 inline-block"
            aria-hidden="true"
          />
        )}
      </div>
      {!shouldStream && message.sources && message.sources.length > 0 && (
        <div className="max-w-[80%] pl-1">
          <SourceList sources={message.sources} />
        </div>
      )}
    </div>
  );
}
