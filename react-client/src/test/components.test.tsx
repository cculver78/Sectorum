import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import React from 'react';
import { SectorumButton } from '../components/ui/SectorumButton';
import { SectorumBadge } from '../components/ui/SectorumBadge';
import { GravityScannerPanel } from '../components/game/GravityScannerPanel';
import { SectorEntityIcon } from '../components/game/SectorEntityIcon';
import { ShipStatusPanel } from '../components/game/ShipStatusPanel';
import { RecentActivityPanel, formatActivityDateTime } from '../components/RecentActivityPanel';
import { usePlayerStore, usePublicActivityStore } from '../state/stores';
import { usePlanetStore } from '../state/planetStore';
import { usePortStore } from '../state/portStore';
import type { Player, Sector, Ship, ShipClass } from '../models';
import { LoginEventsModal } from '../components/game/LoginEventsModal';
import { GameHeader } from '../components/game/GameHeader';
import { GameNav } from '../components/game/GameNav';
import { ShipOpsView } from '../components/game/ShipOpsView';

describe('Sectorum UI Components and Visual Gameplay', () => {
  it('shows the unread mail count on the COMMS navigation tab', () => {
    render(
      <GameNav
        activeView="sector"
        onChangeView={vi.fn()}
        unreadMailCount={4}
      />,
    );

    expect(screen.getByRole('tab', { name: /Comms/ })).toHaveTextContent('4');
  });

  it('shows the persistent warning when the commanded ship has no password', () => {
    render(
      <GameHeader
        galaxyName="TEST GALAXY"
        playerName="COMMANDER"
        currentSectorNumber={1}
        hasShipPassword={false}
        onLogout={vi.fn()}
      />,
    );

    expect(screen.getByRole('status')).toHaveTextContent('SHIP PASSWORD NOT SET');
    expect(screen.getByRole('status')).toHaveAttribute(
      'title',
      'Open Ship Ops > Security to set a ship password.',
    );
  });

  it('opens Ship Ops security from the ship-password warning', async () => {
    const onOpenShipSecurity = vi.fn();
    render(
      <GameHeader
        playerName="COMMANDER"
        currentSectorNumber={1}
        hasShipPassword={false}
        onOpenShipSecurity={onOpenShipSecurity}
        onLogout={vi.fn()}
      />,
    );

    await userEvent.click(screen.getByRole('button', { name: 'Open Ship Ops security to set a ship password' }));
    expect(onOpenShipSecurity).toHaveBeenCalledOnce();
  });

  it('exposes a persistent control for reopening News Since Last Login', async () => {
    const onOpenLoginNews = vi.fn();
    render(
      <GameHeader
        playerName="COMMANDER"
        currentSectorNumber={1}
        hasShipPassword
        loginNewsCount={2}
        onOpenLoginNews={onOpenLoginNews}
        onLogout={vi.fn()}
      />,
    );

    const newsButton = screen.getByRole('button', { name: 'Open News Since Last Login (2 events)' });
    expect(newsButton).toHaveAttribute('title', 'Reopen News Since Last Login');
    await userEvent.click(newsButton);
    expect(onOpenLoginNews).toHaveBeenCalledOnce();
  });

  it('identifies the header badge as a local active-session indicator', () => {
    render(
      <GameHeader
        playerName="COMMANDER"
        currentSectorNumber={1}
        hasShipPassword
        onLogout={vi.fn()}
      />,
    );

    expect(screen.getByText('SESSION ACTIVE')).toBeInTheDocument();
    expect(screen.getByLabelText('Session active; this does not track commander presence')).toHaveAttribute(
      'title',
      'Confirms this cockpit session is active; it does not track commander presence.',
    );
    expect(screen.queryByText('ONLINE')).not.toBeInTheDocument();
  });

  it('separates Ship Ops inventory from ship-password security', async () => {
    const ship = {
      shipID: 42,
      shipName: 'TEST VESSEL',
      inventory: [],
      password: '',
      currentPortID: 0,
      currentPlanetID: 0,
      towingShipID: 0,
      beingTowedByShipID: 0,
    } as unknown as Ship;

    render(
      <ShipOpsView
        ship={ship}
        player={{} as Player}
        onCompassComplete={vi.fn()}
      />,
    );

    expect(screen.getByRole('tab', { name: 'Inventory' })).toHaveAttribute('aria-selected', 'true');
    await userEvent.click(screen.getByRole('tab', { name: /Security/ }));

    expect(screen.getByRole('heading', { name: 'Ship Password' })).toBeInTheDocument();
    expect(screen.getByRole('alert')).toHaveTextContent('THIS SHIP HAS NO PASSWORD');
    expect(screen.getByRole('button', { name: 'CLEAR PASSWORD' })).toBeDisabled();
  });

  it('opens Ship Ops directly on Security when requested by the cockpit header', () => {
    const ship = {
      shipID: 42,
      shipName: 'TEST VESSEL',
      inventory: [],
      password: '',
      currentPortID: 0,
      currentPlanetID: 0,
      towingShipID: 0,
      beingTowedByShipID: 0,
    } as unknown as Ship;

    render(
      <ShipOpsView
        ship={ship}
        player={{} as Player}
        securityRequest={1}
        onCompassComplete={vi.fn()}
      />,
    );

    expect(screen.getByRole('tab', { name: /Security/ })).toHaveAttribute('aria-selected', 'true');
    expect(screen.getByRole('heading', { name: 'Ship Password' })).toBeInTheDocument();
  });

  it('disables corporate password controls for a non-CEO member', async () => {
    const ship = {
      shipID: 42,
      shipName: 'CORPORATE VESSEL',
      owningPlayerID: 7,
      owningCorporationID: 9,
      inventory: [],
      password: 'LOCKED',
      currentPortID: 0,
      currentPlanetID: 0,
      towingShipID: 0,
      beingTowedByShipID: 0,
    } as unknown as Ship;
    const player = {
      playerID: 8,
      corporationID: 9,
      corporation: { corporationID: 9, owningPlayerID: 7 },
    } as Player;

    render(
      <ShipOpsView
        ship={ship}
        player={player}
        onCompassComplete={vi.fn()}
      />,
    );

    await userEvent.click(screen.getByRole('tab', { name: /Security/ }));

    expect(screen.getByRole('note')).toHaveTextContent('Only the corporation CEO');
    expect(screen.getByLabelText('New password')).toBeDisabled();
    expect(screen.getByRole('button', { name: 'CHANGE PASSWORD' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'CLEAR PASSWORD' })).toBeDisabled();
  });

  it('shows personal events waiting since the last login and closes the log', async () => {
    const onClose = vi.fn();
    render(
      <LoginEventsModal
        events={[{
          galaxyLogID: 17,
          galaxyID: 7,
          galaxyName: 'Test Galaxy',
          playerID: 42,
          logDate: '2026-08-25T12:00:00Z',
          message: 'Your ship was towed.',
        }]}
        onClose={onClose}
      />,
    );

    expect(screen.getByRole('dialog')).toBeInTheDocument();
    expect(screen.getByText('Your ship was towed.')).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'CLOSE' }));
    expect(onClose).toHaveBeenCalledTimes(1);
  });

  it('renders SectorumButton with loading and disabled states', () => {
    const { rerender } = render(<SectorumButton loading>Action</SectorumButton>);
    const button = screen.getByRole('button');
    expect(button).toBeDisabled();
    expect(button.querySelector('.sectorum-btn-spinner')).not.toBeNull();

    rerender(<SectorumButton variant="quiet">Engage</SectorumButton>);
    expect(button).not.toBeDisabled();
    expect(screen.getByText('Engage')).toBeInTheDocument();
  });

  it('renders SectorumBadge with mode and dot styles', () => {
    render(<SectorumBadge variant="success" dot>ONLINE</SectorumBadge>);
    const badge = screen.getByText('ONLINE');
    expect(badge).toBeInTheDocument();
    expect(badge.closest('.sectorum-badge-success')).not.toBeNull();
  });

  it('renders GravityScannerPanel with formatted density and raw toggle', () => {
    render(
      <GravityScannerPanel
        scanResult="Sector #908,ANOMALY13954"
      />,
    );

    expect(screen.getByText('Sector #908')).toBeInTheDocument();
    expect(screen.getByText('ANOMALY DETECTED')).toBeInTheDocument();
    expect(screen.getByText('13,954 units')).toBeInTheDocument();
  });

  it('renders SectorEntityIcon with title and image', () => {
    render(
      <SectorEntityIcon 
        title="ZEPHYR SHIP" 
        subtitle="GLEN DISETH" 
        extra="(GALACTIC MARAUDER)" 
        imageUrl="/assets/images/ships/zephyr.png" 
      />
    );
    expect(screen.getByText('ZEPHYR SHIP')).toBeInTheDocument();
    expect(screen.getByText('GLEN DISETH')).toBeInTheDocument();
    expect(screen.getByText('(GALACTIC MARAUDER)')).toBeInTheDocument();
    const img = screen.getByRole('img');
    expect(img).toHaveAttribute('src', '/assets/images/ships/zephyr.png');
  });

  it('shows activity dates and invokes the refresh action', async () => {
    const initialActivity = {
      galaxyLogID: 1,
      galaxyID: 1,
      galaxyName: 'Test',
      playerID: 0,
      logDate: '2026-08-13T21:09:37.143Z',
      message: 'An older ship arrives',
    };
    const refreshActivity = vi.fn();

    usePublicActivityStore.setState({
      activities: [initialActivity],
      status: 'ready',
      error: '',
      load: refreshActivity,
    });

    const { unmount } = render(<RecentActivityPanel />);

    expect(formatActivityDateTime(initialActivity.logDate)).toContain('2026');
    expect(screen.getByText(formatActivityDateTime(initialActivity.logDate))).toBeInTheDocument();

    await userEvent.click(screen.getByRole('button', { name: 'Refresh recent activity' }));

    expect(refreshActivity).toHaveBeenCalledTimes(1);
    unmount();
    usePublicActivityStore.getState().reset();
  });

  it('opens cargo details, shows artwork, and asks for a jettison quantity', async () => {
    const jettisonCargo = vi.fn().mockResolvedValue(true);
    usePlayerStore.setState({ jettisonCargo, jettisonStatus: 'idle' });

    const ship = {
      shipID: 42,
      shipClassKey: 'pulseexplorer',
      shipName: 'TEST VESSEL',
      totalHolds: 450,
      fuelHolds: 281,
      organicsHolds: 0,
      equipmentHolds: 81,
      colonistHolds: 0,
      credits: 1000,
      shields: 20,
      fighters: 10,
      disabled: false,
    } as Ship;
    const player = {
      alignment: 100,
      turnsLeft: 100,
      bankCredits: 1000,
      experience: 0,
      currentLevel: 1,
    } as Player;
    const sector = { territoryID: 0, safeZone: false } as Sector;

    const { unmount } = render(<ShipStatusPanel player={player} ship={ship} sector={sector} />);

    await userEvent.click(screen.getByRole('button', { name: 'Open Fuel Ore cargo details' }));
    expect(screen.getByRole('dialog')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: 'Fuel Ore' })).toHaveAttribute(
      'src',
      '/assets/images/fuel.png',
    );

    const quantity = screen.getByRole('spinbutton');
    await userEvent.clear(quantity);
    await userEvent.type(quantity, '12');
    await userEvent.click(screen.getByRole('button', { name: 'Jettison 12 Fuel Ore' }));

    expect(jettisonCargo).toHaveBeenCalledWith('fuel', 12);

    await userEvent.click(screen.getByRole('button', { name: 'Open Colonists cargo details' }));
    expect(screen.getByText(/Every colonist released reduces your alignment by 1/i)).toBeInTheDocument();

    unmount();
    usePlayerStore.getState().reset();
  });

  it('keeps docked and landed departure actions in persistent telemetry', async () => {
    const player = {
      turnsLeft: 100,
      bankCredits: 1000,
      alignment: 100,
      experience: 0,
      currentLevel: 1,
    } as Player;
    const baseShip = {
      shipID: 42,
      shipClassKey: 'pulseexplorer',
      shipName: 'TEST VESSEL',
      totalHolds: 450,
      fuelHolds: 0,
      organicsHolds: 0,
      equipmentHolds: 0,
      colonistHolds: 0,
      credits: 1000,
      shields: 20,
      fighters: 10,
      disabled: false,
      inventory: [],
    } as unknown as Ship;

    const disembark = vi.fn().mockResolvedValue(true);
    const dockedComplete = vi.fn();
    usePortStore.setState({ disembark, undocking: false });
    const docked = {
      ...baseShip,
      currentPortID: 7,
      currentPlanetID: 0,
    } as Ship;
    const { unmount: unmountDocked } = render(
      <ShipStatusPanel
        player={player}
        ship={docked}
        sector={{ territoryID: 0, safeZone: false, port: { portID: 7, portName: 'ORBITAL HUB' } } as Sector}
        onLocationActionComplete={dockedComplete}
      />,
    );

    expect(screen.getByText('DOCKED AT PORT')).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'DISENGAGE PORT' }));
    expect(disembark).toHaveBeenCalledOnce();
    expect(dockedComplete).toHaveBeenCalledOnce();
    unmountDocked();
    usePortStore.getState().reset();

    const launch = vi.fn().mockResolvedValue(true);
    const landedComplete = vi.fn();
    usePlanetStore.setState({ launch, launching: false });
    const landed = {
      ...baseShip,
      currentPortID: 0,
      currentPlanetID: 3,
    } as Ship;
    const { unmount: unmountLanded } = render(
      <ShipStatusPanel
        player={player}
        ship={landed}
        sector={{
          territoryID: 0,
          safeZone: false,
          planets: [{ planetID: 3, planetName: 'TERRA' }],
        } as Sector}
        onLocationActionComplete={landedComplete}
      />,
    );

    expect(screen.getByText('LANDED ON PLANET')).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'LEAVE PLANET' }));
    expect(launch).toHaveBeenCalledOnce();
    expect(landedComplete).toHaveBeenCalledOnce();
    unmountLanded();
    usePlanetStore.getState().reset();
    usePlayerStore.getState().reset();
  });

  it('opens commanded vessel details with artwork, current values, limits, and equipment tags', async () => {
    usePlayerStore.setState({
      shipClasses: {
        pulseexplorer: {
          key: 'pulseexplorer',
          name: 'Pulse Explorer',
          maxFighters: 375,
          maxShields: 100,
          maxHolds: 25,
          minHolds: 10,
          planetScanner: true,
          defaultEscapePod: false,
          canTow: true,
        } as ShipClass,
      },
    });

    const ship = {
      shipID: 42,
      shipClassKey: 'pulseexplorer',
      shipName: 'TEST VESSEL',
      totalHolds: 450,
      fuelHolds: 281,
      organicsHolds: 0,
      equipmentHolds: 81,
      colonistHolds: 0,
      credits: 1000,
      shields: 20,
      fighters: 10,
      disabled: false,
      inventory: [{ itemKey: 'itemPlanetScanner', count: 1 }],
    } as Ship;
    const player = {
      turnsLeft: 100,
      bankCredits: 1000,
      alignment: 100,
      experience: 0,
      currentLevel: 1,
    } as Player;
    const sector = { territoryID: 0, safeZone: false } as Sector;

    const { unmount } = render(<ShipStatusPanel player={player} ship={ship} sector={sector} />);

    expect(screen.getByText('Pulse Explorer')).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'Open TEST VESSEL ship details' }));

    expect(screen.getByRole('dialog')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: 'TEST VESSEL — Pulse Explorer' })).toHaveAttribute(
      'src',
      '/assets/images/ships/pulseexplorer.png',
    );
    expect(screen.getByText('20 / 100')).toBeInTheDocument();
    expect(screen.getByText('10 / 375')).toBeInTheDocument();
    expect(screen.getByText('Planet Scanner').parentElement).toHaveTextContent('YES');
    expect(screen.getAllByText('EQUIPPED')).toHaveLength(1);

    await userEvent.click(screen.getByRole('presentation'));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    unmount();
    usePlayerStore.getState().reset();
  });
});
