import { Check, LogOut, Monitor, Moon, Shield, ShieldOff, Sun, type LucideIcon } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router';
import { useAuth } from '../auth';
import { initials } from '../format';
import { useTheme, type Theme } from '../theme';

const themes: { id: Theme; label: string; icon: LucideIcon }[] = [
  { id: 'auto', label: 'Automatisk', icon: Monitor },
  { id: 'light', label: 'Lys', icon: Sun },
  { id: 'dark', label: 'Mørk', icon: Moon },
];

// The round button in the corner (your initials): who you are, theme, admin and "Skift navn".
export default function SettingsMenu() {
  const { theme, choose } = useTheme();
  const { logout, leaveAdmin, user } = useAuth();
  const [open, setOpen] = useState(false);
  const box = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!open) return;
    const close = (e: MouseEvent) => { if (!box.current?.contains(e.target as Node)) setOpen(false); };
    const esc = (e: KeyboardEvent) => { if (e.key === 'Escape') setOpen(false); };
    document.addEventListener('mousedown', close);
    document.addEventListener('keydown', esc);
    return () => {
      document.removeEventListener('mousedown', close);
      document.removeEventListener('keydown', esc);
    };
  }, [open]);

  const item = 'flex w-full items-center gap-3 rounded-xl px-3 py-2.5 text-left hover:bg-soft';

  return (
    <div ref={box} className="relative">
      <button
        onClick={() => setOpen((o) => !o)}
        aria-label="Dig og indstillinger"
        aria-expanded={open}
        className={`relative grid h-11 w-11 place-items-center rounded-full text-sm font-bold transition ${user?.admin ? 'bg-accent text-on-accent' : 'bg-soft text-fg hover:bg-line'}`}
      >
        {user ? initials(user.name) : '?'}
      </button>
      {open && (
        <div className="absolute top-13 right-0 z-30 w-60 rounded-2xl border border-line bg-surface p-2 shadow-xl">
          {user && (
            <p className="px-3 pt-1 pb-2 text-sm">
              Du er <span className="font-semibold">{user.name}</span>
              {user.admin && <span className="ml-1 rounded-full bg-chip-green px-2 py-0.5 text-xs font-semibold text-accent">admin</span>}
            </p>
          )}
          <p className="px-3 pt-1 pb-2 text-xs font-semibold tracking-wide text-muted uppercase">Tema</p>
          {themes.map(({ id, label, icon: Icon }) => (
            <button key={id} onClick={() => { choose(id); setOpen(false); }} aria-pressed={theme === id} className={item}>
              <Icon className="h-5 w-5 text-muted" />
              <span className="flex-1">{label}</span>
              {theme === id && <Check className="h-4 w-4 text-accent" />}
            </button>
          ))}
          <div className="my-2 border-t border-line" />
          <Link to="/admin" onClick={() => setOpen(false)} className={item}>
            <Shield className="h-5 w-5 text-muted" /> {user?.admin ? 'Admin' : 'Admin-kode'}
          </Link>
          {user?.admin && (
            <button onClick={() => { void leaveAdmin(); setOpen(false); }} className={item}>
              <ShieldOff className="h-5 w-5 text-muted" /> Forlad admin
            </button>
          )}
          <button onClick={() => void logout()} className={item}>
            <LogOut className="h-5 w-5 text-muted" /> Skift navn
          </button>
        </div>
      )}
    </div>
  );
}
