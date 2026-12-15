import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import React from 'react';
import { CommanderPictureCustomization } from '../components/game/profile/CommanderPictureCustomization';
import { usePlayerStore, useSessionStore } from '../state/stores';
import { usePlayerPictureStore } from '../state/usePlayerPictureStore';
import { sectorumApi } from '../api/client';
import type { Player, PlayerPictureStatus } from '../models';

vi.mock('../api/client', () => ({
  API_BASE_URL: '/api/',
  sectorumApi: {
    picture: {
      getPlayerPictureStatus: vi.fn(),
      uploadPicture: vi.fn(),
      cancelPendingPicture: vi.fn(),
      getPrivatePictureBlob: vi.fn(),
      getPlayerPictureUrl: vi.fn((userId: number, rev: number) => `/api/pictures/users/${userId}/picture?rev=${rev}`),
      getPrivatePicturePreviewUrl: vi.fn((id: number) => `/api/pictures/user/picture/${id}`),
    },
    billing: {
      startCheckout: vi.fn(),
    },
  },
}));

describe('CommanderPictureCustomization Component', () => {
  const mockPlayer: Player = {
    playerID: 101,
    userID: 50,
    galaxyID: 1,
    playerName: 'Commander Shepard',
    corporationID: 0,
    corporationName: '',
  } as unknown as Player;

  const defaultUnentitledStatus: PlayerPictureStatus = {
    hasAccess: false,
    hasCosmetic: false,
    isSubscriptionActive: false,
    currentRevision: 0,
    entitlementExpiredDate: null,
    scheduledDeletionDate: null,
    approvedPictureId: null,
    approvedModerationStatus: null,
    approvedSubmissionDate: null,
    pendingPictureId: null,
    pendingModerationStatus: null,
    pendingSubmissionDate: null,
    moderationNote: '',
  };

  const defaultEntitledApprovedStatus: PlayerPictureStatus = {
    hasAccess: true,
    hasCosmetic: true,
    isSubscriptionActive: false,
    currentRevision: 2,
    entitlementExpiredDate: null,
    scheduledDeletionDate: null,
    approvedPictureId: 88,
    approvedModerationStatus: 'Approved',
    approvedSubmissionDate: '2026-09-01T12:00:00Z',
    pendingPictureId: null,
    pendingModerationStatus: null,
    pendingSubmissionDate: null,
    moderationNote: '',
  };

  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(sectorumApi.picture.getPrivatePictureBlob).mockResolvedValue(new Blob(['picture'], { type: 'image/png' }));
    usePlayerStore.setState({ player: mockPlayer });
    useSessionStore.setState({ sessionGuid: 'test-session-guid' });
    usePlayerPictureStore.getState().reset();
    globalThis.URL.createObjectURL = vi.fn(() => 'blob:mock-preview-url');
    globalThis.URL.revokeObjectURL = vi.fn();
  });

  it('renders locked purchase state when user does not have access', async () => {
    vi.mocked(sectorumApi.picture.getPlayerPictureStatus).mockResolvedValue(defaultUnentitledStatus);

    render(<CommanderPictureCustomization />);

    await waitFor(() => {
      expect(screen.getByText(/LOCKED — PURCHASE REQUIRED/i)).toBeDefined();
    });

    expect(screen.getByText(/UNLOCK PICTURE FOR \$1.00/i)).toBeDefined();
    expect(screen.getByText(/One-time purchase • Account-wide • No virtual currency/i)).toBeDefined();
  });

  it('initiates checkout on clicking unlock button', async () => {
    vi.mocked(sectorumApi.picture.getPlayerPictureStatus).mockResolvedValue(defaultUnentitledStatus);
    vi.mocked(sectorumApi.billing.startCheckout).mockResolvedValue('https://checkout.stripe.com/test-session');

    // Mock window.location
    const originalLocation = window.location;
    // @ts-expect-error mock location
    delete window.location;
    window.location = { href: '' } as unknown as Location;

    render(<CommanderPictureCustomization />);

    await waitFor(() => {
      expect(screen.getByText(/UNLOCK PICTURE FOR \$1.00/i)).toBeDefined();
    });

    fireEvent.click(screen.getByText(/UNLOCK PICTURE FOR \$1.00/i));

    await waitFor(() => {
      expect(sectorumApi.billing.startCheckout).toHaveBeenCalledWith(
        'custom_player_picture',
        'test-session-guid'
      );
    });

    window.location = originalLocation;
  });

  it('renders unlocked state with active approved picture', async () => {
    vi.mocked(sectorumApi.picture.getPlayerPictureStatus).mockResolvedValue(defaultEntitledApprovedStatus);

    render(<CommanderPictureCustomization />);

    await waitFor(() => {
      expect(screen.getByText(/ACCESS UNLOCKED/i)).toBeDefined();
    });

    expect(screen.getByText(/Custom Picture Active \(Rev 2\)/i)).toBeDefined();
    expect(screen.queryByText(/UNLOCK PICTURE FOR \$1.00/i)).toBeNull();
  });

  it('renders pending replacement banner and handles cancelation', async () => {
    const statusWithPending: PlayerPictureStatus = {
      ...defaultEntitledApprovedStatus,
      pendingPictureId: 99,
      pendingModerationStatus: 'Pending',
      pendingSubmissionDate: '2026-10-02T10:00:00Z',
    };

    vi.mocked(sectorumApi.picture.getPlayerPictureStatus).mockResolvedValue(statusWithPending);
    vi.mocked(sectorumApi.picture.cancelPendingPicture).mockResolvedValue({
      success: true,
      message: 'Pending picture canceled.',
    });

    // Mock window.confirm
    vi.spyOn(window, 'confirm').mockReturnValue(true);

    render(<CommanderPictureCustomization />);

    await waitFor(() => {
      expect(screen.getByText(/Pending Replacement/i)).toBeDefined();
    });

    expect(screen.getByText(/PENDING REVIEW/i)).toBeDefined();
    await waitFor(() => {
      expect(sectorumApi.picture.getPrivatePictureBlob).toHaveBeenCalledWith(99, 'test-session-guid');
    });
    const cancelBtn = screen.getByText(/CANCEL SUBMISSION/i);
    expect(cancelBtn).toBeDefined();

    fireEvent.click(cancelBtn);

    await waitFor(() => {
      expect(sectorumApi.picture.cancelPendingPicture).toHaveBeenCalledWith('test-session-guid');
    });
  });

  it('renders grace period alert when scheduledDeletionDate is present and unentitled', async () => {
    const graceStatus: PlayerPictureStatus = {
      ...defaultUnentitledStatus,
      approvedPictureId: 88,
      approvedModerationStatus: 'Approved',
      scheduledDeletionDate: '2026-10-31T00:00:00Z',
    };

    vi.mocked(sectorumApi.picture.getPlayerPictureStatus).mockResolvedValue(graceStatus);

    render(<CommanderPictureCustomization />);

    await waitFor(() => {
      expect(screen.getByText(/Grace Period Active:/i)).toBeDefined();
    });
  });

  it('renders hidden status when picture was hidden by administrator', async () => {
    const hiddenStatus: PlayerPictureStatus = {
      ...defaultEntitledApprovedStatus,
      approvedModerationStatus: 'Hidden',
      moderationNote: 'Inappropriate avatar content',
    };

    vi.mocked(sectorumApi.picture.getPlayerPictureStatus).mockResolvedValue(hiddenStatus);

    render(<CommanderPictureCustomization />);

    await waitFor(() => {
      expect(screen.getByText(/Hidden by Administrator/i)).toBeDefined();
    });
    expect(screen.getByText(/Moderator Note: Inappropriate avatar content/i)).toBeDefined();
  });

  it('validates file size on upload attempt', async () => {
    vi.mocked(sectorumApi.picture.getPlayerPictureStatus).mockResolvedValue(defaultEntitledApprovedStatus);

    const { container } = render(<CommanderPictureCustomization />);

    await waitFor(() => {
      expect(screen.getByText(/Upload Replacement Picture/i)).toBeDefined();
    });

    const fileInput = container.querySelector('input[type="file"]') as HTMLInputElement;
    expect(fileInput).toBeDefined();

    // Create file > 2MB
    const oversizedFile = new File(['a'.repeat(3 * 1024 * 1024)], 'huge.png', { type: 'image/png' });

    fireEvent.change(fileInput, { target: { files: [oversizedFile] } });

    await waitFor(() => {
      expect(screen.getByText(/Image file size must be less than 2MB/i)).toBeDefined();
    });
  });

  it('rejects image formats that the server does not support', async () => {
    vi.mocked(sectorumApi.picture.getPlayerPictureStatus).mockResolvedValue(defaultEntitledApprovedStatus);

    const { container } = render(<CommanderPictureCustomization />);

    await waitFor(() => {
      expect(screen.getByText(/Upload Replacement Picture/i)).toBeDefined();
    });

    const fileInput = container.querySelector('input[type="file"]') as HTMLInputElement;
    const gifFile = new File(['gif'], 'portrait.gif', { type: 'image/gif' });
    fireEvent.change(fileInput, { target: { files: [gifFile] } });

    expect(screen.getByText(/PNG, JPEG, or WebP/i)).toBeDefined();
    expect(sectorumApi.picture.uploadPicture).not.toHaveBeenCalled();
  });
});
