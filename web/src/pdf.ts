import { jsPDF } from 'jspdf';
import type { Board, Word } from './api';

// Two boards on an A4 page, one on each half, with a dashed line to cut along.
const W = 210, HALF = 148.5, M = 14;
const RED = '#a3152f', GOLD = '#d99a12', INK = '#1c1917', MUTED = '#6b625a', LINE = '#b9afa4';

export function boardsPdf(boards: Board[], words: Word[]) {
  const pdf = new jsPDF({ unit: 'mm', format: 'a4' });
  const points = new Map(words.map((w) => [w.text, w.points]));
  boards.forEach((b, i) => {
    if (i > 0 && i % 2 === 0) pdf.addPage();
    if (i % 2 === 0 && i + 1 < boards.length) {
      pdf.setDrawColor(LINE).setLineWidth(0.2).setLineDashPattern([2, 2], 0).line(0, HALF, W, HALF).setLineDashPattern([], 0);
    }
    draw(pdf, b, points, i % 2 === 0 ? 0 : HALF);
  });
  return pdf;
}

function draw(pdf: jsPDF, b: Board, points: Map<string, number>, y0: number) {
  const bingo = b.kind === 'Bingo';
  pdf.setTextColor(RED).setFont('helvetica', 'bold').setFontSize(20).text(bingo ? 'Nytårsbingo' : 'Nytårspoint', M, y0 + 17);
  pdf.setTextColor(MUTED).setFont('helvetica', 'normal').setFontSize(10).text('Kongens nytårstale 2026', M, y0 + 22.5);
  pdf.setTextColor(INK).setFont('helvetica', 'bold').setFontSize(20).text(b.id, W - M, y0 + 17, { align: 'right' });
  pdf.setFont('helvetica', 'normal').setFontSize(12);
  if (b.name) pdf.text(b.name, W - M, y0 + 22.5, { align: 'right' });
  else pdf.text('Navn: ______________________', W - M, y0 + 22.5, { align: 'right' });

  const rows = bingo ? 3 : 4, top = y0 + 27, bottom = y0 + HALF - (bingo ? 17 : 20);
  const w = (W - 2 * M) / 3, h = (bottom - top) / rows;
  const cells: (string | null)[] = bingo ? [...b.words.slice(0, 4), null, ...b.words.slice(4)] : b.words;
  cells.forEach((word, i) => {
    const x = M + (i % 3) * w, y = top + Math.floor(i / 3) * h;
    pdf.setDrawColor(RED).setLineWidth(0.5).rect(x, y, w, h);
    if (word === null) return crown(pdf, x + w / 2, y + h / 2, 0.42);
    fit(pdf, word, x + w / 2, y + h / 2 - (bingo ? 0 : 2), w - 6);
    if (!bingo) {
      const p = points.get(word)!;
      pdf.setTextColor(MUTED).setFont('helvetica', 'normal').setFontSize(10)
        .text(word === b.joker ? `Joker: ${p * 2} point` : `${p} point`, x + w / 2, y + h - 3.5, { align: 'center' });
    }
  });

  pdf.setTextColor(INK).setFont('helvetica', 'normal').setFontSize(11);
  if (!bingo) {
    pdf.text(`Joker (tæller dobbelt): ${b.joker ?? '____________________'}`, M, bottom + 7);
    pdf.text(`Han siger Danmark/-s ${b.danmark ?? '_____'} gange`, W - M, bottom + 7, { align: 'right' });
  }
  pdf.setTextColor(MUTED).setFontSize(9)
    .text(bingo ? 'Kryds af, når ordet falder. En hel vandret række er første præmie, fuld plade er hovedpræmien. Kronen er gratis.'
      : 'Kryds af, når ordet falder, og læg pointene sammen. Skriv joker og gæt, før talen begynder.', M, bottom + (bingo ? 6 : 13));
}

/** As large as fits: long words get smaller, phrases may take two lines. */
function fit(pdf: jsPDF, word: string, x: number, y: number, width: number) {
  pdf.setTextColor(INK).setFont('helvetica', 'bold');
  for (let size = 17; ; size--) {
    pdf.setFontSize(size);
    const lines = pdf.splitTextToSize(word, width) as string[];
    // splitTextToSize breaks inside a word that is too wide; that is a reason to go smaller, not to break.
    const whole = lines.join(' ').replace(/\s+/g, ' ') === word;
    if ((whole && lines.length <= 2) || size <= 8) {
      const step = size * 0.42;
      lines.forEach((l, i) => pdf.text(l, x, y + size * 0.13 + (i - (lines.length - 1) / 2) * step, { align: 'center' }));
      return;
    }
  }
}

/** components/Logo's crown, centred on x, y. */
function crown(pdf: jsPDF, x: number, y: number, k: number) {
  const px = (v: number) => x + (v - 32) * k, py = (v: number) => y + (v - 31) * k;
  const pts = [[14, 22], [23, 31], [32, 16], [41, 31], [50, 22], [48, 42], [16, 42]];
  pdf.setFillColor(GOLD);
  pdf.lines(pts.slice(1).map(([a, b], i) => [(a - pts[i][0]) * k, (b - pts[i][1]) * k]), px(14), py(22), [1, 1], 'F', true);
  pdf.rect(px(16), py(45), 32 * k, 5 * k, 'F');
  for (const [a, b] of [[14, 20], [32, 14], [50, 20]]) pdf.circle(px(a), py(b), 3.5 * k, 'F');
}
