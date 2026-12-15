import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { ShipStateIndicators, getShipStateLabels } from '../components/game/ShipStateIndicators';
import { parseSpectrographicScanResult } from '../features/sector-actions/SpectrographicScannerModal';

describe('sector view exploration presentation', () => {
  it('renders explicit disabled, tow, and piloted ship states', () => {
    const ship = {
      disabled: true,
      towingShipID: 20,
      beingTowedByShipID: 21,
      piloted: true,
    };

    expect(getShipStateLabels(ship)).toEqual(['DISABLED', 'TOWING', 'TOWED', 'PILOTED']);

    render(<ShipStateIndicators ship={ship} />);

    expect(screen.getByRole('list', { name: 'Ship status: DISABLED, TOWING, TOWED, PILOTED' })).toBeInTheDocument();
    expect(screen.getByText('DISABLED')).toBeInTheDocument();
    expect(screen.getByText('TOWING')).toBeInTheDocument();
    expect(screen.getByText('TOWED')).toBeInTheDocument();
    expect(screen.getByText('PILOTED')).toBeInTheDocument();
  });

  it('parses the full structured scanner payload, including port ship counts', () => {
    const sector = parseSpectrographicScanResult(JSON.stringify({
      sectorNumber: 42,
      navHaz: 12.5,
      navHazExplored: true,
      port: {
        portID: 7,
        portName: 'TEST PORT',
        portClassification: 'SBB',
        numberOfShipsAtPort: 3,
      },
      planets: [{
        planetID: 9,
        planetName: 'TEST WORLD',
        planetClassKey: 'M',
        numberOfShipsOnPlanet: 1,
        citadelLevel: 3,
        fighters: 25,
        planetaryShields: 8,
      }],
      ships: [{
        shipID: 11,
        shipName: 'TEST SHIP',
        shipClassKey: 'scoutship',
        piloted: true,
        locationType: 1, currentSectorNumber: 42,
      }],
      sectorItems: [{ itemKey: 'itemSentryMine', itemCount: 4, damagedCount: 1 }],
    }));

    expect(sector?.sectorNumber).toBe(42);
    expect(sector?.navHaz).toBe(12.5);
    expect(sector?.port?.numberOfShipsAtPort).toBe(3);
    expect(sector?.planets[0].citadelLevel).toBe(3);
    expect(sector?.ships[0].piloted).toBe(true);
    expect(sector?.sectorItems[0].itemCount).toBe(4);
  });
});
