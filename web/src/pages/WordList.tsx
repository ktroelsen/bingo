import { ArrowLeft, Search } from 'lucide-react';
import { useEffect, useState, type FormEvent } from 'react';
import { Link, Navigate } from 'react-router';
import { api, errorMessage, type State, type WordRow } from '../api';
import { useAuth } from '../auth';
import { PageHeader } from '../components/Layout';
import { useGame, useStateCtx } from '../state';

const FILTERS = { all: 'Alle', bingo: 'Bingo', bonus: 'Bonusord', forPoints: 'Pointspil' } as const;
type Filter = keyof typeof FILTERS;

/** "1,5" and "1.5" are both 1.5; anything else is null. */
const number = (s: string) => (/^\d+([.,]\d+)?$/.test(s.trim()) ? Number(s.trim().replace(',', '.')) : null);
const show = (n: number) => String(n).replace('.', ',');

/** The admin's word list: all of it, also the words on no board. */
export default function WordList() {
  const s = useGame();
  const { user } = useAuth();
  const { change } = useStateCtx();
  const [rows, setRows] = useState<WordRow[] | null>(null);
  const [q, setQ] = useState('');
  const [filter, setFilter] = useState<Filter>('all');
  const [open, setOpen] = useState<string | null>(null);
  const [failed, setFailed] = useState(false);
  const admin = !!user?.admin;
  useEffect(() => {
    if (!admin) return;
    let on = true;
    api<WordRow[]>('/api/words').then((r) => { if (on) { setRows(r); setFailed(false); } }, () => { if (on) setFailed(true); });
    return () => { on = false; };
  }, [admin, s.version]);
  if (!admin) return <Navigate to="/admin" replace />;

  const find = q.trim().toLocaleLowerCase('da');
  const shown = (rows ?? []).filter((w) => (filter === 'all' || w[filter]) && w.text.toLocaleLowerCase('da').includes(find));
  const save = (old: string | null, text: string, odds: number) => change('/api/words', { method: 'PUT', json: { old, text, odds } });
  return (
    <>
      <Link to="/admin" className="mb-3 inline-flex min-h-11 items-center gap-2 font-semibold text-muted"><ArrowLeft className="h-4 w-4" /> Admin</Link>
      <PageHeader title="Ordlisten" sub={rows ? `${rows.length} ord. Nr. 1 er det mest sandsynlige.` : undefined} />
      {failed && <p role="alert" className="mb-3 text-sm text-danger">Ordlisten kunne ikke hentes. Genindlæs siden.</p>}
      {s.locked ? <p className="card mb-5 p-4">Talen er begyndt, så ordene ligger fast.</p> : (
        <section className="card mb-5 p-4">
          <h2 className="mb-3 font-bold">Tilføj et ord</h2>
          <WordForm submit="Tilføj" save={(text, odds) => save(null, text, odds)} />
          <ul className="mt-3 list-disc space-y-1 pl-5 text-sm text-muted">
            <li>Odds op til 1,5 kommer på bingopladerne. Odds fra 25 kan blive bonusord. I pointspillet er point det samme som odds, højst 25.</li>
            <li>“Krig/-en” tæller både “krig” og “krigen”. Ellers tæller kun det, der står.</li>
            {s.boards.length > 0 && <li className="font-semibold text-fg">Der er lavet plader. Nye ord kommer kun på nye plader, og tallene i hjørnet kan flytte sig, når du ændrer listen. Hent og print PDF’en igen bagefter.</li>}
          </ul>
        </section>
      )}
      <label className="relative mb-3 block">
        <span className="sr-only">Find et ord</span>
        <Search className="absolute top-1/2 left-4 h-5 w-5 -translate-y-1/2 text-muted" />
        <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Find et ord" className="field pl-12" />
      </label>
      <div className="mb-3 flex flex-wrap gap-2">
        {(Object.keys(FILTERS) as Filter[]).map((f) => (
          <button key={f} aria-pressed={filter === f} onClick={() => setFilter(f)} className={`min-h-11 rounded-xl px-3 text-sm font-semibold ${filter === f ? 'bg-accent text-on-accent' : 'bg-soft'}`}>
            {FILTERS[f]} ({(rows ?? []).filter((w) => f === 'all' || w[f]).length})
          </button>
        ))}
      </div>
      {rows && shown.length === 0 && <p className="card p-6 text-center text-muted">Ingen ord passer.</p>}
      {shown.length > 0 && (
        <ul className="card divide-y divide-line">
          {shown.map((w) => (
            <li key={w.text}>
              <button disabled={s.locked} aria-expanded={open === w.text} onClick={() => setOpen(open === w.text ? null : w.text)} className="flex min-h-12 w-full items-center gap-3 px-4 py-2 text-left">
                <span className="w-8 shrink-0 text-right text-sm text-muted num">{w.number}</span>
                <span className="min-w-0 flex-1"><span className="block font-semibold break-words">{w.text}</span>
                  {w.boards.length > 0 && <span className="block text-sm text-muted">På {w.boards.length === 1 ? `plade ${w.boards[0]}` : `${w.boards.length} plader`}</span>}</span>
                <span className="shrink-0 text-sm text-muted num">odds {show(w.odds)}</span>
              </button>
              {open === w.text && !s.locked && (
                <div className="px-4 pb-4">
                  <WordForm word={w} submit="Gem" save={async (text, odds) => { const next = await save(w.text, text, odds); setOpen(null); return next; }}
                    remove={async () => { const next = await change(`/api/words?text=${encodeURIComponent(w.text)}`, { method: 'DELETE' }); setOpen(null); return next; }} />
                </div>
              )}
            </li>
          ))}
        </ul>
      )}
    </>
  );
}

