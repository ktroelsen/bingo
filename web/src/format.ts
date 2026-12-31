import type { Board } from './api';

export const who = (b: Board) => b.name ? `${b.name} · ${b.id}` : `Plade ${b.id}`;

/** "Kasper Thomsen" → "KT", "kt" → "KT". */
export function initials(name: string): string {
  const parts = name.trim().split(/\s+/);
  if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
  return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
}

// Always Danish time, whatever the phone is set to.
export const time = (iso: string) => new Date(iso).toLocaleTimeString('da-DK', { hour: '2-digit', minute: '2-digit', timeZone: 'Europe/Copenhagen' });

export const same = (a: string | null | undefined, b: string | null | undefined) =>
  !!a && !!b && a.toLocaleLowerCase('da') === b.toLocaleLowerCase('da');
