export interface Block {
  kind: 'heading' | 'item' | 'text';
  text: string;
}

/** The model's light Markdown as plain blocks: rendered as text, so nothing it writes can become HTML. */
export function answerBlocks(answer: string): Block[] {
  return answer
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean)
    .map((line): Block => {
      const clean = (s: string) => s.replace(/\*\*|__|`/g, '').trim();
      if (/^#+\s/.test(line)) return { kind: 'heading', text: clean(line.replace(/^#+\s+/, '')) };
      if (/^([-*•]|\d+[.)])\s/.test(line)) return { kind: 'item', text: clean(line.replace(/^\S+\s+/, '')) };
      return { kind: 'text', text: clean(line) };
    });
}
