import React from 'react';
import type { Listing } from '../utils/api';

const statusLabel: Record<Listing['status'], [string, string]> = {
  PendingApproval: ['Awaiting officer', 'badge-pending'],
  Published: ['Approved', 'badge-published'],
  Rejected: ['Rejected', 'badge-withdrawn'],
};

export const ListingCard: React.FC<{ listing: Listing; children?: React.ReactNode }> = ({ listing, children }) => {
  const [label, badge] = statusLabel[listing.status];
  const suggestion = listing.priceSuggestion;

  return (
    <article className="glass-card listing-card">
      <div className="listing-head">
        <strong>{listing.cropName} · {listing.quantity} {listing.unit} · Grade {listing.claimedGrade}</strong>
        <span className={`badge ${badge}`}>{label}</span>
      </div>
      <p className="muted">{listing.regionName}</p>
      {listing.status === 'Published' && (
        <p>Approved price: <strong>Rs. {listing.approvedPriceMin} – {listing.approvedPriceMax}</strong> per {listing.unit}</p>
      )}
      {listing.status === 'PendingApproval' && suggestion && (
        <p>Proposed: Rs. {suggestion.suggestedPriceMin} – {suggestion.suggestedPriceMax} per {listing.unit}</p>
      )}
      {suggestion?.officerNote && <p className="muted">Officer note: {suggestion.officerNote}</p>}
      {suggestion?.autoRejectedByValidation && <p className="muted">{suggestion.validationSummary}</p>}
      {children}
    </article>
  );
};
