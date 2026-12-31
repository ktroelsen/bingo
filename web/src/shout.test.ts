import { expect, test } from 'vitest';
import type { Standing, State } from './api';
import { bingos } from './components/Shout';

const state = (t: Partial<Standing>): State => ({
  version: 1, startsAt: '', locked: true, words: [], points: [], speech: null, checkedAt: null, checkError: null, claude: { ready: false, busy: false, error: null },
  boards: [{ id: 'B1', kind: 'Bingo', no: 1, name: 'Anna', words: [], bonus: 'Skibidi', joker: null, danmark: null }],
  bingo: [{ id: 'B1', rank: 1, hits: 0, points: 0, fullRank: null, fullWord: null, lastWord: null, high: 0, bonus: false, ...t }],
});
const full = { fullRank: 1, fullWord: 'Unge' };

test('a full board and a bonus word are each shouted once', () => {
  expect(bingos(state({}), state(full))).toMatchObject([{ name: 'Anna · B1', kind: 'full', word: 'Unge' }]);
  expect(bingos(state({}), state({ bonus: true }))).toMatchObject([{ kind: 'bonus', word: 'Skibidi' }]);
  expect(bingos(state(full), state(full))).toEqual([]);
});
