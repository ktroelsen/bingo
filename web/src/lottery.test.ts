import { expect, test } from 'vitest';
import type { Board } from './api';
import { draw, sharedChance } from './lottery';

const board = (id: string, ...words: string[]): Board => ({ id, kind: 'Bingo', no: 1, name: null, words, bonus: 'Skibidi', joker: null, danmark: null });
const numbers = new Map([['a', 1], ['b', 2], ['c', 3], ['d', 4]]);

test('the draw stops at the first full board, and the highest number settles a tie', () => {
  const boards = [board('B1', 'a', 'b'), board('B2', 'a', 'c'), board('B3', 'd', 'c')];
  for (let i = 0; i < 300; i++) {
    const { order, winners } = draw(boards, numbers);
    const full = (b: Board, said: string[]) => b.words.every((w) => said.includes(w));
    expect(boards.some((b) => full(b, order.slice(0, -1)))).toBe(false);
    expect(winners.map((b) => b.id).sort()).toEqual(boards.filter((b) => full(b, order)).map((b) => b.id));
    if (winners.length > 1) expect(winners[0].id).toBe(winners.some((b) => b.id === 'B3') ? 'B3' : 'B2');
    expect(order).not.toContain('Skibidi');
  }
});

test('the chance of sharing is right where it can be worked out', () => {
  // Full together exactly when the shared word comes last of the three: one time in three.
  expect(sharedChance([board('B1', 'a', 'b'), board('B2', 'a', 'c')])).toBeCloseTo(1 / 3, 1);
  expect(sharedChance([board('B1', 'a', 'b'), board('B2', 'c', 'd')])).toBe(0);
});
