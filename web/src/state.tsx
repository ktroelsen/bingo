import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from 'react';
import { api, type State } from './api';

type StateCtx = {
  state: State | null;
  error: string | null;
  /** A change: PUT/POST/DELETE that answers the whole state, put in place at once. */
  /** Ask for news now instead of at the next poll. */
  refresh: () => Promise<void>;
  change: (path: string, init: RequestInit & { json?: unknown }) => Promise<State>;
};

const Ctx = createContext<StateCtx | null>(null);

// How often every phone asks for news while the app is open. Unchanged is a 304 with no body.
const POLL_MS = 4_000;

export function StateProvider({ children }: { children: ReactNode }) {
  const [state, setState] = useState<State | null>(null);
  const [error, setError] = useState<string | null>(null);
  const version = useRef<number | null>(null);
  const etag = useRef<string | null>(null);

  const set = useCallback((next: State) => {
    // An older answer (a poll that crossed a change) never replaces a newer one.
    if (version.current !== null && next.version < version.current) return;
    version.current = next.version;
    setState(next);
  }, []);

  const load = useCallback(async () => {
    try {
      const res = await fetch('/api/state', {
        headers: etag.current ? { 'If-None-Match': etag.current } : {},
        cache: 'no-store',
      });
      if (res.status === 304) { setError(null); return; }
      if (res.status === 401) { location.reload(); return; }
      if (!res.ok) throw new Error(String(res.status));
      const tag = res.headers.get('ETag');
      set(await res.json());
      etag.current = tag;
      setError(null);
    } catch {
      setError('Ingen forbindelse – viser det seneste, vi har.');
    }
  }, [set]);

  useEffect(() => {
    void load();
    const timer = setInterval(() => { if (document.visibilityState === 'visible') void load(); }, POLL_MS);
    const wake = () => { if (document.visibilityState === 'visible') void load(); };
    document.addEventListener('visibilitychange', wake);
    window.addEventListener('focus', wake);
    return () => {
      clearInterval(timer);
      document.removeEventListener('visibilitychange', wake);
      window.removeEventListener('focus', wake);
    };
  }, [load]);

  const change = useCallback(async (path: string, init: RequestInit & { json?: unknown }) => {
    const next = await api<State>(path, init);
    etag.current = null; // the next poll fetches once in full
    set(next);
    return next;
  }, [set]);

  return <Ctx.Provider value={{ state, error, refresh: load, change }}>{children}</Ctx.Provider>;
}

export function useStateCtx() {
  const ctx = useContext(Ctx);
  if (!ctx) throw new Error('useStateCtx must be used inside <StateProvider>');
  return ctx;
}

/** The state on pages that are only shown once it has loaded (see Layout). */
export function useGame(): State {
  const { state } = useStateCtx();
  if (!state) throw new Error('no state yet');
  return state;
}
