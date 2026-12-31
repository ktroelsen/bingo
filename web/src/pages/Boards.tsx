import { Download } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router';
import type { Kind } from '../api';
import { useAuth } from '../auth';
import { KindTabs, useKind } from '../components/KindTabs';
import { PageHeader } from '../components/Layout';
import Lottery from '../components/Lottery';
import { same } from '../format';
import { useGame } from '../state';

export default function Boards() {
  const s = useGame();
  const { user } = useAuth();
  const [kind, setKind] = useKind(s);
  const boards = s.boards.filter((b) => b.kind === kind);
  return (
    <>
      <PageHeader title="Plader" />
      <KindTabs kind={kind} onChange={setKind} />
      {boards.length === 0 ? <p className="card p-6 text-center text-muted">Der er ingen plader i det her spil endnu.</p> : (
        <>
          <DownloadForm key={kind} kind={kind} />
          <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3">
            {[...boards].sort((a, b) => Number(same(b.name, user?.name)) - Number(same(a.name, user?.name))).map((b) => (
              <li key={b.id}>
                <Link to={`/plade/${b.id}`} className={`card block p-4 hover:bg-soft ${same(b.name, user?.name) ? 'ring-2 ring-gold' : ''}`}>
                  <span className="block text-sm text-muted">Plade {b.id}</span>
                  <span className="block truncate font-semibold">{b.name ?? 'Uden navn'}</span>
                </Link>
              </li>
            ))}
          </ul>
          {kind === 'Bingo' && <Lottery />}
        </>
      )}
    </>
  );
}

function DownloadForm({ kind }: { kind: Kind }) {
  const s = useGame();
  const boards = s.boards.filter((b) => b.kind === kind);
  const [count, setCount] = useState<string | null>(null);
  const [from, setFrom] = useState(boards[0].id);
  const [mono, setMono] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState(false);
  const rest = boards.slice(Math.max(0, boards.findIndex((b) => b.id === from)));
  const n = count === null ? rest.length : Math.min(Math.max(0, Math.floor(Number(count)) || 0), rest.length);

  async function download() {
    setBusy(true); setError(false);
    try {
      const { boardsPdf } = await import('../pdf');
      boardsPdf(rest.slice(0, n), s.words, mono).save(`nytaarsbingo-${kind === 'Bingo' ? 'bingo' : 'point'}-${rest[0].id}-${rest[n - 1].id}.pdf`);
    } catch { setError(true); } finally { setBusy(false); }
  }
  return (
    <div className="card mb-5 p-4">
      <h2 className="mb-3 font-bold">Hent plader som PDF</h2>
      <div className="flex flex-wrap items-end gap-3">
        <label className="w-28 text-sm font-semibold">Antal
          <input type="number" inputMode="numeric" min={1} max={rest.length} value={count ?? rest.length} onChange={(e) => setCount(e.target.value)} className="field mt-1 font-normal num" />
        </label>
        <label className="w-36 text-sm font-semibold">Fra plade
          <select value={from} onChange={(e) => { setFrom(e.target.value); setCount(null); }} className="field mt-1 font-normal">
            {boards.map((b) => <option key={b.id}>{b.id}</option>)}
          </select>
        </label>
        <button onClick={() => void download()} disabled={busy || n < 1} className="btn-primary"><Download className="h-4 w-4" /> Hent {n} {n === 1 ? 'plade' : 'plader'}</button>
      </div>
      <label className="mt-3 flex min-h-11 items-center gap-3 font-semibold">
        <input type="checkbox" checked={mono} onChange={(e) => setMono(e.target.checked)} className="h-5 w-5 accent-accent" /> Til sort-hvid printer
      </label>
      <p className="mt-1 text-sm text-muted">Der er to plader på hvert A4-ark. Klip midt over.</p>
      {error && <p role="alert" className="mt-2 text-sm text-danger">PDF’en kunne ikke laves. Genindlæs siden, og prøv igen.</p>}
    </div>
  );
}
