import { useState, type FormEvent, type ReactNode } from 'react';
import { Link } from 'react-router';
import { errorMessage, type Kind, type State } from '../api';
import { adminErrorMessage, useAuth } from '../auth';
import { KINDS } from '../components/KindTabs';
import { PageHeader } from '../components/Layout';
import { time } from '../format';
import { useGame, useStateCtx } from '../state';

export default function Admin() {
  const { user } = useAuth();
  return <><PageHeader title="Admin" />{user?.admin ? <Tools /> : <CodeForm />}</>;
}

function CodeForm() {
  const { becomeAdmin } = useAuth();
  const [code, setCode] = useState('');
  const [error, setError] = useState<string | null>(null);
  async function submit(e: FormEvent) {
    e.preventDefault();
    try { await becomeAdmin(code); } catch (err) { setError(adminErrorMessage(err)); setCode(''); }
  }
  return (
    <form onSubmit={submit} className="card max-w-sm p-5">
      <label htmlFor="code" className="mb-2 block font-semibold">Admin-kode</label>
      <input id="code" type="password" autoComplete="current-password" value={code} onChange={(e) => setCode(e.target.value)} className="field" />
      {error && <p role="alert" className="mt-3 text-sm text-danger">{error}</p>}
      <button disabled={!code} className="btn-primary mt-4 w-full">Åbn admin</button>
    </form>
  );
}

/** Runs one change and says how it went, next to the buttons that made it. */
function useRun() {
  const { change } = useStateCtx();
  const [busy, setBusy] = useState(false);
  const [msg, setMsg] = useState<{ ok: boolean; text: string } | null>(null);
  async function run(path: string, init: Parameters<typeof change>[1], done: string | ((s: State) => string)) {
    setBusy(true); setMsg(null);
    try {
      const s = await change(path, init);
      const text = typeof done === 'string' ? done : done(s);
      if (text) setMsg({ ok: true, text });
      return true;
    } catch (err) { setMsg({ ok: false, text: errorMessage(err) }); return false; } finally { setBusy(false); }
  }
  const note: ReactNode = msg && <p role={msg.ok ? 'status' : 'alert'} className={`mt-3 text-sm ${msg.ok ? '' : 'text-danger'}`}>{msg.text}</p>;
  return { busy, run, note };
}

function Tools() {
  return <div className="space-y-5"><MakeBoards /><WordsLink /><SpeechTools /><Cleanup /></div>;
}

function WordsLink() {
  return (
    <section className="card p-5">
      <h2 className="mb-1 text-xl font-bold">Ordlisten</h2>
      <p className="mb-3 text-sm text-muted">Se alle ord, og tilføj, ret eller slet dem.</p>
      <Link to="/admin/ord" className="btn-quiet">Åbn ordlisten</Link>
    </section>
  );
}

function MakeBoards() {
  const s = useGame();
  const { busy, run, note } = useRun();
  const [kind, setKind] = useState<Kind>('Bingo');
  const [count, setCount] = useState('14');
  const [names, setNames] = useState('');
  const list = names.split('\n').map((n) => n.trim()).filter(Boolean);
  const n = Math.max(Math.floor(Number(count)) || 0, list.length);
  const has = s.boards.filter((b) => b.kind === kind).length;
  async function submit(e: FormEvent) {
    e.preventDefault();
    await run('/api/boards', { method: 'POST', json: { kind, count: n, names: list } }, `${n} ${n === 1 ? 'plade' : 'plader'} lavet. Hent dem under Plader.`);
  }
  return (
    <form onSubmit={submit} className="card p-5">
      <h2 className="mb-3 text-xl font-bold">Lav plader</h2>
      <div className="grid gap-4 sm:grid-cols-2">
        <label className="text-sm font-semibold">Spil
          <select value={kind} onChange={(e) => setKind(e.target.value as Kind)} className="field mt-1 font-normal">
            {(Object.keys(KINDS) as Kind[]).map((k) => <option key={k} value={k}>{KINDS[k]}</option>)}
          </select>
        </label>
        <label className="text-sm font-semibold">Antal
          <input type="number" inputMode="numeric" min={1} max={100} value={count} onChange={(e) => setCount(e.target.value)} className="field mt-1 font-normal num" />
        </label>
        <label className="text-sm font-semibold sm:col-span-2">Navne, ét på hver linje (valgfrit)
          <textarea rows={5} value={names} onChange={(e) => setNames(e.target.value)} className="field mt-1 font-normal" />
        </label>
      </div>
      <button disabled={busy || n < 1} className="btn-primary mt-4">Lav {n} {n === 1 ? 'plade' : 'plader'}</button>
      {has > 0 && <p className="mt-3 text-sm text-muted">Der er allerede {has} i {KINDS[kind].toLowerCase()}. De nye lægges til.</p>}
      {note}
    </form>
  );
}

