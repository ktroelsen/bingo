import { Crown as CrownIcon, ExternalLink } from 'lucide-react';
import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import type { Board, Kind, Standing, State } from '../api';
import { useAuth } from '../auth';
import { KindTabs, useKind } from '../components/KindTabs';
import { PageHeader } from '../components/Layout';
import { same, time, who } from '../format';
import { useGame } from '../state';

export default function Home() {
  const s = useGame();
  const { user } = useAuth();
  const [kind, setKind] = useKind(s);
  const boards = new Map(s.boards.map((b) => [b.id, b]));
  const table = (kind === 'Bingo' ? s.bingo : s.points).map((t) => ({ t, b: boards.get(t.id)! }));
  const begun = s.words.some((w) => w.hit) || !!s.speech;

  return (
    <>
      <PageHeader title="Kongens nytårstale" />
      <Status s={s} />
      <KindTabs kind={kind} onChange={setKind} />
      {table.length === 0 ? (
        <p className="card p-6 text-center text-muted">
          Der er ingen plader i det her spil endnu. {user?.admin ? <Link to="/admin" className="font-semibold text-accent underline">Lav plader</Link> : 'Admin laver dem.'}
        </p>
      ) : (
        <>
          {begun && kind === 'Bingo' && <Prizes rows={table} none={s.speech ? 'Ingen' : 'Ingen endnu'} />}
          <ol className="card divide-y divide-line overflow-hidden">
            {table.map(({ t, b }) => (
              <li key={b.id}>
                <Link to={`/plade/${b.id}`} className={`flex items-center gap-3 px-4 py-3 hover:bg-soft ${same(b.name, user?.name) ? 'bg-chip-yellow' : ''}`}>
                  <span className={`w-7 shrink-0 text-center text-lg font-bold num ${begun && t.rank === 1 ? 'text-accent' : 'text-muted'}`}>{begun ? t.rank : '–'}</span>
                  <span className="min-w-0 flex-1">
                    <span className="block truncate font-semibold">{who(b)}{same(b.name, user?.name) && ' (dig)'}</span>
                    <span className="block text-sm text-muted">{detail(b, t, kind, s)}</span>
                  </span>
                  <span className="shrink-0 text-right font-bold num">{kind === 'Bingo' ? `${t.hits}/8` : `${t.points} p`}</span>
                </Link>
              </li>
            ))}
          </ol>
          <p className="mt-3 text-sm text-muted">
            {kind === 'Bingo'
              ? 'Falder bonusordet i midten, vinder pladen med det samme. Ellers vinder flest ord. Står det lige, er den foran, der først nåede så mange ord. Faldt det på samme ord, vinder den med den største rest: chancetallene for de felter, der mangler, lagt sammen.'
              : 'Flest point vinder. Står det lige, afgør gættet på “Danmark/-s” det, når talens tekst er hentet. Er gættet også lige godt, vinder den største rest: chancetallene for de felter, der mangler, lagt sammen.'}
          </p>
        </>
      )}
    </>
  );
}

function detail(b: Board, t: Standing, kind: Kind, s: State) {
  if (kind === 'Points') {
    const guess = b.danmark === null ? 'intet gæt på Danmark' : `gæt på Danmark: ${b.danmark}`;
    return `${t.hits}/12 ord, ${s.locked && b.joker ? `joker: ${b.joker}, ` : ''}${guess}, rest ${t.rest}`;
  }
  if (t.bonus) return `Vundet på bonusordet “${b.bonus}”`;
  if (t.fullRank) return `Fuld plade på “${t.fullWord}”, rest ${t.rest}`;
  if (!t.lastWord) return 'Ingen ord endnu';
  return `${t.hits}. ord: “${t.lastWord}”, ${t.lineRank ? `række på “${t.lineWord}”` : 'ingen række'}, rest ${t.rest}`;
}

function Prizes({ rows, none }: { rows: { t: Standing; b: Board }[]; none: string }) {
  const names = (first: (t: Standing) => boolean) => rows.filter(({ t }) => first(t)).map(({ b }) => who(b)).join(', ');
  const bonus = names((t) => t.bonus);
  const line = names((t) => t.lineRank === 1), full = names((t) => t.fullRank === 1);
  return (
    <dl className="mb-4 grid gap-3 sm:grid-cols-2">
      {[...(bonus ? [['Vundet på bonusord', bonus]] : []), ['Første række', line], ['Første fulde plade', full]].map(([label, value]) => (
        <div key={label} className="card p-4">
          <dt className="flex items-center gap-2 text-sm text-muted"><CrownIcon className="h-4 w-4 text-gold" /> {label}</dt>
          <dd className="mt-1 font-bold break-words">{value || none}</dd>
        </div>
      ))}
    </dl>
  );
}

export function Status({ s }: { s: State }) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => { const t = setInterval(() => setNow(Date.now()), 15_000); return () => clearInterval(t); }, []);
  const left = Math.ceil((new Date(s.startsAt).getTime() - now) / 60_000);
  const box = (cls: string, title: string, text: React.ReactNode) => (
    <div role="status" className={`mb-5 rounded-2xl px-4 py-3 ${cls}`}><p className="font-bold">{title}</p><p className="text-sm">{text}</p></div>
  );
  if (s.speech?.rehearsal) return box('bg-chip-blue', `Generalprøve med talen fra ${s.speech.year}`, 'Det her er ikke aftenens resultat. Prøven ryddes af sig selv, når talen begynder.');
  if (s.speech) {
    return box('bg-chip-green', 'Resultatet er afgjort',
      <>Tjekket mod talens tekst kl. {time(s.speech.at)}. Han sagde Danmark/-s {s.speech.danmark} gange.{' '}
        {s.speech.url && <a href={s.speech.url} target="_blank" rel="noreferrer" className="inline-flex items-center gap-1 font-semibold underline">Læs talen <ExternalLink className="h-3.5 w-3.5" /></a>}</>);
  }
  if (s.locked) return box('bg-chip-yellow', 'Foreløbig stilling', `Vi leder efter talens tekst på kongehuset.dk hvert minut${s.checkedAt ? `, sidst kl. ${time(s.checkedAt)}` : ''}. Den afgør det endelige resultat.`);
  return box('bg-chip-yellow', left > 0 ? `Talen begynder kl. ${time(s.startsAt)}` : 'Talen begynder nu',
    left > 0 ? `Om ${left >= 60 ? `${Math.floor(left / 60)} t. ` : ''}${left % 60} min. Vælg joker og gæt i pointspillet inden da.` : 'Følg med her.');
}
