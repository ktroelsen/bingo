import { Check, Search } from 'lucide-react';
import { useState } from 'react';
import { errorMessage, type Word } from '../api';
import { useAuth } from '../auth';
import { PageHeader } from '../components/Layout';
import { useGame, useStateCtx } from '../state';
import { Status } from './Home';

// Every word on a board. During the speech the admin taps them as they fall; afterwards it is the answer sheet.
export default function WordsPage() {
  const s = useGame();
  const { user } = useAuth();
  const { change } = useStateCtx();
  const [q, setQ] = useState('');
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const calling = !!user?.admin && !s.speech;
  const said = s.words.filter((w) => w.hit).sort((a, b) => a.hit!.at - b.hit!.at);
  const match = (w: Word) => w.text.toLocaleLowerCase('da').includes(q.trim().toLocaleLowerCase('da'));
  const missing = s.words.filter((w) => !w.hit && match(w)).sort((a, b) => a.text.localeCompare(b.text, 'da'));

  async function call(w: Word, isSaid: boolean) {
    setBusy(w.text); setError(null);
    try { await change('/api/calls', { method: 'POST', json: { word: w.text, said: isSaid } }); setQ(''); } catch (err) { setError(errorMessage(err)); } finally { setBusy(null); }
  }

  return (
    <>
      <PageHeader title="Ord" sub={calling ? 'Tryk på ordet, når kongen siger det. Tryk igen for at fortryde.' : undefined} />
      {!calling && <Status s={s} />}
      {error && <p role="alert" className="mb-3 text-sm text-danger">{error}</p>}
      {calling && (
        <label className="sticky top-0 z-10 -mx-4 mb-4 block bg-ink px-4 py-2">
          <span className="sr-only">Find et ord</span>
          <Search className="absolute top-1/2 left-8 h-5 w-5 -translate-y-1/2 text-muted" />
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Find et ord" className="field pl-12" />
        </label>
      )}
      {!calling && said.length > 0 && (
        <ol className="card mb-6 divide-y divide-line">
          {said.map((w, i) => (
            <li key={w.text} className="flex gap-3 px-4 py-3">
              <span className="w-6 shrink-0 text-right text-muted num">{i + 1}</span>
              <span className="min-w-0 flex-1"><span className="font-semibold">{w.text}</span>{s.speech && w.hit!.count > 1 && <span className="text-sm text-muted"> {w.hit!.count} gange</span>}
                {w.hit!.quote && <span className="block text-sm text-muted">“{w.hit!.quote}”</span>}</span>
            </li>
          ))}
        </ol>
      )}
      <h2 className="mb-3 text-lg font-bold">Ikke sagt{s.speech ? '' : ' endnu'} ({missing.length})</h2>
      <Chips words={missing} on={calling ? (w) => void call(w, true) : undefined} busy={busy} />
      {calling && said.length > 0 && (
        <>
          <h2 className="mt-6 mb-3 text-lg font-bold">Sagt ({said.length})</h2>
          <Chips words={[...said].reverse()} on={(w) => void call(w, false)} busy={busy} said />
        </>
      )}
    </>
  );
}

function Chips({ words, on, busy, said = false }: { words: Word[]; on?: (w: Word) => void; busy: string | null; said?: boolean }) {
  const cls = `inline-flex items-center gap-1.5 rounded-xl px-3 font-semibold ${said ? 'bg-chip-yellow' : 'bg-surface shadow-card'}`;
  return (
    <ul className="flex flex-wrap gap-2">
      {words.map((w) => (
        <li key={w.text}>
          {on ? <button onClick={() => on(w)} disabled={busy !== null} aria-pressed={said} className={`${cls} min-h-12 ${busy === w.text ? 'opacity-50' : ''}`}>{said && <Check className="h-4 w-4" />}{w.text}</button>
            : <span className={`${cls} py-1.5 text-sm`}>{w.text}</span>}
        </li>
      ))}
    </ul>
  );
}
