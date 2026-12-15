import React from 'react';
import { afterEach, describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { InventoryItem, Player, Ship } from '../models';
import { TransferModal } from '../features/ship/transfer/TransferModal';
import { usePlayerStore } from '../state/stores';

function inventoryItem(inventoryID: number, itemKey: string, itemDetails: string): InventoryItem {
  return {
    inventoryID,
    itemKey,
    itemDetails,
    count: 1,
    damagedCount: 0,
    totalCount: 1,
  };
}

function transferShip(shipID: number, shipName: string, inventory: InventoryItem[]): Ship {
  return {
    shipID,
    galaxyID: 1,
    owningPlayerID: 7,
    shipClassKey: 'cruiser',
    shipName,
    locationType: 1, currentSectorNumber: 1,
    currentPortID: 0,
    currentPlanetID: 0,
    totalHolds: 20,
    fuelHolds: 0,
    organicsHolds: 0,
    equipmentHolds: 0,
    colonistHolds: 0,
    fighters: 0,
    shields: 0,
    credits: 0,
    disabled: false,
    piloted: false,
    owningCorporationID: 0,
    owningCorporationName: '',
    owningPlayerName: 'COMMANDER',
    inventory,
  };
}

describe('ship transfer direction controls', () => {
  afterEach(() => {
    usePlayerStore.getState().reset();
  });

  it('uses explicit Send and Receive tabs and refreshes the source list', async () => {
    const commandShip = transferShip(1, 'COMMANDER', [
      inventoryItem(1, 'crewNavigator', 'Navigator'),
    ]);
    const targetShip = transferShip(2, 'TARGET', [
      inventoryItem(2, 'artifactQuantumKey', 'Ancient Key|Recovered relic.'),
    ]);
    usePlayerStore.setState({
      player: {
        currentShipID: 1,
        ships: { '1': commandShip },
      } as unknown as Player,
    });

    const { unmount } = render(<TransferModal ship={targetShip} onClose={() => undefined} />);

    expect(screen.getByRole('tab', { name: /Receive/ })).toHaveAttribute('aria-selected', 'true');
    expect(screen.getByText(/Source:/)).toHaveTextContent('Source: TARGET');
    expect(screen.getByRole('group', { name: 'Artifacts' })).toBeInTheDocument();
    expect(screen.queryByRole('group', { name: 'Crew' })).not.toBeInTheDocument();

    await userEvent.click(screen.getByRole('tab', { name: /Send/ }));

    expect(screen.getByRole('tab', { name: /Send/ })).toHaveAttribute('aria-selected', 'true');
    expect(screen.getByText(/Source:/)).toHaveTextContent('Source: COMMANDER');
    expect(screen.getByRole('group', { name: 'Crew' })).toBeInTheDocument();
    expect(screen.queryByRole('group', { name: 'Artifacts' })).not.toBeInTheDocument();
    unmount();
  });
});
