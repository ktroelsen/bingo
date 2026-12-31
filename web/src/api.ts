// Thin fetch wrapper. Auth is a same-origin HttpOnly cookie, so nothing to attach here.
export class ApiError extends Error {
  // detail: the server's explanation (ProblemDetails 'detail', or a plain-text body), if any.
  constructor(public status: number, message: string, public detail?: string) {
    super(message);
  }
}

export async function api<T>(path: string, init?: RequestInit & { json?: unknown }): Promise<T> {
  const { json, ...rest } = init ?? {};
  let res: Response;
  try {
    res = await fetch(path, {
      ...rest,
      headers: json !== undefined ? { 'Content-Type': 'application/json', ...rest.headers } : rest.headers,
      body: json !== undefined ? JSON.stringify(json) : rest.body,
    });
  } catch (err) {
    if ((err as Error).name === 'AbortError') throw err;
    throw new ApiError(0, 'offline', 'Ingen forbindelse. Prøv igen, når du har net.');
  }
  // Read as text first: some endpoints answer with an empty body.
  const text = await res.text();
  if (!res.ok) throw new ApiError(res.status, `${res.status} ${res.statusText}`, problemDetail(text));
  return (text ? JSON.parse(text) : undefined) as T;
}

export function problemDetail(text: string) {
  if (!text) return undefined;
  try {
    const body = JSON.parse(text);
    return typeof body === 'string' ? body : (body.detail ?? body.title);
  } catch {
    return text.length < 300 ? text : undefined;
  }
}

export function errorMessage(err: unknown, fallback = 'Noget gik galt. Prøv igen.') {
  if (err instanceof ApiError) {
    if (err.status === 403) return err.detail ?? 'Det kræver admin-koden.';
    return err.detail ?? fallback;
  }
  return fallback;
}

export type Me = { name: string; admin: boolean };

// Mirrors src/NytaarsBingo.Api/Game/Models.cs, Rules.cs and GameEndpoints.cs. A new field goes in both.
export type Kind = 'Bingo' | 'Points';
export type Board = { id: string; kind: Kind; no: number; name: string | null; words: string[]; bonus: string | null; joker: string | null; danmark: number | null };
/** at: place in the speech, or in the order of the calls. quote only once the text is out. */
export type Hit = { at: number; count: number; quote: string | null };
export type Word = { text: string; points: number; /** 1 (likeliest) to the number of words (wildest). */ chance: number; hit: Hit | null };
/** A row of the admin's word list (GET /api/words). number: 1 is the likeliest. boards: where it stands. */
export type WordRow = { text: string; odds: number; points: number; number: number; boards: string[]; bingo: boolean; bonus: boolean; forPoints: boolean };
export type Standing = {
  id: string; rank: number; hits: number; points: number;
  fullRank: number | null; fullWord: string | null;
  /** The word that brought it to this many, and the highest number that has fallen (settles ties). */
  lastWord: string | null; high: number | null;
  /** The bonus word fell: the board has won. */
  bonus: boolean;
};
export type State = {
  version: number; startsAt: string; locked: boolean; boards: Board[]; words: Word[]; bingo: Standing[]; points: Standing[];
  speech: { year: number; url: string | null; at: string; rehearsal: boolean; danmark: number } | null;
  checkedAt: string | null; checkError: string | null;
  /** ready: the server has a key. */
  claude: { ready: boolean; busy: boolean; error: string | null };
};
