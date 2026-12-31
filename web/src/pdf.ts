import { jsPDF } from 'jspdf';
import type { Board, Word } from './api';

// Two boards on an A4 page, one on each half, with a dashed line to cut along.
const W = 210, HALF = 148.5, M = 14;
const INK = '#1c1917';

/** panel: the sky and the bonus field. outline: drawn around them when they are not filled with a colour. */
type Look = { panel: string; onPanel: string; gold: string; badge: string; onBadge: string; outline: string | null; red: string; muted: string; cut: string };
const COLOR: Look = { panel: '#14213d', onPanel: '#ffffff', gold: '#e8b33a', badge: '#e8b33a', onBadge: '#14213d', outline: null, red: '#d6334c', muted: '#6b625a', cut: '#b9afa4' };
// White paper and black lines: no large dark areas and no greys a laser printer turns into dots.
const MONO: Look = { panel: '#ffffff', onPanel: '#000000', gold: '#000000', badge: '#ffffff', onBadge: '#000000', outline: '#000000', red: '#000000', muted: '#000000', cut: '#000000' };

export function boardsPdf(boards: Board[], words: Word[], mono = false) {
  const c = mono ? MONO : COLOR;
  const pdf = new jsPDF({ unit: 'mm', format: 'a4' });
  const info = new Map(words.map((w) => [w.text, w]));
  boards.forEach((b, i) => {
    if (i > 0 && i % 2 === 0) pdf.addPage();
    if (i % 2 === 0 && i + 1 < boards.length) {
      pdf.setDrawColor(c.cut).setLineWidth(0.2).setLineDashPattern([2, 2], 0).line(0, HALF, W, HALF).setLineDashPattern([], 0);
    }
    draw(pdf, c, b, info, i % 2 === 0 ? 0 : HALF);
  });
  return pdf;
}

function draw(pdf: jsPDF, c: Look, b: Board, info: Map<string, Word>, y0: number) {
  const bingo = b.kind === 'Bingo';
  sky(pdf, c, y0 + 7);
  pdf.setTextColor(c.gold).setFont('times', 'bolditalic').setFontSize(30).text(bingo ? 'Nytårsbingo' : 'Nytårspoint', M + 7, y0 + 20.5);
  pdf.setTextColor(c.onPanel).setFont('helvetica', 'normal').setFontSize(10.5).text('Kongens nytårstale 2026', M + 7.5, y0 + 27.5);
  // The number, big enough to call across the table.
  pdf.setFillColor(c.badge).setDrawColor(c.outline ?? c.badge).setLineWidth(1).roundedRect(W - M - 34, y0 + 11, 28, 18, 3, 3, 'FD');
  pdf.setTextColor(c.onBadge).setFontSize(8.5).text('PLADE NR.', W - M - 20, y0 + 15.5, { align: 'center' });
  pdf.setFont('helvetica', 'bold').setFontSize(27).text(b.id, W - M - 20, y0 + 26, { align: 'center' });
  pdf.setTextColor(INK).setFont('helvetica', 'normal').setFontSize(12);
  pdf.text(b.name ? `Navn: ${b.name}` : 'Navn: ______________________________', M, y0 + 40);
  pdf.setTextColor(c.red).setFont('times', 'bolditalic').setFontSize(14).text('Godt nytår!', W - M, y0 + 40, { align: 'right' });

  const rows = bingo ? 3 : 4, top = y0 + 43.5, bottom = y0 + HALF - (bingo ? 13 : 19);
  const w = (W - 2 * M) / 3, h = (bottom - top) / rows;
  const cells: (string | null)[] = bingo ? [...b.words.slice(0, 4), null, ...b.words.slice(4)] : b.words;
  // The number (1 is the likeliest word): just that, right down in the corner.
  const corner = (chance: number | undefined, right: number, base: number) => pdf.setFontSize(8).text(`${chance ?? ''}`, right, base, { align: 'right' });
  cells.forEach((word, i) => {
    const x = M + (i % 3) * w, y = top + Math.floor(i / 3) * h;
    pdf.setDrawColor(c.gold).setLineWidth(0.7);
    if (word === null) {
      pdf.setFillColor(c.panel).roundedRect(x + 1, y + 1, w - 2, h - 2, 2.5, 2.5, 'FD');
      if (c.outline) pdf.roundedRect(x + 2.2, y + 2.2, w - 4.4, h - 4.4, 1.8, 1.8, 'S'); // a double line sets it apart
      for (const [dx, dy, r] of [[-22, -7, 1.6], [-14, -9.5, 0.9], [22, -6.5, 1.3], [15, -9.5, 1.1]]) star(pdf, x + w / 2 + dx, y + h / 2 + dy, r, dx < 0 ? c.onPanel : c.gold);
      if (!b.bonus) return crown(pdf, c, x + w / 2, y + h / 2, 0.42);
      crown(pdf, c, x + w / 2, y + 8, 0.2);
      fit(pdf, b.bonus, x + w / 2, y + h / 2 + 2, w - 10, 13, c.gold);
      pdf.setTextColor(c.onPanel).setFont('helvetica', 'normal').setFontSize(8.5).text('BONUSORD: sagt = vundet', x + w / 2, y + h - 4.5, { align: 'center' });
      corner(info.get(b.bonus)?.chance, x + w - 3.4, y + h - 3.4);
      return;
    }
    pdf.roundedRect(x + 1, y + 1, w - 2, h - 2, 2.5, 2.5, 'S');
    fit(pdf, word, x + w / 2, y + h / 2 - (bingo ? 0 : 2), w - 8, bingo ? 17 : 11);
    const { points: p = 0, chance = 0 } = info.get(word) ?? {};
    pdf.setTextColor(c.muted).setFont('helvetica', 'normal');
    corner(chance, x + w - 2.6, y + h - 2.6);
    if (!bingo) pdf.setFontSize(10).text(`${word === b.joker ? `Joker: ${p * 2}` : p} point`, x + w / 2, y + h - 4, { align: 'center' });
  });

  pdf.setTextColor(INK).setFont('helvetica', 'normal').setFontSize(11);
  if (!bingo) {
    pdf.text(`Joker (tæller dobbelt): ${b.joker ?? '____________________'}`, M, bottom + 5.5);
    pdf.text(`Han siger Danmark/-s ${b.danmark ?? '_____'} gange`, W - M, bottom + 5.5, { align: 'right' });
  }
  const note = bingo ? 'Først med fuld plade vinder (midten tæller ikke med). Bonusordet vinder også. Uafgjort: højeste tal, der er krydset af, vinder.'
    : 'Kryds af, og læg pointene sammen. Skriv joker og gæt før talen. Uafgjort: bedste gæt, så højeste tal, der er krydset af.';
  pdf.setTextColor(c.muted).setFontSize(9);
  pdf.setFontSize(Math.min(9, 9 * (W - 2 * M) / pdf.getTextWidth(note))).text(note, M, bottom + (bingo ? 5 : 11)); // never past the edge
}

