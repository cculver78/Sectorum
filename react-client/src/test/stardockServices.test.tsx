import { fireEvent, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it } from 'vitest';
import { ServicesPanel } from '../features/port/stardock/ServicesPanel';
import { EquipmentPurchasePanel } from '../features/port/stardock/EquipmentPurchasePanel';
import type { Player, Ship, ShipClass } from '../models';
import { usePlayerStore } from '../state/stores';
import { usePortStore } from '../state/portStore';
import { calculateShipSaleBreakdown } from '../features/port/stardock/shipSaleValue';

const activeShip = {
  shipID: 42,
  galaxyID: 7,
  owningPlayerID: 9,
  shipClassKey: 'scout',
  shipName: 'Old Horizon',
  locationType: 1, currentSectorNumber: 1,
  currentPortID: 1,
  currentPlanetID: 0,
  totalHolds: 20,
  fuelHolds: 0,
  organicsHolds: 0,
  equipmentHolds: 0,
  colonistHolds: 0,
  fighters: 10,
  shields: 10,
  credits: 10_000,
  disabled: false,
  piloted: true,
  freeNameChangeUsed: false,
  inventory: [],
  owningCorporationID: 0,
  owningCorporationName: '',
  owningPlayerName: 'Commander',
} satisfies Ship;

describe('Stardock services', () => {
  beforeEach(() => {
    usePlayerStore.setState({
      player: {
        galaxyID: 7,
        currentShipID: 42,
        ships: { '42': activeShip },
      } as unknown as Player,
      shipClasses: {},
    });
  });

  it('offers the active ship its free first rename', () => {
    render(<ServicesPanel ship={activeShip} renamePrice={5_000} />);

    expect(screen.getByRole('heading', { name: 'Re-register Active Ship' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Other Vessel Services' })).toBeInTheDocument();
    expect(screen.getByLabelText('New ship name')).toHaveValue('Old Horizon');
    expect(screen.getByText('Your first rename is free.', { exact: false })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Rename Ship' })).toBeEnabled();
  });

  it('keeps nested vessel service cards at content height', () => {
    const unmannedShip = {
      ...activeShip,
      shipID: 43,
      shipName: 'Spaceball 2',
      piloted: false,
      currentPortID: 0,
    } satisfies Ship;
    usePlayerStore.setState((state) => ({
      player: state.player ? { ...state.player, ships: { '42': activeShip, '43': unmannedShip } } : null,
    }));

    render(<ServicesPanel ship={activeShip} renamePrice={5_000} />);

    expect(screen.getByText('Spaceball 2').closest('.sectorum-stardock-vessel-card')).toHaveStyle({ height: 'auto' });
  });

  it('does not list the commanded ship from a stale player fleet snapshot', () => {
    const commandedShip = {
      ...activeShip,
      shipID: 43,
      shipName: 'Commanded Vessel',
      piloted: false,
      currentPortID: 0,
    } satisfies Ship;
    const parkedShip = {
      ...activeShip,
      shipID: 44,
      shipName: 'Parked Vessel',
      piloted: false,
      currentPortID: 0,
    } satisfies Ship;
    usePlayerStore.setState((state) => ({
      player: state.player ? {
        ...state.player,
        currentShipID: 43,
        ships: { '42': activeShip, '43': commandedShip, '44': parkedShip },
      } : null,
    }));

    render(<ServicesPanel ship={activeShip} renamePrice={5_000} />);

    expect(screen.queryByText('Commanded Vessel')).not.toBeInTheDocument();
    expect(screen.getByText('Parked Vessel')).toBeInTheDocument();
  });

  it('calculates sale value from the hull and bound equipment', () => {
    const breakdown = calculateShipSaleBreakdown(
      {
        ...activeShip,
        inventory: [{
          inventoryID: 1,
          itemKey: 'itemPlanetScanner',
          itemDetails: '',
          count: 1,
          damagedCount: 0,
          totalCount: 1,
        }],
      },
      { shipBaseCost: 100_000 } as ShipClass,
      { itemPlanetScanner: 20_000 },
    );

    expect(breakdown).toEqual({ hullValue: 50_000, boundEquipmentValue: 10_000, totalValue: 60_000 });
  });

  it('offers a sale for owned hardware even when its purchase capacity is full', async () => {
    const sellInventoryItem = vi.fn().mockResolvedValue(true);
    usePortStore.setState({
      submittingTrade: false,
      sellInventoryItem,
    });

    render(
      <EquipmentPurchasePanel
        itemKey="itemCloakingDevice"
        name="Cloaking Device"
        description="Hide and seek champion of the galaxy."
        maxAmount={1}
        currentAmount={1}
        inventoryID={314}
        price={25_000}
        playerCredits={0}
      />,
    );

    const sale = screen.getByRole('button', { name: 'Sell (12,500 ea)' });
    expect(sale).toBeEnabled();
    expect(sale).not.toHaveClass('sectorum-btn-sm');

    await userEvent.click(sale);

    expect(sellInventoryItem).toHaveBeenCalledWith(314, 'Cloaking Device', 1, 12_500);
  });

  it('clamps the hardware quantity to the remaining ship capacity', () => {
    render(
      <EquipmentPurchasePanel
        itemKey="itemMarkerBeacon"
        name="Marker Beacon"
        description="A persistent sector marker."
        maxAmount={3}
        currentAmount={2}
        inventoryAmount={0}
        purchaseLimit={10}
        price={1_000}
        playerCredits={10_000}
      />,
    );

    const quantity = screen.getByRole('spinbutton');
    fireEvent.change(quantity, { target: { value: '5' } });

    expect(quantity).toHaveValue(1);
    expect(screen.getByRole('button', { name: 'Purchase' })).toBeEnabled();
  });
});
