import React from 'react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { ProtocolCodes } from '../api/protocolCodes';
import { sectorumApi } from '../api/client';
import { DangerSectorWarningModal } from '../components/game/DangerSectorWarningModal';
import { StarmapAutopilotHaltedModal } from '../features/map/StarmapAutopilotHaltedModal';
import { StarmapAutopilotModal } from '../features/map/StarmapAutopilotModal';
import { useMapStore } from '../state/mapStore';
import { useMovementStore } from '../state/movementStore';
import { useGalaxyStore, usePlayerStore, useSessionStore } from '../state/stores';
import { useNoticeStore } from '../state/noticeStore';
import { useQuestStore } from '../stores/useQuestStore';
import type { MapNote, Player } from '../models';

const dangerNote = (sectorNumber: number): MapNote => ({
  mapNoteID: sectorNumber,
  galaxyID: 1,
  sectorNumber,
  playerID: 7,
  goodSector: false,
  warningSector: false,
  badSector: true,
  notes: 'Minefield',
});

const player = {
  playerID: 7,
  galaxyID: 1,
  currentShipID: 10,
  locationType: 1, currentSectorNumber: 100,
  turnsLeft: 100,
  ships: {
    '10': {
      shipID: 10,
      locationType: 1, currentSectorNumber: 100,
      currentPortID: 0,
      currentPlanetID: 0,
      inventory: [],
    },
  },
} as unknown as Player;

describe('React Danger map-note routing', () => {
  beforeEach(() => {
    useMovementStore.getState().reset();
    useMapStore.setState({
      hasLoaded: true,
      mapNotes: {},
      selectedSectorNumber: null,
      routePath: [],
      routeAllowRedSectors: false,
      error: null,
    });
    useNoticeStore.setState({ notices: [] });
    useSessionStore.setState({ sessionGuid: 'test-session' });
    useGalaxyStore.setState({ activeGalaxyId: 1 });
  });

  afterEach(() => {
    vi.restoreAllMocks();
    useMovementStore.getState().reset();
    useMapStore.setState({
      hasLoaded: true,
      mapNotes: {},
      selectedSectorNumber: null,
      routePath: [],
      routeAllowRedSectors: false,
      error: null,
    });
    useNoticeStore.setState({ notices: [] });
    useSessionStore.setState({ sessionGuid: 'test-session' });
    useGalaxyStore.setState({ activeGalaxyId: 1 });
  });

  it('blocks a manual route at the first Danger map note until confirmed', async () => {
    usePlayerStore.setState({ player });
    useMapStore.setState({ hasLoaded: true, mapNotes: { 101: dangerNote(101) } });
    const moveSpy = vi.spyOn(sectorumApi.movement, 'moveShip').mockResolvedValue(ProtocolCodes.NO_ENTRY_REPORT);
    vi.spyOn(usePlayerStore.getState(), 'load').mockResolvedValue(undefined);
    vi.spyOn(useQuestStore.getState(), 'evaluateQuests').mockResolvedValue(undefined);

    const started = await useMovementStore.getState().moveShip(102, false, false, '101_102', 'NONE', true);

    expect(started).toBe(false);
    expect(moveSpy).not.toHaveBeenCalled();
    expect(useMovementStore.getState().dangerSectorPrompt).toMatchObject({
      dangerSectorNumber: 101,
      toSectorNumber: 102,
      pathStr: '101_102',
      usingCompass: true,
    });

    render(<DangerSectorWarningModal />);
    expect(screen.getByText(/marked DANGER/i)).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'ENTER ANYWAY' }));

    await vi.waitFor(() => expect(moveSpy).toHaveBeenCalledWith(
      1,
      10,
      102,
      false,
      false,
      '101_102',
      'NONE',
      true,
      'test-session',
      false,
      0,
    ));
    expect(useMovementStore.getState().dangerSectorPrompt).toBeNull();
  });

  it('preserves the original destination and route policy on a server red-sector halt', async () => {
    usePlayerStore.setState({ player });
    vi.spyOn(sectorumApi.movement, 'moveShip').mockResolvedValue(
      `${ProtocolCodes.FAILURE}|${ProtocolCodes.AUTOPILOT_RED_SECTOR}|sector=101`,
    );

    const started = await useMovementStore.getState().moveShip(
      101,
      false,
      true,
      '101_102',
      'express',
      false,
      false,
      false,
      false,
      102,
    );

    expect(started).toBe(false);
    expect(useMovementStore.getState().autopilotHalt).toMatchObject({
      kind: 'red-sector',
      threatSectorNumber: 101,
      path: [101, 102],
      apMode: 'express',
      allowRedSectors: false,
      requestedDestinationSector: 102,
    });
  });

  it('requires separate confirmation when the selected final destination is Danger', () => {
    const onSelectExpress = vi.fn();
    const onSelectStandard = vi.fn();
    useMapStore.setState({ selectedSectorNumber: 102, mapNotes: { 102: dangerNote(102) } });

    render(
      <StarmapAutopilotModal
        isOpen
        onClose={vi.fn()}
        onSelectExpress={onSelectExpress}
        onSelectStandard={onSelectStandard}
      />,
    );

    const express = screen.getByRole('button', { name: 'EXPRESS' });
    expect(express).toBeDisabled();
    fireEvent.click(screen.getByRole('checkbox', { name: /CONFIRM FINAL DANGER DESTINATION/i }));
    expect(express).toBeEnabled();
    fireEvent.click(express);
    expect(onSelectExpress).toHaveBeenCalledWith(false);
  });

  it('passes the per-route red-sector choice to the autopilot mode callback', () => {
    const onSelectExpress = vi.fn();
    useMapStore.setState({ selectedSectorNumber: 102 });

    render(
      <StarmapAutopilotModal
        isOpen
        onClose={vi.fn()}
        onSelectExpress={onSelectExpress}
        onSelectStandard={vi.fn()}
      />,
    );

    fireEvent.click(screen.getByRole('checkbox', { name: /USE RED SECTORS/i }));
    fireEvent.click(screen.getByRole('button', { name: 'EXPRESS' }));
    expect(onSelectExpress).toHaveBeenCalledWith(true);
  });

  it('uses the explicit continuation action for a server red-sector halt', () => {
    const onContinue = vi.fn();
    const onContinueThroughDanger = vi.fn();

    render(
      <StarmapAutopilotHaltedModal
        isOpen
        onClose={vi.fn()}
        onStop={vi.fn()}
        onContinue={onContinue}
        onContinueThroughDanger={onContinueThroughDanger}
        isRedSectorHalt
        sectorNumber={101}
      />,
    );

    fireEvent.click(screen.getByRole('button', { name: 'CONTINUE THROUGH DANGER' }));
    expect(onContinueThroughDanger).toHaveBeenCalledTimes(1);
    expect(onContinue).not.toHaveBeenCalled();
    expect(screen.getByRole('button', { name: 'STOP HERE' })).toBeInTheDocument();
  });
});
