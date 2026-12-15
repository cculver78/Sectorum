import { fireEvent, render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { AdminDebugModal } from '../features/admin/AdminDebugModal';
import type { Player } from '../models';
import { useGalaxyStore, usePlayerStore, useSessionStore } from '../state/stores';

describe('admin debug menu', () => {
  beforeEach(() => {
    useSessionStore.setState({
      sessionGuid: 'admin-session',
      user: {
        userID: 1,
        loginID: 'chuck',
        sessionGUID: 'admin-session',
        isAdmin: true,
        premiumMember: false,
        email: '',
        emailVerified: true,
        galaxies: [7],
      },
    });
    useGalaxyStore.setState({ activeGalaxyId: 7 });
    usePlayerStore.setState({
      player: {
        currentShipID: 42,
        locationType: 1, currentSectorNumber: 1,
      } as Player,
      planetClasses: {
        M: {
          classKey: 'M',
          className: 'Terran',
          classDescription: 'Earth-like world',
        },
        K: {
          classKey: 'K',
          className: 'Desert',
          classDescription: 'Arid world',
        },
      } as unknown as ReturnType<typeof usePlayerStore.getState>['planetClasses'],
    });
  });

  it('offers both core-sector and whole-galaxy mapping', () => {
    render(<AdminDebugModal isOpen onClose={vi.fn()} />);

    expect(screen.getByRole('button', { name: 'MAP SECTORS 1-10' })).toBeEnabled();
    expect(screen.getByRole('button', { name: 'MAP GALAXY' })).toBeEnabled();
  });

  it('asks for a planet type before creating a planet', () => {
    render(<AdminDebugModal isOpen onClose={vi.fn()} />);

    fireEvent.click(screen.getByRole('button', { name: 'CREATE PLANET' }));

    expect(screen.getByText('SELECT PLANET TYPE:')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'CLASS M — Terran' })).toBeEnabled();
    expect(screen.getByRole('button', { name: 'CLASS K — Desert' })).toBeEnabled();
  });
});
