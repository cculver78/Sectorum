import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import React from 'react';
import { CorporationCustomization } from '../components/game/corporation/CorporationCustomization';
import { usePlayerStore, useSessionStore } from '../state/stores';
import { useCorporationStore } from '../state/useCorporationStore';
import { sectorumApi } from '../api/client';
import type { Player, AccountLogoStatus, CorporationDirectoryEntry } from '../models';

vi.mock('../api/client', () => ({
  API_BASE_URL: '/api/',
  sectorumApi: {
    corporation: {
      getAccountLogoStatus: vi.fn(),
      getUserLogoBlob: vi.fn(),
      uploadLogo: vi.fn(),
      applyLogoToCorporation: vi.fn(),
      removeLogoFromCorporation: vi.fn(),
      deleteAccountLogo: vi.fn(),
    },
    billing: {
      startCheckout: vi.fn(),
    },
  },
}));

describe('CorporationCustomization Component', () => {
  const mockPlayer: Player = {
    playerID: 101,
    userID: 50,
    galaxyID: 5,
    playerName: 'Commander Shepard',
    corporationID: 10,
    corporationName: 'Alliance Corp',
    credits: 1000,
    experience: 500,
  } as unknown as Player;

  const mockDirectory: CorporationDirectoryEntry[] = [
    {
      corporationID: 10,
      corporationName: 'Alliance Corp',
      ceoPlayerID: 101,
      ceoName: 'Commander Shepard',
      hasCustomLogo: false,
      customLogoRevision: 0,
      members: [],
    },
  ];

  beforeEach(() => {
    vi.clearAllMocks();
    usePlayerStore.setState({ player: mockPlayer });
    useSessionStore.setState({ sessionGuid: 'test-session-guid' });
    useCorporationStore.setState({
      directory: mockDirectory,
      logoStatus: null,
      logoBlobUrl: null,
      loadingLogo: false,
      logoError: null,
    });
  });

  it('renders locked purchase banner when user has no active entitlement', async () => {
    const unentitledStatus: AccountLogoStatus = {
      moderationStatus: '',
      fileStatus: '',
      revision: 0,
      uploadDate: '',
      isSubscriptionActive: false,
      hasGalaxyCosmeticEntitlement: false,
      hasAccess: false,
      galaxyID: 5,
      playerID: 101,
    };
    vi.mocked(sectorumApi.corporation.getAccountLogoStatus).mockResolvedValue(unentitledStatus);

    render(<CorporationCustomization isCeo={true} />);

    await waitFor(() => {
      expect(screen.getByText('LOCKED — PURCHASE REQUIRED')).toBeInTheDocument();
    });

    expect(screen.getByText('UNLOCK LOGO FOR $0.99')).toBeInTheDocument();
    expect(screen.getByText(/One-time purchase • Survives character resets/i)).toBeInTheDocument();
  });

  it('initiates Stripe Checkout with galaxyID and playerID when purchase is clicked', async () => {
    const unentitledStatus: AccountLogoStatus = {
      moderationStatus: '',
      fileStatus: '',
      revision: 0,
      uploadDate: '',
      isSubscriptionActive: false,
      hasGalaxyCosmeticEntitlement: false,
      hasAccess: false,
      galaxyID: 5,
      playerID: 101,
    };
    vi.mocked(sectorumApi.corporation.getAccountLogoStatus).mockResolvedValue(unentitledStatus);
    vi.mocked(sectorumApi.billing.startCheckout).mockResolvedValue('https://checkout.stripe.com/pay/cs_test_123');

    // Spy on window.location
    const originalLocation = window.location;
    // @ts-expect-error test mock
    delete window.location;
    window.location = { ...originalLocation, href: '' };

    render(<CorporationCustomization isCeo={true} />);

    await waitFor(() => {
      expect(screen.getByText('UNLOCK LOGO FOR $0.99')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByText('UNLOCK LOGO FOR $0.99'));

    await waitFor(() => {
      expect(sectorumApi.billing.startCheckout).toHaveBeenCalledWith(
        'custom_corporation_logo',
        'test-session-guid',
        5,
        101
      );
      expect(window.location.href).toBe('https://checkout.stripe.com/pay/cs_test_123');
    });

    window.location = originalLocation;
  });

  it('renders unlocked status when user has galaxy cosmetic entitlement', async () => {
    const entitledStatus: AccountLogoStatus = {
      moderationStatus: 'Approved',
      fileStatus: 'Stored',
      revision: 1,
      uploadDate: '2026-10-02T12:00:00Z',
      isSubscriptionActive: false,
      hasGalaxyCosmeticEntitlement: true,
      hasAccess: true,
      galaxyID: 5,
      playerID: 101,
    };
    vi.mocked(sectorumApi.corporation.getAccountLogoStatus).mockResolvedValue(entitledStatus);
    vi.mocked(sectorumApi.corporation.getUserLogoBlob).mockResolvedValue(new Blob(['test'], { type: 'image/png' }));

    render(<CorporationCustomization isCeo={true} />);

    await waitFor(() => {
      expect(screen.getByText('ACCESS UNLOCKED')).toBeInTheDocument();
    });

    expect(screen.getByText('APPROVED')).toBeInTheDocument();
    expect(screen.getByText('APPLY TO CORPORATION')).toBeInTheDocument();
  });

  it('shows the moderation note for a rejected upload after its file is deleted', async () => {
    vi.mocked(sectorumApi.corporation.getAccountLogoStatus).mockResolvedValue({
      moderationStatus: 'Rejected',
      fileStatus: 'Deleted',
      revision: 2,
      uploadDate: '2026-10-02T12:00:00Z',
      moderationNote: 'Please remove the copyrighted mark.',
      isSubscriptionActive: true,
      hasGalaxyCosmeticEntitlement: false,
      hasAccess: true,
      galaxyID: 5,
      playerID: 101,
    });

    render(<CorporationCustomization isCeo={true} />);

    expect(await screen.findByText('REJECTED')).toBeInTheDocument();
    expect(screen.getByText('Moderator note: Please remove the copyrighted mark.')).toBeInTheDocument();
  });

  it('allows CEO to apply approved logo to the corporation', async () => {
    const entitledStatus: AccountLogoStatus = {
      moderationStatus: 'Approved',
      fileStatus: 'Stored',
      revision: 1,
      uploadDate: '2026-10-02T12:00:00Z',
      isSubscriptionActive: true,
      hasGalaxyCosmeticEntitlement: false,
      hasAccess: true,
      galaxyID: 5,
      playerID: 101,
    };
    vi.mocked(sectorumApi.corporation.getAccountLogoStatus).mockResolvedValue(entitledStatus);
    vi.mocked(sectorumApi.corporation.applyLogoToCorporation).mockResolvedValue('SUCCESS');

    render(<CorporationCustomization isCeo={true} />);

    await waitFor(() => {
      expect(screen.getByText('APPLY TO CORPORATION')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByText('APPLY TO CORPORATION'));

    await waitFor(() => {
      expect(sectorumApi.corporation.applyLogoToCorporation).toHaveBeenCalledWith(5, 10, 'test-session-guid');
    });
  });

  it('validates file upload format and rejects non-image files', async () => {
    const entitledStatus: AccountLogoStatus = {
      moderationStatus: '',
      fileStatus: '',
      revision: 0,
      uploadDate: '',
      isSubscriptionActive: true,
      hasGalaxyCosmeticEntitlement: false,
      hasAccess: true,
      galaxyID: 5,
      playerID: 101,
    };
    vi.mocked(sectorumApi.corporation.getAccountLogoStatus).mockResolvedValue(entitledStatus);

    render(<CorporationCustomization isCeo={true} />);

    await waitFor(() => {
      expect(screen.getByText('SELECT IMAGE FILE...')).toBeInTheDocument();
    });

    const fileInput = document.getElementById('corp-logo-file-picker') as HTMLInputElement;
    const invalidFile = new File(['text'], 'test.txt', { type: 'text/plain' });

    fireEvent.change(fileInput, { target: { files: [invalidFile] } });

    await waitFor(() => {
      expect(screen.getByText(/Please select a valid image file/i)).toBeInTheDocument();
    });
  });

  it('accepts a PNG image dropped onto the upload area', async () => {
    const entitledStatus: AccountLogoStatus = {
      moderationStatus: '',
      fileStatus: '',
      revision: 0,
      uploadDate: '',
      isSubscriptionActive: true,
      hasGalaxyCosmeticEntitlement: false,
      hasAccess: true,
      galaxyID: 5,
      playerID: 101,
    };
    vi.mocked(sectorumApi.corporation.getAccountLogoStatus).mockResolvedValue(entitledStatus);

    render(<CorporationCustomization isCeo={true} />);

    const dropHint = await screen.findByText('or drop a PNG, JPG, or WebP image here');
    const file = new File(['png-bytes'], 'logo.png', { type: 'image/png' });
    fireEvent.drop(dropHint.parentElement!, { dataTransfer: { files: [file] } });

    expect(await screen.findByText('Ready to Upload')).toBeInTheDocument();
    expect(screen.getByText(/logo\.png/)).toBeInTheDocument();
  });
});
