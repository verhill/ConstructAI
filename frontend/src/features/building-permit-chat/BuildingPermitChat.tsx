import { useState, useCallback } from 'react';
import { ChatBubble } from './components/ChatBubble';
import { ChatPanel } from './components/ChatPanel';
import { useChatStorage } from './useChatStorage';
import { askBuildingPermit } from './api';
import type { ChatMessage } from './types';

export default function BuildingPermitChat() {
  const [isOpen, setIsOpen] = useState(false);
  const [isLoading, setIsLoading] = useState(false);
  const { messages, addMessage, updateMessage, clearMessages } = useChatStorage();

  const handleSendMessage = useCallback(
    async (question: string) => {
      const userMessage: ChatMessage = {
        id: `user-${Date.now()}`,
        role: 'user',
        content: question,
        timestamp: Date.now(),
      };
      addMessage(userMessage);
      setIsLoading(true);

      try {
        const response = await askBuildingPermit(question);

        const assistantMessage: ChatMessage = {
          id: `assistant-${Date.now()}`,
          role: 'assistant',
          content: response.answer,
          sources: response.sources,
          timestamp: Date.now(),
          isStreaming: true,
        };
        addMessage(assistantMessage);
      } catch {
        const errorMessage: ChatMessage = {
          id: `error-${Date.now()}`,
          role: 'assistant',
          content: 'Något gick fel. Försök igen om en stund.',
          timestamp: Date.now(),
          isStreaming: false,
        };
        addMessage(errorMessage);
      } finally {
        setIsLoading(false);
      }
    },
    [addMessage]
  );

  const handleStreamingComplete = useCallback(
    (id: string) => {
      updateMessage(id, { isStreaming: false });
    },
    [updateMessage]
  );

  const handleToggle = useCallback(() => {
    setIsOpen(prev => !prev);
  }, []);

  const handleClose = useCallback(() => {
    setIsOpen(false);
  }, []);

  return (
    <>
      <ChatBubble isOpen={isOpen} onClick={handleToggle} />
      <ChatPanel
        isOpen={isOpen}
        messages={messages}
        isLoading={isLoading}
        onClose={handleClose}
        onClear={clearMessages}
        onSend={handleSendMessage}
        onStreamingComplete={handleStreamingComplete}
      />
    </>
  );
}
