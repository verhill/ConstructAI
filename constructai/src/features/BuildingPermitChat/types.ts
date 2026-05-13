export interface ChatSource {
  sourceType: string;
  sourceReference: string;
  municipality: string | null;
}

export interface ChatResponse {
  answer: string;
  sources: ChatSource[];
  disclaimer: string;
}

export interface ChatMessage {
  id: string;
  role: 'user' | 'assistant';
  content: string;
  sources?: ChatSource[];
  timestamp: number;
  isStreaming?: boolean;
}