/** The night sky across the top: fireworks and stars between the title and the number. */
function sky(pdf: jsPDF, c: Look, y: number) {
  pdf.setFillColor(c.panel).setDrawColor(c.outline ?? c.panel).setLineWidth(0.7).roundedRect(M, y, W - 2 * M, 26, 4, 4, 'FD');
  burst(pdf, 108, y + 11, 8.5, 16, c.gold);
  burst(pdf, 128, y + 15.5, 6.5, 14, c.red);
  burst(pdf, 145, y + 9, 5.5, 12, c.onPanel);
  for (const [x, dy, r] of [[93, 5, 1], [97, 20, 1.4], [118, 4.5, 0.8], [117, 22, 1], [137, 4, 1], [140, 21.5, 1.3], [152, 19, 0.8], [87, 13, 0.7], [18, 5, 0.8]])
    star(pdf, x, y + dy, r, r > 1.2 ? c.gold : c.onPanel);
}

/** One firework: rays that alternate long and short, with a spark at the end. */
function burst(pdf: jsPDF, x: number, y: number, r: number, rays: number, color: string) {
  pdf.setDrawColor(color).setFillColor(color).setLineWidth(0.35);
  for (let i = 0; i < rays; i++) {
    const a = (i / rays) * 2 * Math.PI, end = i % 2 ? r * 0.68 : r;
    pdf.line(x + Math.cos(a) * r * 0.25, y + Math.sin(a) * r * 0.25, x + Math.cos(a) * end * 0.86, y + Math.sin(a) * end * 0.86);
    pdf.circle(x + Math.cos(a) * end, y + Math.sin(a) * end, i % 2 ? 0.3 : 0.45, 'F');
  }
}

function star(pdf: jsPDF, x: number, y: number, r: number, color: string) {
  const p = Array.from({ length: 8 }, (_, i) => {
    const a = (i / 8) * 2 * Math.PI, d = i % 2 ? r * 0.32 : r;
    return [x + Math.sin(a) * d, y - Math.cos(a) * d];
  });
  pdf.setFillColor(color).lines(p.slice(1).map(([a, b], i) => [a - p[i][0], b - p[i][1]]), p[0][0], p[0][1], [1, 1], 'F', true);
}

/** As large as fits: long words get smaller, phrases may take two lines from the size where the cell has room for them. */
function fit(pdf: jsPDF, word: string, x: number, y: number, width: number, twoLinesFrom: number, color = INK) {
  pdf.setTextColor(color).setFont('helvetica', 'bold');
  for (let size = 17; ; size--) {
    pdf.setFontSize(size);
    const lines = pdf.splitTextToSize(word, width) as string[];
    // splitTextToSize breaks inside a word that is too wide; that is a reason to go smaller, not to break.
    const whole = lines.join(' ').replace(/\s+/g, ' ') === word;
    if ((whole && lines.length <= (size <= twoLinesFrom ? 2 : 1)) || size <= 8) {
      const step = size * 0.42;
      lines.forEach((l, i) => pdf.text(l, x, y + size * 0.13 + (i - (lines.length - 1) / 2) * step, { align: 'center' }));
      return;
    }
  }
}

/** components/Logo's crown, centred on x, y. */
function crown(pdf: jsPDF, c: Look, x: number, y: number, k: number) {
  const px = (v: number) => x + (v - 32) * k, py = (v: number) => y + (v - 31) * k;
  const pts = [[14, 22], [23, 31], [32, 16], [41, 31], [50, 22], [48, 42], [16, 42]];
  pdf.setFillColor(c.gold);
  pdf.lines(pts.slice(1).map(([a, b], i) => [(a - pts[i][0]) * k, (b - pts[i][1]) * k]), px(14), py(22), [1, 1], 'F', true);
  pdf.rect(px(16), py(45), 32 * k, 5 * k, 'F');
  for (const [a, b] of [[14, 20], [32, 14], [50, 20]]) pdf.circle(px(a), py(b), 3.5 * k, 'F');
}
