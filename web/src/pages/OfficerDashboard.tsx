import React, { useCallback, useEffect, useState } from 'react';
import { api, type Listing } from '../utils/api';
import { PriceSuggestionPanel } from '../components/PriceSuggestionPanel';

export const OfficerDashboard: React.FC = () => {
  const [pending, setPending] = useState<Listing[] | null>(null);
  const [message, setMessage] = useState<string | null>(null);

  const load = useCallback(() => {
    api.getPendingProposals().then(setPending).catch((err: Error) => setMessage(err.message));
  }, []);

  useEffect(load, [load]);

  const handleDecided = (updated: Listing) => {
    setPending(current => current?.filter(l => l.id !== updated.id) ?? null);
    setMessage(`${updated.cropName}: ${updated.status === 'Published' ? 'price approved' : 'proposal rejected'}.`);
  };

  return (
    <main className="page">
      <div className="listing-head">
        <h1>Price approvals</h1>
        <button className="btn btn-secondary" onClick={load}>Refresh</button>
      </div>
      <p className="muted">Each proposal is a paused agent workflow. Your decision resumes it; no price is final without one.</p>
      {message && <p role="status" className="notice">{message}</p>}
      {pending?.length === 0 && <p className="muted">No proposals are waiting.</p>}
      {pending?.map(listing => <PriceSuggestionPanel key={listing.id} listing={listing} onDecided={handleDecided} />)}
    </main>
  );
};
