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
        if (word === null) {
          const won = !!board.bonus && !!info.get(board.bonus)?.hit;
          return (
            <li key="bonus" className={`relative flex min-h-20 flex-col items-center justify-center gap-1 rounded-xl px-1.5 pt-2 pb-4 text-center ${won ? 'bg-gold text-[#1c1917]' : 'bg-accent text-on-accent'}`}>
              <Crown className="h-6 w-6" />
              {board.bonus && <span lang="da" className="max-w-full text-sm leading-tight font-bold break-words hyphens-auto">{board.bonus}</span>}
              {board.bonus && <span className="text-xs">{won ? 'Vundet!' : 'Bonusord'}</span>}
              {board.bonus && <Chance n={info.get(board.bonus)?.chance} />}
            </li>
          );
        }
        const w = info.get(word);
        const hit = !!w?.hit;
        const joker = board.joker === word;
        return (
          <li key={word} className={`relative flex min-h-20 flex-col items-center justify-center rounded-xl border-2 px-1.5 pt-2 pb-4 text-center text-sm leading-tight font-semibold sm:text-base ${hit ? 'border-gold bg-chip-yellow' : 'border-line bg-surface'}`}>
            <span lang="da" className="max-w-full break-words hyphens-auto">{word}</span>
            {board.kind === 'Points' && <span className="mt-1 text-xs text-muted num">{joker ? `Joker: ${w!.points * 2} point` : `${w!.points} point`}</span>}
            {w && <Chance n={w.chance} />}
            {hit && <Check aria-label="Sagt" className="absolute top-1 right-1 h-4 w-4" />}
          </li>
        );
      })}
    </ul>
  );
}

/** The word's number, 1 for the likeliest, down in the corner. */
function Chance({ n }: { n?: number }) {
  return <span title="1 er det mest sandsynlige ord" className="absolute right-1.5 bottom-0.5 text-[0.7rem] leading-4 font-normal opacity-75 num">{n}</span>;
}
