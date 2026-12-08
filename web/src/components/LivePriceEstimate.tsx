import React from 'react';
import type { PriceEstimate } from '../utils/api';
import { sourceLabel } from '../utils/format';
import { Sparkles, TrendingUp } from './Icons';

interface Props {
  estimate: PriceEstimate | null;
  isLoading: boolean;
  error: string | null;
  regionName: string;
  onApply: (floorPrice: number) => void;
}

export const LivePriceEstimate: React.FC<Props> = ({ estimate, isLoading, error, regionName, onApply }) => (
  <div className="glass-card" style={{ borderColor: 'var(--accent-border)', padding: '14px 18px' }} aria-live="polite">
    <div style={{ display: 'flex', justifyContent: 'space-between', gap: '8px', flexWrap: 'wrap', marginBottom: '8px' }}>
      <span style={{ display: 'flex', alignItems: 'center', gap: '6px', fontSize: '0.8rem', color: 'var(--accent-text)', fontWeight: 700 }}>
        <Sparkles size={12} /> Today's fair price in {regionName || 'your area'}
      </span>
      {estimate && !isLoading && (
        <span style={{ fontSize: '0.75rem', color: 'var(--text-muted)' }}>
          {Math.round(estimate.confidence * 100)}% confidence
        </span>
      )}
    </div>

    {isLoading ? (
      <p style={{ color: 'var(--text-muted)', fontSize: '0.85rem' }}>Checking market prices and history…</p>
    ) : error ? (
      <p role="alert" style={{ color: '#e08776', fontSize: '0.85rem' }}>{error}</p>
    ) : estimate ? (
      <>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '10px', flexWrap: 'wrap' }}>
          <strong style={{ fontSize: '1.4rem' }}>
            Rs. {estimate.suggestedPriceMin.toFixed(0)} – {estimate.suggestedPriceMax.toFixed(0)}
          </strong>
          <button type="button" className="btn btn-secondary" onClick={() => onApply(Math.round(estimate.suggestedPriceMin))}>
            <TrendingUp size={13} /> Use Rs. {estimate.suggestedPriceMin.toFixed(0)} as floor price
          </button>
        </div>
        <p style={{ fontSize: '0.75rem', margin: '4px 0 8px', color: estimate.dataSource === 'dambulla_dec_live' ? 'var(--accent-text)' : 'var(--warn)' }}>
          {sourceLabel(estimate.dataSource)}
        </p>
        <p style={{ fontSize: '0.78rem', color: 'var(--text-muted)', lineHeight: 1.45 }}>{estimate.reasoningSummary}</p>
      </>
    ) : (
      <p style={{ fontSize: '0.8rem', color: 'var(--text-faint)' }}>Choose a crop and region to see an estimate.</p>
    )}
  </div>
);
