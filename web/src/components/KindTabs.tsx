import { useState } from 'react';
import type { Kind, State } from '../api';

export const KINDS: Record<Kind, string> = { Bingo: 'Bingo', Points: 'Pointspil' };
const KEY = 'nytaarsbingo-kind';

/** The game being looked at: the last one chosen, or the one that has boards. */
export function useKind(s: State): [Kind, (k: Kind) => void] {
  const [kind, set] = useState<Kind>(() => {
    const has = (k: Kind) => s.boards.some((b) => b.kind === k);
    const last = sessionStorage.getItem(KEY);
    if ((last === 'Bingo' || last === 'Points') && has(last)) return last;
    return !has('Bingo') && has('Points') ? 'Points' : 'Bingo';
  });
  return [kind, (k) => { sessionStorage.setItem(KEY, k); set(k); }];
}

export function KindTabs({ kind, onChange }: { kind: Kind; onChange: (k: Kind) => void }) {
  return (
    <div role="group" aria-label="Spil" className="mb-5 grid grid-cols-2 gap-1 rounded-2xl bg-soft p-1">
      {(Object.keys(KINDS) as Kind[]).map((k) => (
        <button key={k} aria-pressed={k === kind} onClick={() => onChange(k)}
          className={`rounded-xl py-2.5 font-semibold ${k === kind ? 'bg-surface text-accent shadow-card' : 'text-muted'}`}>{KINDS[k]}</button>
      ))}
    </div>
  );
}
