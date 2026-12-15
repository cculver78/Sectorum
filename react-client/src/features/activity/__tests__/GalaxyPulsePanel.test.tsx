import { describe, it, expect, vi } from 'vitest';
import { render, screen, fireEvent } from '@testing-library/react';
import { GalaxyPulsePanel } from '../GalaxyPulsePanel';
import { useSessionStore, usePlayerStore } from '../../../state/stores';
import { sectorumApi } from '../../../api/client';

vi.mock('../../../state/stores', () => ({
  useSessionStore: vi.fn(),
  usePlayerStore: vi.fn(),
}));

vi.mock('../../../api/client', () => ({
  sectorumApi: {
    getGalaxyPulse: vi.fn(),
  }
}));

describe('GalaxyPulsePanel Filters', () => {
  it('renders filters correctly', async () => {
    vi.mocked(useSessionStore).mockImplementation((selector: any) => selector({ sessionGuid: 'test-guid' }));
    vi.mocked(usePlayerStore).mockImplementation((selector: any) => selector({ player: { galaxyID: 1 } }));
    
    vi.mocked(sectorumApi.getGalaxyPulse).mockResolvedValue([
      { category: 'OuterRim', phase: 'Active', isMajorEvent: false, cooperativeProgress: 0, isRelevantToPlayer: false }
    ] as any);

    render(<GalaxyPulsePanel />);
    
    // Check if new filters are present
    expect(await screen.findByText(/Outer Rim/i)).toBeInTheDocument();
    expect(await screen.findByText(/Research/i)).toBeInTheDocument();
    expect(await screen.findByText(/Expeditions/i)).toBeInTheDocument();
  });
});
