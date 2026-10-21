import type { ChatResponse } from './types';

const API_BASE = import.meta.env.VITE_API_URL ?? 'http://localhost:5162';

export async function askBuildingPermit(question: string): Promise<ChatResponse> {
  const response = await fetch(`${API_BASE}/api/buildingpermit/ask`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ question }),
  });

  if (!response.ok) {
    throw new Error(`API-fel: ${response.status}`);
  }

  return response.json() as Promise<ChatResponse>;
}
