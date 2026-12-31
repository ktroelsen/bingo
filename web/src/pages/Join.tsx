import { useState, type FormEvent } from 'react';
import { errorMessage } from '../api';
import { useAuth } from '../auth';
import Logo from '../components/Logo';

// No password: you say who you are, and and boards with that name are shown as yours.
export default function Join() {
  const { join } = useAuth();
  const [name, setName] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await join(name);
    } catch (err) {
      setError(errorMessage(err, 'Det lykkedes ikke. Prøv igen.'));
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="grid h-full place-items-center px-4">
      <div className="card w-full max-w-sm p-8">
        <Logo className="mb-6 text-2xl" />
        <p className="mb-6 text-muted">Hvad siger kongen i aften? Find din plade, og følg med, mens ordene falder.</p>
        <form onSubmit={submit}>
          <label htmlFor="name" className="mb-2 block font-semibold">Hvem er du?</label>
          <input
            id="name"
            autoFocus
            autoComplete="nickname"
            maxLength={30}
            placeholder="Dit navn"
            value={name}
            onChange={(e) => setName(e.target.value)}
            className="field"
          />
          <p className="mt-2 text-sm text-muted">Skriv det navn, der står på din plade, så viser vi den først.</p>
          {error && <p className="mt-3 text-sm text-danger">{error}</p>}
          <button type="submit" disabled={busy || !name.trim()} className="btn-primary mt-6 w-full">
            {busy ? 'Et øjeblik…' : 'Gå ind'}
          </button>
        </form>
      </div>
    </div>
  );
}
