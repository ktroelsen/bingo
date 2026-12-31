import { ArrowLeft, Lock } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { Link, useParams } from 'react-router';
import { errorMessage, type Board } from '../api';
import { useAuth } from '../auth';
import BoardGrid from '../components/BoardGrid';
import { PageHeader } from '../components/Layout';
import { useGame, useStateCtx } from '../state';

export default function BoardPage() {
  const { id } = useParams();
  const s = useGame();
  const b = s.boards.find((x) => x.id === id);
  if (!b) return <><PageHeader title="Pladen findes ikke" /><Link to="/plader" className="btn-quiet">Se alle plader</Link></>;
  const t = [...s.bingo, ...s.points].find((x) => x.id === b.id)!;
  return (
    <>
      <Link to="/plader" className="mb-3 inline-flex items-center gap-1 py-1 text-sm font-semibold text-muted"><ArrowLeft className="h-4 w-4" /> Alle plader</Link>
      <PageHeader title={b.name ?? `Plade ${b.id}`} sub={`${b.kind === 'Bingo' ? 'Bingo' : 'Pointspil'}, plade ${b.id}: ${t.hits} af ${b.words.length} ord${b.kind === 'Points' ? `, ${t.points} point` : ''}`} />
      <BoardGrid board={b} state={s} />
      {b.bonus && <p className="mt-3 text-sm text-muted">Siger kongen bonusordet i midten, vinder pladen med det samme. Det tæller ikke med til række eller fuld plade.</p>}
      <Edit key={b.id} b={b} />
    </>
  );
}

function Edit({ b }: { b: Board }) {
  const s = useGame();
  const { change } = useStateCtx();
  const { user } = useAuth();
  const [name, setName] = useState(b.name ?? '');
  const [joker, setJoker] = useState(b.joker ?? '');
  const [danmark, setDanmark] = useState(b.danmark?.toString() ?? '');
  const [msg, setMsg] = useState<{ ok: boolean; text: string } | null>(null);
  const [busy, setBusy] = useState(false);
  if (s.locked && !user?.admin) return <p className="mt-5 flex items-center gap-2 text-sm text-muted"><Lock className="h-4 w-4" /> Talen er begyndt, så pladen ligger fast.{b.kind === 'Points' && ` Joker: ${b.joker ?? 'ingen'}. Gæt på Danmark/-s: ${b.danmark ?? 'intet'}.`}</p>;

  async function save(e: FormEvent) {
    e.preventDefault();
    setBusy(true); setMsg(null);
    try {
      await change(`/api/boards/${b.id}`, { method: 'PUT', json: { name, joker: joker || null, danmark: danmark === '' ? null : Number(danmark) } });
      setMsg({ ok: true, text: 'Gemt.' });
    } catch (err) { setMsg({ ok: false, text: errorMessage(err) }); } finally { setBusy(false); }
  }
  return (
    <form onSubmit={save} className="card mt-5 grid gap-4 p-4 sm:grid-cols-2">
      <label className="text-sm font-semibold">Hvis plade er det?
        <input value={name} maxLength={30} onChange={(e) => setName(e.target.value)} className="field mt-1 font-normal" />
        {!name && user && <button type="button" onClick={() => setName(user.name)} className="mt-1 py-1 text-sm font-semibold text-accent underline">Det er min</button>}
      </label>
      {b.kind === 'Points' && (
        <>
          <label className="text-sm font-semibold">Joker (tæller dobbelt)
            <select value={joker} disabled={s.locked} onChange={(e) => setJoker(e.target.value)} className="field mt-1 font-normal">
              <option value="">Vælg et ord</option>
              {b.words.map((w) => <option key={w} value={w}>{w} ({s.words.find((x) => x.text === w)?.points} p)</option>)}
            </select>
          </label>
          <label className="text-sm font-semibold">Hvor mange gange siger han Danmark/-s?
            <input type="number" inputMode="numeric" min={0} max={99} value={danmark} disabled={s.locked} onChange={(e) => setDanmark(e.target.value)} className="field mt-1 font-normal num" />
            <span className="mt-1 block font-normal text-muted">Afgør det, hvis I står lige. “Gud bevare Danmark” tæller med.</span>
          </label>
        </>
      )}
      <div className="flex items-center gap-3 sm:col-span-2">
        <button disabled={busy} className="btn-primary">Gem pladen</button>
        {msg && <p role={msg.ok ? 'status' : 'alert'} className={`text-sm ${msg.ok ? '' : 'text-danger'}`}>{msg.text}</p>}
      </div>
    </form>
  );
}
