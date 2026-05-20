import { useState, useEffect, useCallback } from 'react';
import type { ChatMessage } from './types';

const STORAGE_KEY = 'constructai_chat_history';
const MAX_MESSAGES = 50;

interface UseChatStorageReturn {
  messages: ChatMessage[];
  addMessage: (message: ChatMessage) => void;
  updateMessage: (id: string, updates: Partial<ChatMessage>) => void;
  clearMessages: () => void;
}

export function useChatStorage(): UseChatStorageReturn {
  const [messages, setMessages] = useState<ChatMessage[]>(() => {
    try {
      const stored = localStorage.getItem(STORAGE_KEY);
      if (!stored) return [];
      // Nollställ isStreaming vid återläsning — animationen är inte persistent
      return (JSON.parse(stored) as ChatMessage[]).map(m => ({ ...m, isStreaming: false }));
    } catch {
      return [];
    }
  });

  useEffect(() => {
    try {
      // Spara alltid med isStreaming=false så animationen inte återstartar vid reload
      const toStore = messages.map(m => ({ ...m, isStreaming: false })).slice(-MAX_MESSAGES);
      localStorage.setItem(STORAGE_KEY, JSON.stringify(toStore));
    } catch {
      // localStorage kan vara full — ignorera tyst
    }
  }, [messages]);

  const addMessage = useCallback((message: ChatMessage) => {
    setMessages(prev => [...prev, message].slice(-MAX_MESSAGES));
  }, []);

  const updateMessage = useCallback((id: string, updates: Partial<ChatMessage>) => {
    setMessages(prev =>
      prev.map(msg => (msg.id === id ? { ...msg, ...updates } : msg))
    );
  }, []);

  const clearMessages = useCallback(() => {
    setMessages([]);
  }, []);

  return { messages, addMessage, updateMessage, clearMessages };
}
