import type { DataSource } from './api';

/** "+4.2%", "-1%", or an honest "n/a" when there is no price history. */
export function changeLabel(change: number | null | undefined): string {
  if (change === null || change === undefined) return 'n/a';
  return `${change > 0 ? '+' : ''}${change}%`;
}

export function sourceLabel(source: DataSource): string {
  switch (source) {
    case 'dambulla_dec_live':
      return 'Live Dambulla DEC data';
    case 'offline_estimate':
      return 'Offline estimate, not live data';
    default:
      return 'Placeholder: pricing agent unavailable';
  }
}
