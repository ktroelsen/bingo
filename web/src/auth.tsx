import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';
import { api, ApiError, type Me } from './api';

type AuthState = {
  user: Me | null;
  loading: boolean;
  /** Say who you are (name or initials) – no password. */
  join: (name: string) => Promise<void>;
  /** The admin code on top of your name: results, pictures and asking Claude. */
  becomeAdmin: (code: string) => Promise<void>;
  leaveAdmin: () => Promise<void>;
  logout: () => Promise<void>;
};

const AuthContext = createContext<AuthState | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<Me | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    api<Me>('/api/auth/me')
      .then(setUser)
      .catch(() => setUser(null))
      .finally(() => setLoading(false));
  }, []);

  const join = useCallback(async (name: string) => {
    setUser(await api<Me>('/api/auth/join', { method: 'POST', json: { name } }));
  }, []);

  const becomeAdmin = useCallback(async (code: string) => {
    setUser(await api<Me>('/api/auth/admin', { method: 'POST', json: { code } }));
  }, []);

  const leaveAdmin = useCallback(async () => {
    setUser(await api<Me>('/api/auth/admin/leave', { method: 'POST' }));
  }, []);

  const logout = useCallback(async () => {
    await api('/api/auth/logout', { method: 'POST' });
    setUser(null);
  }, []);

  return (
    <AuthContext.Provider value={{ user, loading, join, becomeAdmin, leaveAdmin, logout }}>{children}</AuthContext.Provider>
  );
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside <AuthProvider>');
  return ctx;
}

export function adminErrorMessage(err: unknown) {
  if (err instanceof ApiError) {
    if (err.status === 401) return 'Forkert admin-kode.';
    if (err.status === 429) return err.detail ?? 'For mange forsøg – vent et minut.';
    if (err.status === 503) return 'Admin-koden er ikke sat op på serveren endnu.';
  }
  return 'Det lykkedes ikke. Prøv igen.';
}
