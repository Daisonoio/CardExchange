import { Fragment, type ReactNode } from 'react';

/** Grassetto **…** e link [testo](https://…) dentro una riga. */
function inline(text: string): ReactNode[] {
  const out: ReactNode[] = [];
  const re = /\*\*(.+?)\*\*|\[([^\]]+)\]\((https?:\/\/[^\s)]+|\/[^\s)]*)\)/g;
  let last = 0;
  let m: RegExpExecArray | null;
  while ((m = re.exec(text))) {
    if (m.index > last) out.push(text.slice(last, m.index));
    if (m[1]) out.push(<strong key={m.index} className="text-text">{m[1]}</strong>);
    else out.push(<a key={m.index} href={m[3]} className="text-primary underline" target={m[3].startsWith('http') ? '_blank' : undefined} rel="noopener noreferrer">{m[2]}</a>);
    last = m.index + m[0].length;
  }
  if (last < text.length) out.push(text.slice(last));
  return out;
}

/**
 * Testo dei documenti legali come lo scrive l'amministrazione: "## " titolo di sezione, riga vuota tra paragrafi,
 * "- " per gli elenchi, **grassetto** e [link](url). Niente HTML: si mostra solo testo.
 */
export default function LegalBody({ body }: { body: string }) {
  const blocks = body.replace(/\r\n/g, '\n').split(/\n{2,}/).map((b) => b.trim()).filter(Boolean);
  return (
    <div className="space-y-3">
      {blocks.map((block, i) => {
        if (block.startsWith('## ')) return <h2 key={i} className="text-lg font-bold text-text pt-3">{block.slice(3)}</h2>;
        const lines = block.split('\n');
        if (lines.every((l) => l.trim().startsWith('- '))) {
          return <ul key={i} className="list-disc pl-5 space-y-1 text-text-secondary">{lines.map((l, j) => <li key={j}>{inline(l.trim().slice(2))}</li>)}</ul>;
        }
        return (
          <p key={i} className="text-text-secondary leading-relaxed">
            {lines.map((l, j) => <Fragment key={j}>{j > 0 && <br />}{inline(l)}</Fragment>)}
          </p>
        );
      })}
    </div>
  );
}
