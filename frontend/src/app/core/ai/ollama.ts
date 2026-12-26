import { Injectable } from '@angular/core';

export const OLLAMA_URL = 'http://localhost:11434';

export interface ChatMessage {
  role: 'system' | 'user';
  content: string;
}

interface OllamaModel {
  name: string;
  size: number;
  capabilities?: string[];
}

/**
 * Qwen 3 reasons even when told not to, and then does it inside the answer. Letting it think puts the reasoning in a
 * separate field, which we ignore. Other models answer well, and faster, without thinking.
 */
const mustThink = (model: string) => /qwen3/i.test(model);

/** Room for the question (roughly 3 characters per token) plus the answer; more context costs graphics memory. */
const contextSize = (messages: ChatMessage[]) =>
  Math.max(8192, Math.ceil(messages.reduce((n, m) => n + m.content.length, 0) / 3) + 5000);

/**
 * Talks to Ollama on the user's own computer, straight from the browser. Uses fetch rather than HttpClient: the
 * answer is streamed, and neither the API token nor the global loading bar has any business here.
 */
@Injectable({ providedIn: 'root' })
export class Ollama {
  /** Installed chat models, largest (usually most capable) first. Rejects when Ollama cannot be reached. */
  async models(signal?: AbortSignal): Promise<string[]> {
    const response = await fetch(`${OLLAMA_URL}/api/tags`, { signal });
    if (!response.ok) throw new Error(`Ollama answered with status ${response.status}.`);
    const { models } = (await response.json()) as { models: OllamaModel[] };
    return models
      .filter((m) => !m.capabilities || m.capabilities.includes('completion'))
      .sort((a, b) => b.size - a.size)
      .map((m) => m.name);
  }

  /** Streams the answer piece by piece. */
  async *chat(model: string, messages: ChatMessage[], signal?: AbortSignal): AsyncGenerator<string> {
    const response = await fetch(`${OLLAMA_URL}/api/chat`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        model,
        messages,
        stream: true,
        think: mustThink(model),
        options: { temperature: 0.2, num_ctx: contextSize(messages) },
      }),
      signal,
    });
    if (!response.ok || !response.body) {
      const body = (await response.json().catch(() => null)) as { error?: string } | null;
      throw new Error(body?.error ?? `Ollama answered with status ${response.status}.`);
    }

    // One JSON object per line; a network chunk may end in the middle of a line
    const reader = response.body.getReader();
    const decoder = new TextDecoder();
    let buffer = '';
    for (;;) {
      const { done, value } = await reader.read();
      buffer += done ? decoder.decode() : decoder.decode(value, { stream: true });
      const lines = buffer.split('\n');
      buffer = done ? '' : lines.pop()!;
      for (const line of lines) {
        if (!line.trim()) continue;
        const part = JSON.parse(line) as { message?: { content?: string }; error?: string };
        if (part.error) throw new Error(part.error);
        if (part.message?.content) yield part.message.content;
      }
      if (done) return;
    }
  }
}
