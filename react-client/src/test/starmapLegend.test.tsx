import { render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { StarmapLegendModal } from '../features/map/StarmapLegendModal';

describe('StarmapLegendModal', () => {
  it('describes the refreshed square-card renderer', () => {
    render(<StarmapLegendModal isOpen onClose={vi.fn()} />);

    expect(screen.getByRole('dialog', { name: 'STARMAP LEGEND' })).toBeInTheDocument();
    expect(screen.getByText('Visited sector')).toBeInTheDocument();
    expect(screen.getByText('Unexplored frontier')).toBeInTheDocument();
    expect(screen.getByText('Current location')).toBeInTheDocument();
    expect(screen.getByText('Selected destination')).toBeInTheDocument();
    expect(screen.getByText('Port and class code')).toBeInTheDocument();
    expect(screen.getByText('Warp destinations')).toBeInTheDocument();
    expect(screen.getByText('Wormhole warp')).toBeInTheDocument();
    expect(screen.getByText('Map note indicators')).toBeInTheDocument();
    expect(screen.queryByText('Federation Space')).not.toBeInTheDocument();
    expect(screen.queryByText('Unregulated Frontier')).not.toBeInTheDocument();
  });
});