function WordForm({ word, submit, save, remove }: { word?: WordRow; submit: string; save: (text: string, odds: number) => Promise<State>; remove?: () => Promise<State> }) {
  const [text, setText] = useState(word?.text ?? '');
  const [odds, setOdds] = useState(word ? show(word.odds) : '1,5');
  const [busy, setBusy] = useState(false);
  const [msg, setMsg] = useState<{ ok: boolean; text: string } | null>(null);
  const value = number(odds);
  async function run(what: () => Promise<State>, done?: string) {
    setBusy(true); setMsg(null);
    try { await what(); if (done) { setText(''); setMsg({ ok: true, text: done }); } } catch (err) { setMsg({ ok: false, text: errorMessage(err) }); } finally { setBusy(false); }
  }
  function send(e: FormEvent) {
    e.preventDefault();
    if (value === null) { setMsg({ ok: false, text: 'Skriv odds som et tal, fx 1,5.' }); return; }
    if (word && word.boards.length > 0 && text.trim() !== word.text && !confirm(`Ret ordet på ${word.boards.length === 1 ? 'pladen' : `alle ${word.boards.length} plader`}? Plader, der er printet, passer så ikke længere.`)) return;
    void run(() => save(text, value), word ? undefined : `“${text.trim()}” er tilføjet.`);
  }
  return (
    <form onSubmit={send}>
      <div className="flex flex-wrap items-end gap-3">
        <label className="min-w-40 flex-1 text-sm font-semibold">Ord
          <input value={text} maxLength={40} onChange={(e) => setText(e.target.value)} className="field mt-1 font-normal" />
        </label>
        <label className="w-24 text-sm font-semibold">Odds
          <input value={odds} inputMode="decimal" onChange={(e) => setOdds(e.target.value)} className="field mt-1 font-normal num" />
        </label>
        <button disabled={busy || !text.trim()} className="btn-primary">{submit}</button>
        {remove && <button type="button" disabled={busy} onClick={() => { if (confirm(`Slet “${word!.text}” fra listen?`)) void run(remove); }} className="btn-quiet text-danger">Slet</button>}
      </div>
      {msg && <p role={msg.ok ? 'status' : 'alert'} className={`mt-3 text-sm ${msg.ok ? '' : 'text-danger'}`}>{msg.text}</p>}
    </form>
  );
}
