import { describe, expect, it, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent } from '@testing-library/react';
import React from 'react';
import type { Galaxy, SectorumUser } from '../models';
import { GalaxyScreen } from '../components/GalaxyScreen';
import { useGalaxyStore, useSessionStore } from '../state/stores';
import { sectorumApi } from '../api/client';

vi.mock('../api/client', () => ({
  sectorumApi: {
    getGalaxies: vi.fn(),
    resumeSession: vi.fn(),
    playerLaunchedGalaxy: vi.fn(),
    playerLeftGalaxy: vi.fn(),
    joinGalaxy: vi.fn(),
    resetPlayerInGalaxy: vi.fn(),
    admin: {
      createGalaxy: vi.fn(),
      resetServerCache: vi.fn(),
    },
  },
  SectorumApiError: class SectorumApiError extends Error {
    code: string;
    constructor(message: string, code: string) {
      super(message);
      this.code = code;
    }
  },
}));

vi.mock('../stores/useHostingStore', () => ({
  useHostingStore: (selector: (s: any) => any) =>
    selector({
      hostedGalaxy: null,
      loadHostingStatus: vi.fn(),
    }),
  setSessionAccessor: vi.fn(),
}));

const mockGalaxy: Galaxy = {
  galaxyID: 38,
  galaxyName: 'Big LeQuasar',
  active: true,
  bigBangComplete: true,
  readyForJoin: true,
  privateGame: false,
  locked: false,
  closed: false,
  lockedForBilling: false,
  seed: 1,
  eliminationMode: 1,
  gameOver: false,
  age: 42,
  totalPlayers: 15,
  maxPlayers: 500,
  numberOfSectors: 2500,
  cols: 50,
  rows: 50,
  dataVersion: 1,
  activePlayers: 8,
  pvpEnabled: true,
  description: 'A deep space sector realm.',
  isPrivateHosted: false,
  ownerUsername: '',
  fuelBasePrice: 24,
  organicsBasePrice: 91,
  equipmentBasePrice: 50,
  turnsToBuildPort: 1,
  turnsToAttackPort: 1,
  properties: {},
};