function SpeechTools() {
  const s = useGame();
  const { busy, run, note } = useRun();
  const [text, setText] = useState('');
  const real = s.speech && !s.speech.rehearsal;
  return (
    <section className="card p-5">
      <h2 className="mb-3 text-xl font-bold">Talens tekst</h2>
      <p className="mb-3 text-sm text-muted">
        {s.speech ? `${s.speech.rehearsal ? 'Generalprøve med' : 'Hentet:'} talen fra ${s.speech.year}, kl. ${time(s.speech.at)}, fra ${s.speech.url ? new URL(s.speech.url).hostname.replace(/^www\./, '') : 'indsat tekst'}. Henter du igen, regnes alt om.`
          : `Hentes af sig selv hvert minut fra kl. ${time(s.startsAt)}.${s.checkError ? ` ${s.checkError}` : ''}`}
      </p>
      <div className="flex flex-wrap gap-2">
        <button disabled={busy} onClick={() => void run('/api/speech/fetch', { method: 'POST', json: { rehearsal: false } }, 'Talen er hentet, og alt er regnet om.')} className="btn-quiet">Hent fra kongehuset.dk nu</button>
        {(s.locked || !real) && <button disabled={busy || s.claude.busy || !s.claude.ready} onClick={() => void run('/api/speech/claude', { method: 'POST' }, '')} className="btn-quiet">
          {s.claude.busy ? 'Claude leder…' : s.locked ? 'Lad Claude lede på nettet' : `Prøv Claude med talen fra ${new Date(s.startsAt).getFullYear() - 1}`}</button>}
        {!s.locked && !real && <button disabled={busy} onClick={() => void run('/api/speech/fetch', { method: 'POST', json: { rehearsal: true } }, 'Generalprøven kører. Se stillingen.')} className="btn-quiet">Generalprøve med sidste års tale</button>}
        {s.speech && <button disabled={busy} onClick={() => { if (!real || confirm('Fjern talen? Så gælder de ord, du har trykket på, igen.')) void run('/api/speech', { method: 'DELETE' }, 'Teksten er fjernet.'); }} className="btn-quiet">{real ? 'Fjern teksten' : 'Slut generalprøven'}</button>}
      </div>
      {s.claude.busy && <p role="status" className="mt-3 text-sm">Claude leder efter talen. Det tager typisk et par minutter, og resultatet kommer af sig selv.</p>}
      {s.claude.error && !s.claude.busy && <p role="alert" className="mt-3 text-sm text-danger">{s.claude.error}</p>}
      {!s.claude.ready && <p className="mt-3 text-sm text-muted">Claude kan først lede, når CLAUDE_API_KEY er lagt i GitHub.</p>}
      {s.locked && (
        <div className="mt-4">
          <label className="text-sm font-semibold">Eller sæt hele talen ind her
            <textarea rows={5} value={text} onChange={(e) => setText(e.target.value)} className="field mt-1 font-normal" />
          </label>
          <button disabled={busy || !text.trim()} onClick={() => void run('/api/speech', { method: 'POST', json: { text } }, 'Resultatet er afgjort.').then((ok) => { if (ok) setText(''); })} className="btn-primary mt-3">Afgør med den tekst</button>
        </div>
      )}
      {note}
    </section>
  );
}

function Cleanup() {
  const s = useGame();
  const { busy, run, note } = useRun();
  const called = s.words.some((w) => w.hit) && !s.speech;
  const kinds = (Object.keys(KINDS) as Kind[]).filter((k) => s.boards.some((b) => b.kind === k));
  if (!called && kinds.length === 0) return note;
  return (
    <section className="card p-5">
      <h2 className="mb-3 text-xl font-bold">Ryd op</h2>
      <div className="flex flex-wrap gap-2">
        {called && <button disabled={busy} onClick={() => { if (confirm('Fjern alle krydser?')) void run('/api/calls', { method: 'DELETE' }, 'Krydserne er fjernet.'); }} className="btn-quiet">Fjern alle krydser</button>}
        {kinds.map((k) => <button key={k} disabled={busy} className="btn-quiet text-danger"
          onClick={() => { if (confirm(`Slet alle plader i ${KINDS[k].toLowerCase()}? Plader, der er printet, passer så ikke længere.`)) void run(`/api/boards?kind=${k}`, { method: 'DELETE' }, 'Pladerne er slettet.'); }}>Slet alle i {KINDS[k].toLowerCase()}</button>)}
      </div>
      {note}
    </section>
  );
}
