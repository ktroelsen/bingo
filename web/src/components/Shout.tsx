import { PartyPopper, X } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router';
import type { State } from '../api';
import { who } from '../format';

type News = { id: string; name: string; kind: 'bonus' | 'full' | 'line'; word: string };

const ORDER = ['bonus', 'full', 'line'];
const TITLE = { bonus: 'BONUSORD! Vinder', full: 'BINGO! Fuld plade', line: 'Række' };

/** The boards that got a row, a full board or their bonus word between two states. */
export function bingos(before: State, after: State): News[] {
  const old = new Map(before.bingo.map((t) => [t.id, t]));
  return after.bingo.flatMap((t): News[] => {
    const o = old.get(t.id), b = after.boards.find((x) => x.id === t.id);
    if (!o || !b) return [];
    if (t.bonus && !o.bonus) return [{ id: t.id, name: who(b), kind: 'bonus', word: b.bonus! }];
    if (t.fullRank && !o.fullRank) return [{ id: t.id, name: who(b), kind: 'full', word: t.fullWord! }];
    if (t.lineRank && !o.lineRank) return [{ id: t.id, name: who(b), kind: 'line', word: t.lineWord! }];
    return [];
  });
}

/** Tells everyone, on every page, the moment a board gets bingo during the speech. */
export default function Shout({ state }: { state: State }) {
  const last = useRef(state);
  const [news, setNews] = useState<News[]>([]);
  useEffect(() => {
    const found = state.speech ? [] : bingos(last.current, state); // the text settles everything at once: see the standings
    last.current = state;
    if (state.speech) setNews([]);
    else if (found.length) setNews(found.sort((a, b) => ORDER.indexOf(a.kind) - ORDER.indexOf(b.kind)));
  }, [state]);
  useEffect(() => {
    if (!news.length) return;
    const t = setTimeout(() => setNews([]), 12_000);
    return () => clearTimeout(t);
  }, [news]);
  if (!news.length) return null;
  return (
    <div role="alert" className="fixed inset-x-3 bottom-[calc(5rem+env(safe-area-inset-bottom))] z-20 mx-auto flex max-w-md items-start gap-3 rounded-2xl bg-accent p-4 text-on-accent shadow-xl md:bottom-6">
      <PartyPopper className="mt-0.5 h-6 w-6 shrink-0" />
      <ul className="min-w-0 flex-1 space-y-1">
        {news.slice(0, 4).map((n) => (
          <li key={n.id}><Link to={`/plade/${n.id}`} className="block"><span className="font-bold">{TITLE[n.kind]}: {n.name}</span> <span className="text-sm">på “{n.word}”</span></Link></li>
        ))}
        {news.length > 4 && <li className="text-sm">og {news.length - 4} plader mere</li>}
      </ul>
      <button onClick={() => setNews([])} aria-label="Luk" className="-m-2 grid h-11 w-11 shrink-0 place-items-center"><X className="h-5 w-5" /></button>
    </div>
  );
}
