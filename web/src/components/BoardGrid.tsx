import { Check } from 'lucide-react';
import type { Board, State } from '../api';
import { Crown } from './Logo';

/** A board as it looks on paper, with the words that have fallen filled in. */
export default function BoardGrid({ board, state }: { board: Board; state: State }) {
  const info = new Map(state.words.map((w) => [w.text, w]));
  const cells: (string | null)[] = board.kind === 'Bingo' ? [...board.words.slice(0, 4), null, ...board.words.slice(4)] : board.words;
  return (
    <ul className="grid grid-cols-3 gap-2">
      {cells.map((word) => {
        if (word === null) return <li key="crown" aria-label="Gratis felt" className="grid min-h-20 place-items-center rounded-xl bg-accent text-on-accent"><Crown className="h-10 w-10" /></li>;
        const w = info.get(word);
        const hit = !!w?.hit;
        const joker = board.joker === word;
        return (
          <li key={word} className={`relative flex min-h-20 flex-col items-center justify-center rounded-xl border-2 px-1.5 py-2 text-center text-sm leading-tight font-semibold sm:text-base ${hit ? 'border-gold bg-chip-yellow' : 'border-line bg-surface'}`}>
            <span lang="da" className="max-w-full break-words hyphens-auto">{word}</span>
            {board.kind === 'Points' && <span className="mt-1 text-xs text-muted num">{joker ? `Joker: ${w!.points * 2} point` : `${w!.points} point`}</span>}
            {hit && <Check aria-label="Sagt" className="absolute top-1 right-1 h-4 w-4" />}
          </li>
        );
      })}
    </ul>
  );
}