describe('DeadPlayer Galaxy Re-entry Flow', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    useGalaxyStore.setState({
      galaxies: [mockGalaxy],
      activeGalaxyId: null,
      status: 'ready',
      error: '',
      joinStatus: 'idle',
    });
  });

  it('DeadPlayer_IsRecognizedAsExistingGalaxyCharacter', () => {
    // User has galaxy 38 with negative ID indicating Dead = true (per GetGalaxiesForUser protocol)
    const deadUser: SectorumUser = {
      userID: 294,
      loginID: 'Deathticket',
      sessionGUID: 'session-deathticket-guid',
      isAdmin: false,
      premiumMember: false,
      email: 'deathticket@example.com',
      emailVerified: true,
      galaxies: [-38],
    };

    useSessionStore.setState({
      user: deadUser,
      sessionGuid: 'session-deathticket-guid',
    });

    render(<GalaxyScreen />);

    // 1. Must NOT show first-time registration button
    expect(screen.queryByRole('button', { name: /JOIN GALAXY/i })).toBeNull();

    // 2. Must display KNOCKED OUT badge
    expect(screen.getByText('KNOCKED OUT')).toBeDefined();

    // 3. A dead existing character must not be offered the new-player registration flow.
    expect(screen.queryByText('NEW COMMANDER REGISTRATION')).toBeNull();
  });

  it('DeadPlayer_Reentry_ShowsKnockoutMessage', () => {
    const deadUser: SectorumUser = {
      userID: 294,
      loginID: 'Deathticket',
      sessionGUID: 'session-deathticket-guid',
      isAdmin: false,
      premiumMember: false,
      email: 'deathticket@example.com',
      emailVerified: true,
      galaxies: [-38],
    };

    useSessionStore.setState({
      user: deadUser,
      sessionGuid: 'session-deathticket-guid',
    });

    render(<GalaxyScreen />);

    // Show preserved character state and make the daily return timing clear.
    expect(screen.getByText('COMMANDER DOWN // TEMPORARY KNOCKOUT')).toBeDefined();
    expect(
      screen.getByText(
        /Your ship was destroyed in combat\. Starfleet rescue recovered your commander to Sector 1 with all character progress, level, and bank credits preserved\. Flight clearance will resume after the next daily exturn\./i,
      ),
    ).toBeDefined();

    // The normal enter action must be replaced and unavailable during knockout.
    const actionBtn = screen.getByRole('button', { name: 'KNOCKED OUT UNTIL NEXT EXTURN' });
    expect(actionBtn).toBeDefined();
    expect((actionBtn as HTMLButtonElement).disabled).toBe(true);
  });

  it('prevents direct store enter() and join() calls when player is dead', async () => {
    const deadUser: SectorumUser = {
      userID: 294,
      loginID: 'Deathticket',
      sessionGUID: 'session-deathticket-guid',
      isAdmin: false,
      premiumMember: false,
      email: 'deathticket@example.com',
      emailVerified: true,
      galaxies: [-38],
    };

    useSessionStore.setState({
      user: deadUser,
      sessionGuid: 'session-deathticket-guid',
    });

    // Attempting to enter should be blocked
    await useGalaxyStore.getState().enter(38);
    expect(sectorumApi.playerLaunchedGalaxy).not.toHaveBeenCalled();
    expect(useGalaxyStore.getState().error).toContain('knocked out until the next daily exturn');

    // Attempting to join an already-enlisted dead player galaxy should be blocked
    const joinResult = await useGalaxyStore.getState().join({
      galaxyId: 38,
      playerName: 'Deathticket',
      shipName: 'New Ship',
      password: '',
      originStory: 'standard',
    });
    expect(joinResult).toBe(false);
    expect(sectorumApi.joinGalaxy).not.toHaveBeenCalled();
    expect(useGalaxyStore.getState().error).toContain('already enlisted in this galaxy');
  });

  it('restores normal entry immediately after exturn clears the knockout', async () => {
    // A galaxy-list refresh reloads membership, allowing the same commander back in after exturn.
    const revivedUser: SectorumUser = {
      userID: 294,
      loginID: 'Deathticket',
      sessionGUID: 'session-deathticket-guid',
      isAdmin: false,
      premiumMember: false,
      email: 'deathticket@example.com',
      emailVerified: true,
      galaxies: [38],
    };

    useSessionStore.setState({
      user: {
        ...revivedUser,
        galaxies: [-38],
      },
      sessionGuid: 'session-deathticket-guid',
    });

    vi.mocked(sectorumApi.getGalaxies).mockResolvedValue([mockGalaxy]);
    vi.mocked(sectorumApi.resumeSession).mockResolvedValue(revivedUser);
    await useGalaxyStore.getState().load();
    expect(useSessionStore.getState().user?.galaxies).toEqual([38]);

    render(<GalaxyScreen />);

    // 1. Shows ENLISTED badge
    expect(screen.getByText('ENLISTED')).toBeDefined();

    // 2. Knockout banner is no longer displayed
    expect(screen.queryByText('COMMANDER DOWN // TEMPORARY KNOCKOUT')).toBeNull();

    // 3. Action button is ENTER GALAXY and enabled
    const enterBtn = screen.getByRole('button', { name: 'ENTER GALAXY' });
    expect(enterBtn).toBeDefined();
    expect((enterBtn as HTMLButtonElement).disabled).toBe(false);

    // 4. Clicking enter invokes the enter action
    vi.mocked(sectorumApi.playerLaunchedGalaxy).mockResolvedValue('1');
    fireEvent.click(enterBtn);
    expect(useGalaxyStore.getState().activeGalaxyId).toBe(38);
  });
});
