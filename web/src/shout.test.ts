import { expect, test } from 'vitest';
import type { Standing, State } from './api';
import { bingos } from './components/Shout';

const state = (t: Partial<Standing>): State => ({
  version: 1, startsAt: '', locked: true, words: [], points: [], speech: null, checkedAt: null, checkError: null,
  boards: [{ id: 'B1', kind: 'Bingo', no: 1, name: 'Anna', words: [], joker: null, danmark: null }],
  bingo: [{ id: 'B1', rank: 1, hits: 0, points: 0, lineRank: null, fullRank: null, lineWord: null, fullWord: null, ...t }],
});
const row = { lineRank: 1, lineWord: 'Europa' }, full = { ...row, fullRank: 1, fullWord: 'Unge' };

test('a row and a full board are each shouted once', () => {
  expect(bingos(state({}), state(row))).toMatchObject([{ name: 'Anna · B1', full: false, word: 'Europa' }]);
  expect(bingos(state(row), state(full))).toMatchObject([{ full: true, word: 'Unge' }]);
  expect(bingos(state(full), state(full))).toEqual([]);
});
