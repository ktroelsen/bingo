import { expect, test } from 'vitest';
import type { Board } from './api';
import { boardsPdf } from './pdf';

const board = (no: number): Board => ({ id: `B${no}`, kind: 'Bingo', no, name: null, words: ['Grønland', 'Færøerne', 'Kongeriget Danmark', 'Taknemmelig/-hed', 'Børn', 'Unge', '2026', 'Krig/-en'], bonus: 'Larven fra helvede', joker: null, danmark: null });

test('two boards on every page', () => {
  expect(boardsPdf([board(1)], []).getNumberOfPages()).toBe(1);
  expect(boardsPdf(Array.from({ length: 14 }, (_, i) => board(i + 1)), []).getNumberOfPages()).toBe(7);
});
