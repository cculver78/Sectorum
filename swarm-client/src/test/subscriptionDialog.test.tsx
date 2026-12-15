import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import { describe, it, expect, vi, beforeEach } from 'vitest';
import { SubscriptionManagementDialog } from '../components/billing/SubscriptionManagementDialog';
import { useSessionStore } from '../state/useSessionStore';
import { useBillingStore } from '../state/useBillingStore';
import { sectorumApi } from '../api/client';
import type { SubscriptionEntry } from '../models/billing';

vi.mock('../api/client', () => ({
  sectorumApi: {
    billing: {
      openBillingPortal: vi.fn(),
      getSubscriptions: vi.fn(),
    },
  },
}));

describe('SubscriptionManagementDialog', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    useBillingStore.getState().resetBillingState();
    useSessionStore.setState({
      sessionGuid: 'test-session-guid',
      user: {
        userID: 42,
        loginID: 'testpilot',
        sessionGUID: 'test-session-guid',
        isAdmin: false,
        premiumMember: false,
        email: 'pilot@example.com',
        emailVerified: true,
        galaxies: [1],
      },
    });
  });

  it('renders administrator view when user is admin', () => {
    useSessionStore.setState({
      user: {
        userID: 1,
        loginID: 'adminuser',
        sessionGUID: 'test-guid',
        isAdmin: true,
        premiumMember: false,
        email: '',
        emailVerified: true,
        galaxies: [],
      },
    });

    const onClose = vi.fn();
    const onOpenPlanChooser = vi.fn();
    render(
      <SubscriptionManagementDialog
        onClose={onClose}
        onOpenPlanChooser={onOpenPlanChooser}
      />
    );

    expect(screen.getByText(/adminuser/i)).toBeDefined();
    expect(screen.getByText(/ADMINISTRATOR ACCESS/i)).toBeDefined();
    expect(screen.getByText(/No active Stripe subscription or renewal is required/i)).toBeDefined();
  });

  it('renders active subscription details and normal renewal info (>7 days)', () => {
    const futureDate = new Date(Date.now() + 20 * 24 * 60 * 60 * 1000).toISOString();
    const activeSub: SubscriptionEntry = {
      planKey: 'swarm_access',
      entitlementKeys: ['command_interface'],
      status: 'active',
      providerStatus: 'active',
      currentPeriodEnd: futureDate,
      stripeManaged: true,
    };
    useBillingStore.setState({ subscriptions: [activeSub] });

    render(
      <SubscriptionManagementDialog
        onClose={vi.fn()}
        onOpenPlanChooser={vi.fn()}
      />
    );

    expect(screen.getByText('S.W.A.R.M. Access')).toBeDefined();
    expect(screen.getByText('ACTIVE')).toBeDefined();
    expect(screen.getByText(/Next Renewal:/i)).toBeDefined();
    expect(screen.getByText(/20 days remaining/i)).toBeDefined();
    // 7-day warning should NOT be displayed
    expect(screen.queryByText(/SUBSCRIPTION RENEWAL NOTICE/i)).toBeNull();
  });

  it('renders prominent 7-day expiration notice when subscription is expiring soon', () => {
    const soonDate = new Date(Date.now() + 5 * 24 * 60 * 60 * 1000).toISOString();
    const soonSub: SubscriptionEntry = {
      planKey: 'swarm_access',
      entitlementKeys: ['command_interface'],
      status: 'active',
      providerStatus: 'active',
      currentPeriodEnd: soonDate,
      stripeManaged: true,
    };
    useBillingStore.setState({ subscriptions: [soonSub] });

    render(
      <SubscriptionManagementDialog
        onClose={vi.fn()}
        onOpenPlanChooser={vi.fn()}
      />
    );

    expect(screen.getByText(/SUBSCRIPTION RENEWAL NOTICE/i)).toBeDefined();
    expect(screen.getByText(/renews in/i)).toBeDefined();
    expect(screen.getByText(/5 day\(s\)/i)).toBeDefined();
  });

  it('handles Stripe Portal launch and blocked popup gracefully', async () => {
    const activeSub: SubscriptionEntry = {
      planKey: 'swarm_access',
      entitlementKeys: ['command_interface'],
      status: 'active',
      providerStatus: 'active',
      currentPeriodEnd: new Date(Date.now() + 10 * 86400000).toISOString(),
      stripeManaged: true,
    };
    useBillingStore.setState({ subscriptions: [activeSub] });

    vi.mocked(sectorumApi.billing.openBillingPortal).mockResolvedValue('https://billing.stripe.com/p/session/test');
    // Simulate window.open returning null (popup blocked)
    const windowOpenSpy = vi.spyOn(window, 'open').mockReturnValue(null);

    render(
      <SubscriptionManagementDialog
        onClose={vi.fn()}
        onOpenPlanChooser={vi.fn()}
      />
    );

    const stripeBtn = screen.getByRole('button', { name: /Manage in Stripe/i });
    fireEvent.click(stripeBtn);

    await waitFor(() => {
      expect(sectorumApi.billing.openBillingPortal).toHaveBeenCalledWith('test-session-guid');
      expect(windowOpenSpy).toHaveBeenCalled();
      expect(screen.getByText(/Popup was blocked by your browser/i)).toBeDefined();
      expect(screen.getByRole('link', { name: /Open Stripe Billing Portal/i })).toBeDefined();
    });
  });

  it('triggers onOpenPlanChooser when Change / View Plans is clicked', () => {
    const activeSub: SubscriptionEntry = {
      planKey: 'swarm_access',
      entitlementKeys: ['command_interface'],
      status: 'active',
      providerStatus: 'active',
      currentPeriodEnd: new Date(Date.now() + 10 * 86400000).toISOString(),
      stripeManaged: true,
    };
    useBillingStore.setState({ subscriptions: [activeSub] });

    const onClose = vi.fn();
    const onOpenPlanChooser = vi.fn();

    render(
      <SubscriptionManagementDialog
        onClose={onClose}
        onOpenPlanChooser={onOpenPlanChooser}
      />
    );

    const planBtn = screen.getByRole('button', { name: /Change \/ View Plans/i });
    fireEvent.click(planBtn);

    expect(onClose).toHaveBeenCalledOnce();
    expect(onOpenPlanChooser).toHaveBeenCalledOnce();
  });

  it('renders hosting-only subscription with explanatory notice and Stripe management', () => {
    const hostingSub: SubscriptionEntry = {
      planKey: 'private_galaxy_basic',
      entitlementKeys: ['private_galaxy_basic'],
      status: 'active',
      providerStatus: 'active',
      currentPeriodEnd: new Date(Date.now() + 15 * 86400000).toISOString(),
      stripeManaged: true,
    };
    useBillingStore.setState({ subscriptions: [hostingSub] });

    render(
      <SubscriptionManagementDialog
        onClose={vi.fn()}
        onOpenPlanChooser={vi.fn()}
      />
    );

    expect(screen.getAllByText('Private Galaxy Hosting').length).toBeGreaterThanOrEqual(1);
    expect(screen.getByText(/S\.W\.A\.R\.M\. Command Interface is not included with this plan/i)).toBeDefined();
    expect(screen.getByRole('button', { name: /Manage in Stripe/i })).toBeDefined();
  });

  it('triggers onClose when Close button is clicked', () => {
    const onClose = vi.fn();
    render(
      <SubscriptionManagementDialog
        onClose={onClose}
        onOpenPlanChooser={vi.fn()}
      />
    );

    const closeBtn = screen.getByRole('button', { name: 'Close' });
    fireEvent.click(closeBtn);

    expect(onClose).toHaveBeenCalledOnce();
  });
});
