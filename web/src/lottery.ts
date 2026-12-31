import type { Board } from './api';

export type Draw = { /** The words up to and including the one that settled it. */ order: string[]; /** Full on that word, the winner first. */ winners: Board[] };

/** Calls the boards' ordinary words in a random order until a board is full. The bonus words are left out. */
export function draw(boards: Board[], number: Map<string, number>, random = Math.random): Draw {
  const words = [...new Set(boards.flatMap((b) => b.words))];
  const at = new Map<string, number>();
  for (let i = words.length - 1; i >= 0; i--) {
    const j = Math.floor(random() * (i + 1));
    [words[i], words[j]] = [words[j], words[i]];
    at.set(words[i], i);
  }
  let first = Infinity, winners: Board[] = [];
  for (const b of boards) {
    const full = Math.max(...b.words.map((w) => at.get(w)!));
    if (full < first) [first, winners] = [full, [b]];
    else if (full === first) winners.push(b);
  }
  // As in Rules.cs: the highest number wins, then the next highest.
  const numbers = (b: Board) => b.words.map((w) => number.get(w) ?? 0).sort((x, y) => y - x);
  winners.sort((a, b) => { const x = numbers(a), y = numbers(b), i = x.findIndex((n, k) => n !== y[k]); return i < 0 ? 0 : y[i] - x[i]; });
  return { order: words.slice(0, first + 1), winners };
}

/** How often two or more boards are full on the same word, 0–1, from many draws. */
export function sharedChance(boards: Board[], draws = 20_000, random = Math.random) {
  let shared = 0;
  for (let i = 0; i < draws; i++) if (draw(boards, new Map(), random).winners.length > 1) shared++;
  return shared / draws;
}
