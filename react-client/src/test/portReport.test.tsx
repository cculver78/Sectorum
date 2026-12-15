import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { PortReportModal } from '../features/sector-actions/PortReportModal';
import { sectorumApi } from '../api/client';
import { parsePlayer, parseSector, VisitedSectorData } from '../models';
import { useMapStore } from '../state/mapStore';
import { usePlayerStore, useSessionStore } from '../state/stores';

describe('PortReportModal', () => {
  const player = parsePlayer({
    playerID: 7,
    userID: 1,
    galaxyID: 1,
    playerName: 'Trader',
    currentShipID: 100,
    locationType: 1, currentSectorNumber: 1,
    ships: {
      '100': {
        shipID: 100,
        fuelHolds: 3,
        organicsHolds: 4,
        equipmentHolds: 5,
      },
    },
  });

  beforeEach(() => {
    useSessionStore.setState({ sessionGuid: 'test-session' });
    usePlayerStore.setState({ player });
    useMapStore.setState({
      hasLoaded: true,
      visitedSectors: [Object.assign(new VisitedSectorData(), { sectorNumber: 42 })],
    });
  });

  afterEach(() => {
    vi.restoreAllMocks();
    useMapStore.setState({ hasLoaded: false, visitedSectors: [] });
  });

  it('shows Flutter-parity stock, direction, pricing, onboard cargo, and port metrics', async () => {
    vi.spyOn(sectorumApi, 'getSector').mockResolvedValue(parseSector({
      sectorNumber: 42,
      port: {
        portID: 10,
        portName: 'Remote Exchange',
        portType: 1,
        portClassification: 'SBB',
        owningPlayerID: 7,
        fuelMarketType: 2,
        organicsMarketType: 1,
        equipmentMarketType: 1,
        fuelOnPort: 125,
        organicsOnPort: 220,
        equipmentOnPort: 315,
        fuelMaxHolds: 1000,
        organicsMaxHolds: 2000,
        equipmentMaxHolds: 3000,
        fuelPrice: 24,
        organicsPrice: 91,
        equipmentPrice: 50,
        robbableCredits: 9876,
        ownerProfitCredits: 12345,
      },
    }));

    render(<PortReportModal isOpen onClose={() => undefined} />);
    fireEvent.change(screen.getByPlaceholderText('Sector Number'), { target: { value: '42' } });
    fireEvent.click(screen.getByRole('button', { name: 'GET REPORT' }));

    await waitFor(() => expect(screen.getByText('Remote Exchange')).toBeInTheDocument());
    expect(screen.getByRole('row', { name: /Fuel Ore SELLING 125 \/ 1,000 \$24 3/ })).toBeInTheDocument();
    expect(screen.getByRole('row', { name: /Organics BUYING 220 \/ 2,000 \$91 4/ })).toBeInTheDocument();
    expect(screen.getByRole('row', { name: /Equipment BUYING 315 \/ 3,000 \$50 5/ })).toBeInTheDocument();
    expect(screen.getByText('TRADE LIQUIDITY')).toBeInTheDocument();
    expect(screen.getByText('$9,876')).toBeInTheDocument();
    expect(screen.getByText('$12,345')).toBeInTheDocument();
  });

  it('rejects a sector that is not in the visited-sector report', () => {
    const getSector = vi.spyOn(sectorumApi, 'getSector');
    render(<PortReportModal isOpen onClose={() => undefined} />);
    fireEvent.change(screen.getByPlaceholderText('Sector Number'), { target: { value: '99' } });
    fireEvent.click(screen.getByRole('button', { name: 'GET REPORT' }));

    expect(screen.getByText(/UNKNOWN SECTOR!/)).toBeInTheDocument();
    expect(getSector).not.toHaveBeenCalled();
  });

  it('shows Class-0 hardware prices instead of commodity rows', async () => {
    vi.spyOn(sectorumApi, 'getSector').mockResolvedValue(parseSector({
      sectorNumber: 42,
      port: {
        portID: 11,
        portName: 'Terra Hub',
        portType: 2,
        portClassification: 'CLASS-0',
        holdsPrice: 500,
        shieldsPrice: 700,
        fightersPrice: 900,
      },
    }));

    render(<PortReportModal isOpen onClose={() => undefined} />);
    fireEvent.change(screen.getByPlaceholderText('Sector Number'), { target: { value: '42' } });
    fireEvent.click(screen.getByRole('button', { name: 'GET REPORT' }));

    await waitFor(() => expect(screen.getByText('Terra Hub')).toBeInTheDocument());
    expect(screen.getByText('HOLDS')).toBeInTheDocument();
    expect(screen.getByText('$500')).toBeInTheDocument();
    expect(screen.queryByText('Fuel Ore')).not.toBeInTheDocument();
  });
});
