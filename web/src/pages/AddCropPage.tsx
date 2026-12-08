import React, { useCallback, useEffect, useState } from 'react';
import { api, type Listing, type PriceEstimate, type ReferenceItem } from '../utils/api';
import { LivePriceEstimate } from '../components/LivePriceEstimate';
import { ListingCard } from '../components/ListingCard';

/** Wait for typing to settle before asking the agent again. */
const ESTIMATE_DELAY_MS = 400;

export const AddCropPage: React.FC<{ initialCrop?: string }> = ({ initialCrop }) => {
  const [crops, setCrops] = useState<ReferenceItem[]>([]);
  const [regions, setRegions] = useState<ReferenceItem[]>([]);
  const [cropId, setCropId] = useState('');
  const [regionId, setRegionId] = useState('');
  const [quantity, setQuantity] = useState('500');
  const [grade, setGrade] = useState('A');
  const [floorPrice, setFloorPrice] = useState('');

  const [estimate, setEstimate] = useState<PriceEstimate | null>(null);
  const [isEstimating, setIsEstimating] = useState(false);
  const [estimateError, setEstimateError] = useState<string | null>(null);

  const [listings, setListings] = useState<Listing[]>([]);
  const [isSaving, setIsSaving] = useState(false);
  const [message, setMessage] = useState<string | null>(null);

  const loadListings = useCallback(
    () => api.getMyListings().then(setListings).catch((err: Error) => setMessage(err.message)),
    [],
  );

  useEffect(() => {
    Promise.all([api.getCrops(), api.getRegions()])
      .then(([cropList, regionList]) => {
        setCrops(cropList);
        setRegions(regionList);
        setCropId((cropList.find(c => c.name === initialCrop) ?? cropList[0])?.id ?? '');
        setRegionId((regionList.find(r => r.name === 'Dambulla') ?? regionList[0])?.id ?? '');
      })
      .catch((err: Error) => setMessage(err.message));
    loadListings();
  }, [initialCrop, loadListings]);

  // Live estimate while the farmer fills in the form.
  useEffect(() => {
    if (!cropId || !regionId || !(Number(quantity) > 0)) {
      setEstimate(null);
      return;
    }
    let isCurrent = true; // ignore answers to a form state that has since changed
    setIsEstimating(true);
    setEstimateError(null);
    const timer = setTimeout(() => {
      api.getQuickPriceEstimate({ cropId, regionId, grade, quantity: Number(quantity) })
        .then(result => { if (isCurrent) setEstimate(result); })
        .catch((err: Error) => { if (isCurrent) { setEstimate(null); setEstimateError(err.message); } })
        .finally(() => { if (isCurrent) setIsEstimating(false); });
    }, ESTIMATE_DELAY_MS);
    return () => { isCurrent = false; clearTimeout(timer); };
  }, [cropId, regionId, grade, quantity]);

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setIsSaving(true);
    setMessage(null);
    try {
      const listing = await api.createListing({
        cropId,
        regionId,
        quantity: Number(quantity),
        claimedGrade: grade,
        minPrice: floorPrice ? Number(floorPrice) : null,
      });
      setMessage(listing.priceSuggestion
        ? 'Listing saved. The price proposal is waiting for an officer.'
        : 'Listing saved, but the pricing agent is unavailable. Request a proposal again below.');
      await loadListings();
    } catch (err) {
      setMessage((err as Error).message);
    } finally {
      setIsSaving(false);
    }
  };

  const retry = (id: string) =>
    api.requestProposal(id).then(loadListings).catch((err: Error) => setMessage(err.message));

  return (
    <main className="page">
      <h1>Add a crop</h1>
      <form onSubmit={submit} className="glass-card form-card">
        <div className="form-row">
          <label className="form-group">
            <span className="form-label">Crop</span>
            <select className="form-select" value={cropId} onChange={e => setCropId(e.target.value)}>
              {crops.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}
            </select>
          </label>
          <label className="form-group">
            <span className="form-label">Region</span>
            <select className="form-select" value={regionId} onChange={e => setRegionId(e.target.value)}>
              {regions.map(r => <option key={r.id} value={r.id}>{r.name}</option>)}
            </select>
          </label>
          <label className="form-group">
            <span className="form-label">Quantity (kg)</span>
            <input className="form-input" type="number" min="1" required value={quantity} onChange={e => setQuantity(e.target.value)} />
          </label>
          <label className="form-group">
            <span className="form-label">Grade</span>
            <select className="form-select" value={grade} onChange={e => setGrade(e.target.value)}>
              {['A', 'B', 'C'].map(g => <option key={g}>{g}</option>)}
            </select>
          </label>
        </div>

        <LivePriceEstimate
          estimate={estimate}
          isLoading={isEstimating}
          error={estimateError}
          regionName={regions.find(r => r.id === regionId)?.name ?? ''}
          onApply={price => setFloorPrice(String(price))}
        />

        <label className="form-group">
          <span className="form-label">Your floor price (Rs. per kg, optional)</span>
          <input className="form-input" type="number" min="1" value={floorPrice} onChange={e => setFloorPrice(e.target.value)} />
        </label>

        <button className="btn btn-primary" type="submit" disabled={isSaving || !cropId || !regionId}>
          {isSaving ? 'Saving…' : 'Submit for officer approval'}
        </button>
      </form>

      {message && <p role="status" className="notice">{message}</p>}

      <h2>My listings</h2>
      {listings.length === 0 && <p className="muted">Nothing listed yet.</p>}
      {listings.map(listing => (
        <ListingCard key={listing.id} listing={listing}>
          {(!listing.priceSuggestion || listing.priceSuggestion.status === 'Rejected') && (
            <button className="btn btn-secondary" onClick={() => retry(listing.id)}>Request a price proposal</button>
          )}
        </ListingCard>
      ))}
    </main>
  );
};
