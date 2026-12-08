import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { LivePriceEstimate } from '../components/LivePriceEstimate';
import { AuthProvider } from '../context/AuthContext';
import { OfficerDashboard } from '../pages/OfficerDashboard';
import { TodayPricesPage } from '../pages/TodayPricesPage';
import { api, type Listing, type PriceEstimate, type TodayPriceItem } from '../utils/api';

const estimate: PriceEstimate = {
  suggestedPriceMin: 184.47,
  suggestedPriceMax: 212.24,
  averagePrice: 198.36,
  confidence: 0.97,
  reasoningSummary: 'because',
  benchmarkWholesale: 200,
  change24h: null,
  trend: 'unknown',
  dataSource: 'offline_estimate',
};

const listing: Listing = {
  id: 'l1',
  cropName: 'Tomatoes',
  regionName: 'Dambulla',
  farmerName: 'Demo Farmer',
  quantity: 500,
  unit: 'kg',
  claimedGrade: 'A',
  status: 'PendingApproval',
  minPrice: null,
  approvedPriceMin: null,
  approvedPriceMax: null,
  priceSuggestion: {
    id: 's1',
    suggestedPriceMin: 184.47,
    suggestedPriceMax: 212.24,
    confidence: 0.97,
    reasoningSummary: 'because',
    status: 'Proposed',
    autoRejectedByValidation: false,
    validationSummary: 'Validation PASSED',
    checkpointName: 'AgriculturalOfficerReview',
    escalationReasons: [],
    dataSource: 'dambulla_dec_live',
    officerNote: null,
  },
};

describe('live price estimate', () => {
  it('shows the range, labels offline data and applies the floor price', () => {
    const onApply = vi.fn();
    render(<LivePriceEstimate estimate={estimate} isLoading={false} error={null} regionName="Dambulla" onApply={onApply} />);

    expect(screen.getByText('Rs. 184 – 212')).toBeInTheDocument();
    expect(screen.getByText('Offline estimate, not live data')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /floor price/ }));
    expect(onApply).toHaveBeenCalledWith(184);
  });
});

describe('officer dashboard', () => {
  it('approves a proposal and removes it from the queue', async () => {
    vi.spyOn(api, 'getPendingProposals').mockResolvedValue([listing]);
    const approve = vi.spyOn(api, 'approveProposal').mockResolvedValue({ ...listing, status: 'Published' });
    render(<OfficerDashboard />);

    fireEvent.click(await screen.findByRole('button', { name: 'Approve' }));

    await waitFor(() => expect(screen.getByText('No proposals are waiting.')).toBeInTheDocument());
    expect(approve).toHaveBeenCalledWith('s1', '');
  });

  it('will not reject without a reason', async () => {
    vi.spyOn(api, 'getPendingProposals').mockResolvedValue([listing]);
    const reject = vi.spyOn(api, 'rejectProposal');
    render(<OfficerDashboard />);

    fireEvent.click(await screen.findByRole('button', { name: 'Reject' }));

    expect(screen.getByRole('alert')).toHaveTextContent('Add a reason');
    expect(reject).not.toHaveBeenCalled();
  });
});

describe("today's prices", () => {
  it('shows n/a instead of inventing a change when there is no history', async () => {
    const item: TodayPriceItem = {
      ...estimate,
      cropId: 'c1',
      name: 'Tomatoes',
      category: 'Vegetables',
      unit: 'kg',
      region: 'Dambulla',
      grade: 'A',
      imageUrl: null,
    };
    vi.spyOn(api, 'getRegions').mockResolvedValue([]);
    vi.spyOn(api, 'getTodayPrices').mockResolvedValue({ items: [item] });
    render(<AuthProvider><TodayPricesPage /></AuthProvider>);

    expect(await screen.findByText(/n\/a/)).toBeInTheDocument();
    expect(screen.getByText('Offline estimate, not live data')).toBeInTheDocument();
  });
});
