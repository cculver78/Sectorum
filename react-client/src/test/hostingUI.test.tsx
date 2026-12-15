import { describe, expect, it, vi, beforeEach, afterEach } from 'vitest';
import { act, render, screen, fireEvent, waitFor } from '@testing-library/react';
import React from 'react';

// ---------------------------------------------------------------------------
// vi.mock calls must reference only inline values — no top-level variables.
// ---------------------------------------------------------------------------

vi.mock('../api/client', () => ({
  sectorumApi: {
    billing: {
      startCheckout: vi.fn(),
      openBillingPortal: vi.fn(),
      getUserBillingStatus: vi.fn().mockResolvedValue({
        hasPrivateGalaxyBasic: false,
        status: 'none',
        currentPeriodEnd: '',
        hostedPlanKey: '',
      }),
      getSubscriptions: vi.fn(),
      getPrivateGalaxyStatus: vi.fn().mockResolvedValue(null),
      createPrivateGalaxy: vi.fn(),
      updatePrivateGalaxyPassword: vi.fn(),
      deleteHostedGalaxy: vi.fn(),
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

vi.mock('../state/stores', () => ({
  useSessionStore: Object.assign(
    (selector: (s: any) => any) => selector({
      user: { userID: 1, loginID: 'testuser', sessionGUID: 'guid', isAdmin: false, premiumMember: false, email: '', emailVerified: true, galaxies: [1] },
      sessionGuid: 'guid',
    }),
    { getState: () => ({ sessionGuid: 'guid' }) },
  ),
  useGalaxyStore: Object.assign(
    (selector: (s: any) => any) => selector({
      galaxies: [],
      status: 'ready',
      error: '',
      joinStatus: 'idle',
      load: vi.fn(),
      enter: vi.fn(),
      join: vi.fn(),
      activeGalaxyId: null,
    }),
    { getState: () => ({ load: vi.fn() }) },
  ),
}));

// Import components after mocks
import { PrivateHostingPanel } from '../components/hosting/PrivateHostingPanel';
import { PrivateGalaxyCreateModal } from '../components/hosting/PrivateGalaxyCreateModal';
import { PrivateGalaxyDashboardModal } from '../components/hosting/PrivateGalaxyDashboardModal';
import { useHostingStore, setSessionAccessor } from '../stores/useHostingStore';
import type { HostedGalaxyStatus } from '../models/billing';

// Wire the session accessor for the hosting store under test
setSessionAccessor(() => 'guid');

// ---------------------------------------------------------------------------
// Helpers
// ---------------------------------------------------------------------------

function setHostingState(patch: Partial<ReturnType<typeof useHostingStore.getState>>) {
  useHostingStore.setState(patch);
}

const noop = () => {};

// ---------------------------------------------------------------------------
// PrivateHostingPanel tests
// ---------------------------------------------------------------------------

describe('PrivateHostingPanel', () => {
  beforeEach(() => {
    useHostingStore.getState().reset();
  });

  afterEach(() => {
    vi.clearAllMocks();
  });

  it('renders SUBSCRIBE button when no subscription', () => {
    setHostingState({
      billingStatus: { hasPrivateGalaxyBasic: false, status: 'none', currentPeriodEnd: '', hostedPlanKey: '' },
      hostedGalaxy: null,
      hostingPlanPrice: '$5 / MONTH',
    });
    render(<PrivateHostingPanel onOpenCreateModal={noop} onOpenDashboardModal={noop} />);
    expect(screen.getByText('$5 / MONTH')).toBeTruthy();
    expect(screen.getByRole('button', { name: 'SUBSCRIBE' })).toBeTruthy();
  });

  it('updates the displayed price when server pricing loads', () => {
    setHostingState({
      billingStatus: { hasPrivateGalaxyBasic: false, status: 'none', currentPeriodEnd: '', hostedPlanKey: '' },
      hostedGalaxy: null,
      hostingPlanPrice: '',
    });
    render(<PrivateHostingPanel onOpenCreateModal={noop} onOpenDashboardModal={noop} />);

    expect(screen.getByRole('button', { name: 'SUBSCRIBE' })).toBeTruthy();
    act(() => {
      useHostingStore.setState({ hostingPlanPrice: '$7 / MONTH' });
    });

    expect(screen.getByText('$7 / MONTH')).toBeTruthy();
  });

  it('renders CREATE GALAXY when subscription active and no galaxy', () => {
    setHostingState({
      billingStatus: { hasPrivateGalaxyBasic: true, status: 'active', currentPeriodEnd: '', hostedPlanKey: 'private_galaxy_basic' },
      hostedGalaxy: null,
    });
    render(<PrivateHostingPanel onOpenCreateModal={noop} onOpenDashboardModal={noop} />);
    expect(screen.getByText('CREATE GALAXY')).toBeTruthy();
  });

  it('keeps generation recovery controls visible instead of offering a duplicate create', () => {
    setHostingState({
      billingStatus: { hasPrivateGalaxyBasic: true, status: 'active', currentPeriodEnd: '', hostedPlanKey: 'private_galaxy_basic' },
      hostedGalaxy: null,
      generationStatus: 'active',
      isCreatingGalaxy: false,
    });
    render(<PrivateHostingPanel onOpenCreateModal={noop} onOpenDashboardModal={noop} />);
    expect(screen.queryByText('CREATE GALAXY')).toBeNull();
    expect(screen.getByText(/GALAXY GENERATION IS STILL IN PROGRESS/)).toBeTruthy();
  });

  it('renders DASHBOARD when galaxy exists', () => {
    const galaxy: HostedGalaxyStatus = {
      galaxyID: 1, galaxyName: 'Test', privateHostedStatus: 'active',
      lockedForBilling: false, readyForJoin: true, bigBangComplete: true,
    };
    setHostingState({
      billingStatus: { hasPrivateGalaxyBasic: true, status: 'active', currentPeriodEnd: '', hostedPlanKey: 'private_galaxy_basic' },
      hostedGalaxy: galaxy,
    });
    render(<PrivateHostingPanel onOpenCreateModal={noop} onOpenDashboardModal={noop} />);
    expect(screen.getByText('DASHBOARD')).toBeTruthy();
  });

  it('renders BILLING PORTAL button when subscription is active', () => {
    setHostingState({
      billingStatus: { hasPrivateGalaxyBasic: true, status: 'active', currentPeriodEnd: '', hostedPlanKey: 'private_galaxy_basic' },
      hostedGalaxy: null,
    });
    render(<PrivateHostingPanel onOpenCreateModal={noop} onOpenDashboardModal={noop} />);
    expect(screen.getByText('BILLING PORTAL')).toBeTruthy();
  });

  it('shows LOCKED FOR BILLING badge when galaxy is billing-locked', () => {
    const galaxy: HostedGalaxyStatus = {
      galaxyID: 1, galaxyName: 'Test', privateHostedStatus: 'locked_billing',
      lockedForBilling: true, readyForJoin: false, bigBangComplete: true,
    };
    setHostingState({
      billingStatus: { hasPrivateGalaxyBasic: false, status: 'canceled', currentPeriodEnd: '', hostedPlanKey: '' },
      hostedGalaxy: galaxy,
    });
    render(<PrivateHostingPanel onOpenCreateModal={noop} onOpenDashboardModal={noop} />);
    expect(screen.getByText('LOCKED FOR BILLING')).toBeTruthy();
  });

  it('shows confirming payment spinner', () => {
    setHostingState({
      isConfirmingPayment: true,
      billingStatus: { hasPrivateGalaxyBasic: false, status: 'none', currentPeriodEnd: '', hostedPlanKey: '' },
    });
    render(<PrivateHostingPanel onOpenCreateModal={noop} onOpenDashboardModal={noop} />);
    expect(screen.getByText('CONFIRMING PAYMENT…')).toBeTruthy();
  });

  it('shows REFRESH STATUS after checkout timeout', () => {
    setHostingState({
      isConfirmingPayment: false,
      checkoutTimedOut: true,
      billingStatus: { hasPrivateGalaxyBasic: false, status: 'none', currentPeriodEnd: '', hostedPlanKey: '' },
    });
    render(<PrivateHostingPanel onOpenCreateModal={noop} onOpenDashboardModal={noop} />);
    expect(screen.getByText('REFRESH STATUS')).toBeTruthy();
  });

  it('displays error message', () => {
    setHostingState({
      error: 'Something went wrong',
      billingStatus: { hasPrivateGalaxyBasic: false, status: 'none', currentPeriodEnd: '', hostedPlanKey: '' },
    });
    render(<PrivateHostingPanel onOpenCreateModal={noop} onOpenDashboardModal={noop} />);
    expect(screen.getByText('Something went wrong')).toBeTruthy();
  });
});

// ---------------------------------------------------------------------------
// PrivateGalaxyCreateModal tests
// ---------------------------------------------------------------------------

describe('PrivateGalaxyCreateModal', () => {
  beforeEach(() => {
    useHostingStore.getState().reset();
  });

  afterEach(() => {
    vi.clearAllMocks();
  });

  it('renders the form when open', () => {
    render(<PrivateGalaxyCreateModal isOpen={true} onClose={noop} onSuccess={noop} />);
    expect(screen.getByLabelText('GALAXY NAME')).toBeTruthy();
    expect(screen.getByText('CREATE')).toBeTruthy();
    expect(screen.getByText('CANCEL')).toBeTruthy();
  });

  it('does not render when closed', () => {
    render(<PrivateGalaxyCreateModal isOpen={false} onClose={noop} onSuccess={noop} />);
    expect(screen.queryByText('CREATE')).toBeNull();
  });

  it('shows preset description for Casual Friends', () => {
    render(<PrivateGalaxyCreateModal isOpen={true} onClose={noop} onSuccess={noop} />);
    expect(screen.getByText(/500 Sectors/)).toBeTruthy();
  });

  it('validates empty galaxy name', () => {
    render(<PrivateGalaxyCreateModal isOpen={true} onClose={noop} onSuccess={noop} />);
    fireEvent.click(screen.getByText('CREATE'));
    expect(screen.getByText('Galaxy name is required.')).toBeTruthy();
  });

  it('validates password confirmation mismatch', () => {
    render(<PrivateGalaxyCreateModal isOpen={true} onClose={noop} onSuccess={noop} />);
    const nameInput = screen.getByLabelText('GALAXY NAME');
    fireEvent.change(nameInput, { target: { value: 'Test Galaxy' } });
    const passwordInput = screen.getByLabelText('PASSWORD (OPTIONAL)');
    fireEvent.change(passwordInput, { target: { value: 'abc123' } });
    // Confirm password field appears after password is entered
    const confirmInput = screen.getByLabelText('CONFIRM PASSWORD');
    fireEvent.change(confirmInput, { target: { value: 'xyz789' } });
    fireEvent.click(screen.getByText('CREATE'));
    expect(screen.getByText('Passwords do not match.')).toBeTruthy();
  });

  it('reports completion even when the modal was closed during generation', async () => {
    const onSuccess = vi.fn();
    setHostingState({ generationStatus: 'active' });
    render(<PrivateGalaxyCreateModal isOpen={false} onClose={noop} onSuccess={onSuccess} />);

    await waitFor(() => expect(onSuccess).toHaveBeenCalledOnce());
    expect(useHostingStore.getState().generationStatus).toBe('');
  });
});

// ---------------------------------------------------------------------------
// PrivateGalaxyDashboardModal tests
// ---------------------------------------------------------------------------

describe('PrivateGalaxyDashboardModal', () => {
  const activeGalaxy: HostedGalaxyStatus = {
    galaxyID: 42,
    galaxyName: 'Alpha Galaxy',
    privateHostedStatus: 'active',
    lockedForBilling: false,
    readyForJoin: true,
    bigBangComplete: true,
  };

  beforeEach(() => {
    useHostingStore.getState().reset();
  });

  afterEach(() => {
    vi.clearAllMocks();
  });

  it('displays galaxy name and status', () => {
    render(<PrivateGalaxyDashboardModal isOpen={true} onClose={noop} statusData={activeGalaxy} />);
    expect(screen.getByText('Alpha Galaxy')).toBeTruthy();
    expect(screen.getByText('ACTIVE')).toBeTruthy();
  });

  it('shows CHANGE PASSWORD button', () => {
    render(<PrivateGalaxyDashboardModal isOpen={true} onClose={noop} statusData={activeGalaxy} />);
    expect(screen.getByText('CHANGE PASSWORD')).toBeTruthy();
  });

  it('shows DELETE button', () => {
    render(<PrivateGalaxyDashboardModal isOpen={true} onClose={noop} statusData={activeGalaxy} />);
    expect(screen.getByText('DELETE')).toBeTruthy();
  });

  it('clicking DELETE shows confirmation', () => {
    render(<PrivateGalaxyDashboardModal isOpen={true} onClose={noop} statusData={activeGalaxy} />);
    fireEvent.click(screen.getByText('DELETE'));
    expect(screen.getByText('DELETE THIS GALAXY?')).toBeTruthy();
    expect(screen.getByText('YES')).toBeTruthy();
    expect(screen.getByText('NO')).toBeTruthy();
  });

  it('clicking CHANGE PASSWORD shows password form', () => {
    render(<PrivateGalaxyDashboardModal isOpen={true} onClose={noop} statusData={activeGalaxy} />);
    fireEvent.click(screen.getByText('CHANGE PASSWORD'));
    expect(screen.getByLabelText('NEW PASSWORD')).toBeTruthy();
    expect(screen.getByLabelText('CONFIRM PASSWORD')).toBeTruthy();
    expect(screen.getByText('SAVE PASSWORD')).toBeTruthy();
  });

  it('shows LOCKED (BILLING) for billing-locked galaxy', () => {
    const lockedGalaxy: HostedGalaxyStatus = {
      ...activeGalaxy,
      privateHostedStatus: 'locked_billing',
      lockedForBilling: true,
    };
    render(<PrivateGalaxyDashboardModal isOpen={true} onClose={noop} statusData={lockedGalaxy} />);
    expect(screen.getByText('LOCKED (BILLING)')).toBeTruthy();
  });

  it('shows GENERATING (BIG BANG) for building galaxy', () => {
    const buildingGalaxy: HostedGalaxyStatus = {
      ...activeGalaxy,
      privateHostedStatus: 'building',
      readyForJoin: false,
      bigBangComplete: false,
    };
    render(<PrivateGalaxyDashboardModal isOpen={true} onClose={noop} statusData={buildingGalaxy} />);
    expect(screen.getByText('GENERATING (BIG BANG)')).toBeTruthy();
  });
});
