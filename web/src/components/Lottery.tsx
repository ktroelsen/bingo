import { Dices } from 'lucide-react';
import { useMemo, useState } from 'react';
import { who } from '../format';
import { draw, sharedChance, type Draw } from '../lottery';
import { useGame } from '../state';

/** For fun: the words in a random order, and who would win. It lives on this phone only and never touches the game. */
export default function Lottery() {
  const s = useGame();
  const boards = s.boards.filter((b) => b.kind === 'Bingo');
  const key = JSON.stringify(boards.map((b) => b.words));
  // eslint-disable-next-line react-hooks/exhaustive-deps -- only new words change the chance, not a name
  const chance = useMemo(() => sharedChance(boards), [key]);
  const [result, setResult] = useState<Draw | null>(null);
  const [count, setCount] = useState(0);
  if (boards.length < 2) return null;
  return (
    <section className="card mt-5 p-4">
      <h2 className="font-bold">Prøv en lodtrækning</h2>
      <p className="mt-1 text-sm text-muted">Ordene trækkes i tilfældig rækkefølge, til den første plade er fuld. Bonusordene er ikke med. Det er kun for sjov og ændrer ikke spillet.</p>
      <button onClick={() => { setResult(draw(boards, new Map(s.words.map((w) => [w.text, w.chance])))); setCount(count + 1); }} className="btn-primary mt-3">
        <Dices className="h-4 w-4" /> {result ? 'Træk igen' : 'Træk lod'}
      </button>
      {result && (
        <div role="status" className="mt-4">
          <p className="text-sm text-muted">Lodtrækning nr. {count}</p>
          <p className="text-lg font-bold break-words">{who(result.winners[0])} vinder</p>
          <p className="text-sm">
            Fuld plade på “{result.order.at(-1)}” efter {result.order.length} ord.
            {result.winners.length > 1 && ` ${result.winners.slice(1).map(who).join(' og ')} fik fuld plade på samme ord, men ${who(result.winners[0])} vinder på de højeste tal.`}
          </p>
          <ol className="mt-3 flex flex-wrap gap-1.5 text-sm">
            {result.order.map((w, i) => (
              <li key={w} className={`rounded-lg px-2 py-1 ${result.winners[0].words.includes(w) ? 'bg-chip-yellow font-semibold' : 'bg-soft'}`}><span className="text-muted num">{i + 1}.</span> {w}</li>
            ))}
          </ol>
        </div>
      )}
      <p className="mt-4 text-sm">Chancen for, at to eller flere får fuld plade på samme ord: <strong className="num">ca. {Math.round(chance * 100)} %</strong> <span className="text-muted">(20.000 lodtrækninger med jeres {boards.length} plader).</span></p>
    </section>
  );
}
