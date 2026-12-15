import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { SectorumApi } from '../api/client';
import { PlayerProfileView } from '../features/profile/PlayerProfileView';
import { ShipyardPanel } from '../features/port/stardock/ShipyardPanel';
import { qualifiesForPityPulseExplorer, usePortStore } from '../state/portStore';
import { useGalaxyStore, usePlayerStore } from '../state/stores';
import type { Player, Ship, ShipClass } from '../models';

function makePlayer(overrides: Partial<Player> = {}): Player {
  const escapePod = {
    shipID: 21,
    shipClassKey: 'escapepod',
    disabled: false,
    locationType: 1, currentSectorNumber: 1,
  } as Ship;
  return {
    playerID: 8,
    userID: 4,
    galaxyID: 3,
    playerName: 'Test Captain',
    currentShipID: 21,
    locationType: 1, currentSectorNumber: 1,
    turnsLeft: 100,
    bankCredits: 0,
    alignment: 0,
    experience: 0,
    currentLevel: 1,
    dead: false,
    corporationID: 0,
    corporationName: '',
    outstandingLoanBalance: 0,
    npc: false,
    isAlien: false,
    enemyAliens: '',
    ships: { '21': escapePod },
    ...overrides,
  } as Player;
}

describe('escape-pod recovery and galaxy character reset', () => {
  it('sends reset as an authenticated POST scoped to the selected galaxy', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response('"1"', { status: 200 }));
    const api = new SectorumApi('/api/', fetchMock);

    await expect(api.resetPlayerInGalaxy(17, 'session-guid')).resolves.toBe('1');
    expect(fetchMock).toHaveBeenCalledWith('/api/server/Command', expect.objectContaining({
      method: 'POST',
      body: 'resetplayeringalaxy___TWALT___17',
      headers: expect.objectContaining({ 'X-Sectorum-Session': 'session-guid' }),
    }));
  });

  it('qualifies only an escape pod with no other flyable ships', () => {
    const eligible = makePlayer();
    expect(qualifiesForPityPulseExplorer(eligible)).toBe(true);

    expect(qualifiesForPityPulseExplorer(makePlayer({
      ships: {
        ...eligible.ships,
        '22': { ...eligible.ships['21'], shipID: 22, shipClassKey: 'pulseexplorer', disabled: false, locationType: 1, currentSectorNumber: 5 },
      },
    }))).toBe(false);

    expect(qualifiesForPityPulseExplorer(makePlayer({
      ships: { '21': { ...eligible.ships['21'], shipClassKey: 'galacticmarauder' } },
    }))).toBe(false);
  });

  it('shows a visible free claim action in React Shipyard and starts a no-trade-in purchase', async () => {
    const player = makePlayer();
    const buyShip = vi.fn().mockResolvedValue(true);
    const pulseExplorer = {
      key: 'pulseexplorer',
      name: 'Pulse Explorer',
      shipBaseCost: 15950,
      purchasable: true,
      minHolds: 10,
      maxHolds: 25,
      maxFighters: 375,
      maxShields: 100,
    } as ShipClass;

    usePlayerStore.setState({ player, shipClasses: { pulseexplorer: pulseExplorer } });
    usePortStore.setState({ buyingShip: false, buyShip });
    render(<ShipyardPanel />);

    expect(screen.getByRole('status')).toHaveTextContent('No credits or trade-in required.');
    expect(screen.getByText('Price: FREE')).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'Claim Free Pulse Explorer' }));
    expect(buyShip).toHaveBeenCalledWith('pulseexplorer', false, '', true);
  });

  it('requires typing RESET and submits only after deliberate confirmation', async () => {
    const resetCharacter = vi.fn().mockResolvedValue(true);
    usePlayerStore.setState({ player: makePlayer(), alienClasses: {} });
    useGalaxyStore.setState({ error: '', resetCharacter });
    render(<PlayerProfileView />);

    await userEvent.click(screen.getByRole('button', { name: 'Reset Character in This Galaxy' }));
    const submit = screen.getByRole('button', { name: 'Permanently Reset Character' });
    expect(submit).toBeDisabled();
    await userEvent.type(screen.getByRole('textbox', { name: 'Type RESET to confirm' }), 'RESET');
    expect(submit).toBeEnabled();
    await userEvent.click(submit);
    expect(resetCharacter).toHaveBeenCalledOnce();
  });

  it('keeps the reset confirmation disabled for a corporation member', async () => {
    usePlayerStore.setState({ player: makePlayer({ corporationID: 12, corporationName: 'Test Corp' }), alienClasses: {} });
    useGalaxyStore.setState({ error: '', resetCharacter: vi.fn() });
    render(<PlayerProfileView />);

    expect(screen.getAllByRole('alert')[0]).toHaveTextContent('Leave the corporation first');
    await userEvent.click(screen.getByRole('button', { name: 'Reset Character in This Galaxy' }));
    await userEvent.type(screen.getByRole('textbox', { name: 'Type RESET to confirm' }), 'RESET');
    expect(screen.getByRole('button', { name: 'Permanently Reset Character' })).toBeDisabled();
  });
});
