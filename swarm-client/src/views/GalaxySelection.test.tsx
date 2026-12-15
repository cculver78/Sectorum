import { fireEvent, render, screen } from '@testing-library/react';
import { afterAll, beforeEach, describe, expect, it, vi } from 'vitest';
import { sectorumApi } from '../api/client';
import { type Galaxy, type SectorumUser } from '../models';
import { useSessionStore } from '../state/useSessionStore';
import { GalaxySelection } from './GalaxySelection';

const getGalaxiesSpy = vi.spyOn(sectorumApi, 'getGalaxies');

const testUser: SectorumUser = {
  userID: 1,
  loginID: 'pilot',
  sessionGUID: 'session-guid',
  isAdmin: false,
  premiumMember: false,
  email: 'pilot@example.com',
  emailVerified: true,
  galaxies: [7],
};

const testGalaxy = { galaxyID: 7, galaxyName: 'Alpha' } as Galaxy;

describe('GalaxySelection', () => {
  beforeEach(() => {
    getGalaxiesSpy.mockReset();
    useSessionStore.setState({
      status: 'authenticated-no-galaxy',
      user: testUser,
      sessionGuid: testUser.sessionGUID,
      activeGalaxyId: null,
      error: '',
    });
  });

  afterAll(() => {
    getGalaxiesSpy.mockRestore();
  });

  it('allows a failed galaxy-list request to recover with Refresh', async () => {
    getGalaxiesSpy
      .mockRejectedValueOnce(new Error('The galaxy list could not be loaded.'))
      .mockResolvedValueOnce([testGalaxy]);

    render(<GalaxySelection />);

    expect(await screen.findByText('The galaxy list could not be loaded.')).toBeTruthy();

    const refreshButton = screen.getByRole('button', { name: 'Refresh' });
    expect(refreshButton).toBeTruthy();
    expect((refreshButton as HTMLButtonElement).disabled).toBe(false);
    fireEvent.click(refreshButton);

    expect(await screen.findByText('Alpha')).toBeTruthy();
    expect(screen.queryByText('The galaxy list could not be loaded.')).toBeNull();
    expect(getGalaxiesSpy).toHaveBeenCalledTimes(2);
  });
});
