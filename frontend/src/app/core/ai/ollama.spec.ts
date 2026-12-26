import { Ollama } from './ollama';

describe('Ollama', () => {
  const collect = async (chunks: string[], status = 200) => {
    const body = new ReadableStream({
      start(c) {
        chunks.forEach((x) => c.enqueue(new TextEncoder().encode(x)));
        c.close();
      },
    });
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(body, { status }));
    const parts: string[] = [];
    for await (const p of new Ollama().chat('m', [{ role: 'user', content: 'hi' }])) parts.push(p);
    return { text: parts.join(''), request: fetchMock.mock.calls[0] };
  };
  afterEach(() => vi.restoreAllMocks());

  it('joins streamed pieces, also when a line is split between chunks', async () => {
    const { text, request } = await collect(['{"message":{"content":"Hel"}}\n{"mess', 'age":{"content":"lo"}}\n', '{"message":{"content":"!"},"done":true}']);
    expect(text).toBe('Hello!');
    expect(request[0]).toBe('http://localhost:11434/api/chat');
    expect(JSON.stringify(request[1]?.headers)).not.toContain('Authorization');
  });

  it('keeps Qwen reasoning out of the answer', async () => {
    const lines = '{"message":{"content":"","thinking":"hmm"}}\n{"message":{"content":"Hi"}}';
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => new Response(lines));
    const ask = async (model: string) => {
      let text = '';
      for await (const p of new Ollama().chat(model, [])) text += p;
      return { text, think: JSON.parse(fetchMock.mock.lastCall![1]!.body as string).think };
    };
    expect(await ask('qwen3:4b')).toEqual({ text: 'Hi', think: true });
    expect(await ask('gemma4:12b')).toEqual({ text: 'Hi', think: false });
  });

  it('reports errors from Ollama', async () => {
    await expect(collect(['{"error":"model not found"}'], 404)).rejects.toThrow('model not found');
    await expect(collect(['{"error":"out of memory"}\n'])).rejects.toThrow('out of memory');
  });

  it('lists chat models, largest first', async () => {
    const models = [
      { name: 'small', size: 1, capabilities: ['completion'] },
      { name: 'embed', size: 9, capabilities: ['embedding'] },
      { name: 'big', size: 5 },
    ];
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(JSON.stringify({ models })));
    expect(await new Ollama().models()).toEqual(['big', 'small']);
  });
});
