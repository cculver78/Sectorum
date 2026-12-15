import { describe, it, expect, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { ResearchConsole } from '../ResearchConsole';
import { useSessionStore, useGalaxyStore } from '../../../state/stores';
import { sectorumApi } from '../../../api/client';

// Mock dependencies
vi.mock('../../../state/stores', () => ({
  useSessionStore: vi.fn(),
  useGalaxyStore: vi.fn(),
}));

vi.mock('../../../api/client', () => ({
  sectorumApi: {
    research: {
      getDashboard: vi.fn(),
    }
  }
}));

describe('ResearchConsole', () => {
  it('renders loading state initially', () => {
    vi.mocked(useSessionStore).mockImplementation((selector: any) => selector({ sessionGuid: 'test-guid' }));
    vi.mocked(useGalaxyStore).mockImplementation((selector: any) => selector({ activeGalaxyId: 1 }));
    
    // Unresolved promise
    vi.mocked(sectorumApi.research.getDashboard).mockReturnValue(new Promise(() => {}));

    render(<ResearchConsole />);
    expect(screen.getByText(/ACCESSING RESEARCH DATABANKS/i)).toBeInTheDocument();
  });
});
