import React, { useState } from 'react';
import { useAuth } from '../context/AuthContext';

const DEMO_ACCOUNTS = [
  ['Farmer', 'farmer@demo.local'],
  ['Officer', 'officer@demo.local'],
];

export const LoginPage: React.FC = () => {
  const { login } = useAuth();
  const [email, setEmail] = useState('farmer@demo.local');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);

  const submit = (event: React.FormEvent) => {
    event.preventDefault();
    setError(null);
    login(email, password).catch((err: Error) => setError(err.message));
  };

  return (
    <main className="page login">
      <h1>Fair-Price Agent</h1>
      <form onSubmit={submit} className="glass-card form-card">
        <div className="actions">
          {DEMO_ACCOUNTS.map(([role, address]) => (
            <button key={role} type="button" className="btn btn-secondary" onClick={() => setEmail(address)}>{role}</button>
          ))}
        </div>
        <label className="form-group">
          <span className="form-label">Email</span>
          <input className="form-input" type="email" required value={email} onChange={e => setEmail(e.target.value)} />
        </label>
        <label className="form-group">
          <span className="form-label">Password</span>
          <input className="form-input" type="password" required value={password} onChange={e => setPassword(e.target.value)} />
        </label>
        {error && <p role="alert" style={{ color: '#e08776' }}>{error}</p>}
        <button className="btn btn-primary" type="submit">Sign in</button>
        <p className="muted">Demo accounts only. The password is set in the README.</p>
      </form>
    </main>
  );
};
