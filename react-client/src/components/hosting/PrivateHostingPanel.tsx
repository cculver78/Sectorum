import { useEffect } from 'react';
import { useHostingStore } from '../../stores/useHostingStore';
import { useSessionStore } from '../../state/stores';
import { SectorumPanel } from '../ui/SectorumPanel';
import { SectorumButton } from '../ui/SectorumButton';
import { SectorumBadge } from '../ui/SectorumBadge';

/**
 * Private Galaxy Hosting panel.
 *
 * Shown on the GalaxyScreen as a right-side sidebar (wide) or top section
 * (narrow).  Functional parity with Flutter's `getHostingWidgets()` —
 * same state machine, same backend commands.
 *
 * Access is entitlement-based (`hasPrivateGalaxyBasic`), not plan-key-based,
 * so bundle subscribers also see the hosting UI.
 */
export function PrivateHostingPanel({
  onOpenCreateModal,
  onOpenDashboardModal,
}: {
  onOpenCreateModal: () => void;
  onOpenDashboardModal: () => void;
}) {
  const user = useSessionStore((s) => s.user);
  const billingStatus = useHostingStore((s) => s.billingStatus);
  const hostedGalaxy = useHostingStore((s) => s.hostedGalaxy);
  const loading = useHostingStore((s) => s.loading);
  const error = useHostingStore((s) => s.error);
  const isConfirmingPayment = useHostingStore((s) => s.isConfirmingPayment);
  const checkoutTimedOut = useHostingStore((s) => s.checkoutTimedOut);
  const isCreatingGalaxy = useHostingStore((s) => s.isCreatingGalaxy);
  const generationStatus = useHostingStore((s) => s.generationStatus);
  const hostingPlanPrice = useHostingStore((s) => s.hostingPlanPrice);
  const loadHostingStatus = useHostingStore((s) => s.loadHostingStatus);
  const startCheckout = useHostingStore((s) => s.startPrivateHostingCheckout);
  const refreshAfterTimeout = useHostingStore((s) => s.refreshAfterCheckoutTimeout);
  const refreshHostedGalaxy = useHostingStore((s) => s.refreshHostedGalaxy);
  const openPortal = useHostingStore((s) => s.openBillingPortal);

  // Load hosting status once when the panel mounts with an authenticated user
  // and billing data hasn't been fetched yet.
  useEffect(() => {
    if (user && !billingStatus) {
      void loadHostingStatus();
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [user?.userID]);

  if (!user) return null;

  const hasAccess = billingStatus?.hasPrivateGalaxyBasic === true;
  const generationNeedsRefresh = isCreatingGalaxy
    || generationStatus === 'building'
    || generationStatus === 'timed_out'
    || generationStatus === 'build_failed'
    || generationStatus === 'active';

  return (
    <SectorumPanel className="private-hosting-panel" corners>
      <div className="private-hosting-panel-inner">
        <h3 className="private-hosting-title">PRIVATE GALAXY HOSTING</h3>

        {error && (
          <p className="private-hosting-error" role="alert">{error}</p>
        )}

        {/* State B: Confirming payment */}
        {isConfirmingPayment && (
          <div className="private-hosting-confirming">
            <span className="sectorum-btn-spinner private-hosting-spinner" aria-hidden="true" />
            <p className="private-hosting-confirming-text">CONFIRMING PAYMENT…</p>
          </div>
        )}

        {/* State B-timeout: Checkout timed out — offer refresh */}
        {!isConfirmingPayment && checkoutTimedOut && (
          <div className="private-hosting-timeout">
            <p className="private-hosting-timeout-text">
              Payment confirmation timed out. If you completed checkout, click below to refresh.
            </p>
            <SectorumButton
              variant="quiet"
              size="sm"
              onClick={() => void refreshAfterTimeout()}
              loading={loading}
              disabled={loading}
            >
              REFRESH STATUS
            </SectorumButton>
          </div>
        )}

        {/* State A: No subscription, no hosted galaxy */}
        {!isConfirmingPayment && !checkoutTimedOut && !hasAccess && !hostedGalaxy && (
          <div className="private-hosting-subscribe">
            <span className="private-hosting-price">{hostingPlanPrice || 'SUBSCRIBE'}</span>
            <SectorumButton
              variant="primary"
              onClick={() => void startCheckout()}
              loading={loading}
              disabled={loading}
            >
              SUBSCRIBE
            </SectorumButton>
          </div>
        )}

        {!isConfirmingPayment && !checkoutTimedOut && hasAccess && !hostedGalaxy && generationNeedsRefresh && (
          <div className="private-hosting-timeout">
            <p className="private-hosting-timeout-text">
              GALAXY GENERATION IS STILL IN PROGRESS. REFRESH STATUS TO CHECK THE HOSTED GALAXY.
            </p>
            <SectorumButton
              variant="quiet"
              size="sm"
              onClick={() => void refreshHostedGalaxy()}
              loading={loading}
              disabled={loading}
            >
              REFRESH STATUS
            </SectorumButton>
          </div>
        )}

        {/* State C: Active subscription, no galaxy */}
        {!isConfirmingPayment && !checkoutTimedOut && hasAccess && !hostedGalaxy && !generationNeedsRefresh && (
          <div className="private-hosting-actions">
            <SectorumButton variant="primary" onClick={onOpenCreateModal}>
              CREATE GALAXY
            </SectorumButton>
            <BillingPortalButton onClick={() => void openPortal()} />
          </div>
        )}

        {/* State D: Hosted galaxy exists */}
        {!isConfirmingPayment && !checkoutTimedOut && hostedGalaxy && (
          <div className="private-hosting-actions">
            {/* State E: Billing locked (shown inline) */}
            {hostedGalaxy.lockedForBilling && (
              <SectorumBadge variant="danger" size="sm">
                LOCKED FOR BILLING
              </SectorumBadge>
            )}
            <SectorumButton variant="primary" onClick={onOpenDashboardModal}>
              DASHBOARD
            </SectorumButton>
            <BillingPortalButton onClick={() => void openPortal()} />
          </div>
        )}
      </div>
    </SectorumPanel>
  );
}

function BillingPortalButton({ onClick }: { onClick: () => void }) {
  return (
    <SectorumButton variant="quiet" size="sm" onClick={onClick}>
      BILLING PORTAL
    </SectorumButton>
  );
}
