/** The crown, also the free square on a bingo board. Same drawing as scripts/gen-icons.mjs and public/favicon.svg. */
export function Crown({ className = '' }: { className?: string }) {
  return (
    <svg viewBox="8 8 48 46" className={className} fill="currentColor" aria-hidden>
      <path d="M14 22 23 31 32 16 41 31 50 22 48 42H16Z" /><rect x="16" y="45" width="32" height="5" />
      <circle cx="14" cy="20" r="3.5" /><circle cx="32" cy="14" r="3.5" /><circle cx="50" cy="20" r="3.5" />
    </svg>
  );
}

export default function Logo({ className = '' }: { className?: string }) {
  return (
    <span className={`inline-flex items-center gap-2 text-lg font-bold tracking-tight ${className}`}>
      <span className="grid h-8 w-8 place-items-center rounded-lg bg-[#a3152f] text-[#ffd98a]"><Crown className="h-6 w-6" /></span>
      Nytårsbingo
    </span>
  );
}
