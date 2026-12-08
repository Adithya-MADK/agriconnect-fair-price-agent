import React, { useState } from 'react';
import { api, type Listing } from '../utils/api';
import { sourceLabel } from '../utils/format';
import { Sparkles, ShieldCheck } from './Icons';

interface Props {
  listing: Listing;
  onDecided: (updated: Listing) => void;
}

/** One pending proposal: the agent's evidence, and the officer's approve / reject. */
export const PriceSuggestionPanel: React.FC<Props> = ({ listing, onDecided }) => {
  const suggestion = listing.priceSuggestion!;
  const [note, setNote] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const confidence = Math.round(suggestion.confidence * 100);

  const decide = async (action: 'approve' | 'reject') => {
    if (action === 'reject' && !note.trim()) {
      setError('Add a reason before rejecting.');
      return;
    }
    setBusy(true);
    setError(null);
    try {
      const call = action === 'approve' ? api.approveProposal : api.rejectProposal;
      onDecided(await call(suggestion.id, note.trim()));
    } catch (err) {
      setError((err as Error).message);
      setBusy(false);
    }
  };

  return (
    <article className="glass-card listing-card" aria-label={`Proposal for ${listing.cropName}`}>
      <div className="listing-head">
        <strong><Sparkles size={14} /> {listing.cropName} · {listing.quantity} {listing.unit} · Grade {listing.claimedGrade}</strong>
        {suggestion.checkpointName === 'SeniorOfficerReview' && <span className="badge badge-pending">Needs extra scrutiny</span>}
      </div>
      <p className="muted">
        {listing.farmerName} · {listing.regionName}
        {listing.minPrice ? ` · farmer floor Rs. ${listing.minPrice}` : ''}
      </p>

      <p className="price-range">Rs. {suggestion.suggestedPriceMin} – {suggestion.suggestedPriceMax} <span className="muted">per {listing.unit}</span></p>
      <p className="muted">Confidence {confidence}% · {sourceLabel(suggestion.dataSource)}</p>
      <p className="reasoning">{suggestion.reasoningSummary}</p>

      {suggestion.escalationReasons.length > 0 && (
        <ul className="warnings">
          {suggestion.escalationReasons.map(reason => <li key={reason}>{reason}</li>)}
        </ul>
      )}
      <p className="muted"><ShieldCheck size={13} /> {suggestion.validationSummary}</p>

      <label className="form-group">
        <span className="form-label">Note (required to reject)</span>
        <input className="form-input" value={note} maxLength={1000} onChange={e => setNote(e.target.value)} />
      </label>
      {error && <p role="alert" style={{ color: '#e08776' }}>{error}</p>}
      <div className="actions">
        <button className="btn btn-primary" disabled={busy} onClick={() => decide('approve')}>Approve</button>
        <button className="btn btn-danger" disabled={busy} onClick={() => decide('reject')}>Reject</button>
      </div>
    </article>
  );
};
