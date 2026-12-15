import { useState } from 'react';
import { DialogWindow } from '../DialogWindow';
import { Win31Button } from '../Win31Button';
import { useSessionStore } from '../../state/useSessionStore';
import { useBillingStore } from '../../state/useBillingStore';
import { sectorumApi } from '../../api/client';
import { ProtocolCodes } from '../../api/protocolCodes';
import {
  getSubscriptionDisplayName,
  getSubscriptionDaysRemaining,
  getPrimarySwarmSubscription,
  getActiveEntitlements,
  formatPeriodEndDate,
  isSubscriptionActive,
} from '../../utils/formatBilling';

function isValidHttpUrl(url: string): boolean {
  try {
    const parsed = new URL(url);
    return parsed.protocol === 'https:' || parsed.protocol === 'http:';
  } catch {
    return false;
  }
}

interface SubscriptionManagementDialogProps {
  onClose: () => void;
  onOpenPlanChooser: () => void;
}

export function SubscriptionManagementDialog({
  onClose,
  onOpenPlanChooser,
}: SubscriptionManagementDialogProps) {
  const user = useSessionStore((state) => state.user);
  const subscriptions = useBillingStore((state) => state.subscriptions);
  const isLoadingSubscriptions = useBillingStore((state) => state.isLoadingSubscriptions);
  const billingError = useBillingStore((state) => state.billingError);
  const loadSubscriptions = useBillingStore((state) => state.loadSubscriptions);

  const [isRefreshing, setIsRefreshing] = useState(false);
  const [portalLoading, setPortalLoading] = useState(false);
  const [portalMessage, setPortalMessage] = useState('');
  const [directPortalUrl, setDirectPortalUrl] = useState('');

  const isAdmin = Boolean(user?.isAdmin);
  const primarySub = getPrimarySwarmSubscription(subscriptions);
  const activeSubs = subscriptions.filter(isSubscriptionActive);
  const hostingSub = activeSubs.find((s) => s.entitlementKeys.includes('private_galaxy_basic'));
  const displayedSub = primarySub ?? hostingSub ?? activeSubs[0];
  const activeEntitlements = getActiveEntitlements(subscriptions);
  const daysRemaining = getSubscriptionDaysRemaining(displayedSub);
  const isCanceled = displayedSub?.status?.toLowerCase() === 'canceled';
  const isExpiringSoon = !isAdmin && displayedSub !== undefined && daysRemaining !== null && daysRemaining <= 7;
  const formattedEndDate = displayedSub?.currentPeriodEnd
    ? formatPeriodEndDate(displayedSub.currentPeriodEnd)
    : '';

  const handleRefresh = async () => {
    setIsRefreshing(true);
    setPortalMessage('');
    try {
      await loadSubscriptions();
    } finally {
      setIsRefreshing(false);
    }
  };

  const handleOpenStripePortal = async () => {
    const { sessionGuid } = useSessionStore.getState();
    if (!sessionGuid) return;

    // Reserve the browser window during the click gesture.  Navigating a
    // window only after the async API call is commonly rejected by popup
    // blockers; the fallback link remains available if reservation fails.
    const popup = window.open('', '_blank', 'noopener,noreferrer');

    setPortalLoading(true);
    setPortalMessage('');
    setDirectPortalUrl('');

    try {
      const response = await sectorumApi.billing.openBillingPortal(sessionGuid);
      if (response === ProtocolCodes.NOSTRIPECUSTOMER) {
        popup?.close();
        setPortalMessage('This account access is granted manually and is not managed through Stripe.');
      } else if (response && isValidHttpUrl(response)) {
        if (!popup || popup.closed || typeof popup.closed === 'undefined') {
          // Browser popup blocker prevented automatic opening
          setDirectPortalUrl(response);
          setPortalMessage('Popup was blocked by your browser. Click the link below to open Stripe:');
        } else {
          popup.location.href = response;
          setPortalMessage('Stripe Billing Portal opened in a new browser tab.');
        }
      } else {
        popup?.close();
        setPortalMessage('Could not retrieve billing portal link from server.');
      }
    } catch {
      popup?.close();
      setPortalMessage('Network error while opening Stripe Billing Portal.');
    } finally {
      setPortalLoading(false);
    }
  };

  return (
    <DialogWindow
      title="S.W.A.R.M. Subscription Management"
      onClose={onClose}
      initialWidth={500}
      initialHeight={420}
      minWidth={400}
      minHeight={320}
    >
      <div style={{ display: 'flex', flexDirection: 'column', height: '100%', gap: '10px' }}>
        {/* Account Banner */}
        <div
          style={{
            background: 'var(--win-surface, #c0c0c0)',
            border: '1px solid #808080',
            padding: '6px 8px',
            fontSize: '12px',
            display: 'flex',
            justifyContent: 'space-between',
            alignItems: 'center',
          }}
        >
          <div>
            <strong>Pilot:</strong> {user?.loginID || 'Unknown'} &nbsp;|&nbsp;
            <strong>ID:</strong> {user?.userID || 'N/A'}
          </div>
          <div style={{ fontWeight: 'bold', color: isAdmin ? '#000080' : 'inherit' }}>
            {isAdmin ? '👑 Administrator' : primarySub ? 'Active Member' : displayedSub ? 'Hosting Member' : 'Standard'}
          </div>
        </div>

        {/* 7-Day Warning Notice Banner */}
        {isExpiringSoon && (
          <div
            style={{
              background: '#fff0f0',
              border: '2px solid #800000',
              padding: '8px 10px',
              color: '#800000',
              fontSize: '12px',
              display: 'flex',
              alignItems: 'center',
              gap: '10px',
            }}
          >
            <span style={{ fontSize: '20px' }}>⚠️</span>
            <div>
              <div style={{ fontWeight: 'bold' }}>
                SUBSCRIPTION {isCanceled ? 'EXPIRATION' : 'RENEWAL'} NOTICE
              </div>
              <div style={{ marginTop: '2px', fontSize: '11px' }}>
                Your subscription {isCanceled ? 'expires' : 'renews'} in{' '}
                <strong>{daysRemaining} day(s)</strong> on <strong>{formattedEndDate}</strong>.
                {isCanceled
                  ? ' Renew or resubscribe before this date to avoid service interruption.'
                  : ' Ensure payment information is current in the Stripe portal.'}
              </div>
            </div>
          </div>
        )}

        {/* Main Details Card */}
        <div
          style={{
            flex: 1,
            background: '#ffffff',
            border: '1px solid #808080',
            padding: '10px',
            overflowY: 'auto',
            fontSize: '12px',
            color: '#000000',
          }}
        >
          {isLoadingSubscriptions ? (
            <div>Refreshing subscription status...</div>
          ) : isAdmin ? (
            <div>
              <div style={{ fontWeight: 'bold', fontSize: '13px', marginBottom: '6px', color: '#000080' }}>
                ADMINISTRATOR ACCESS
              </div>
              <p style={{ margin: '4px 0', lineHeight: '1.4' }}>
                This account has full administrative authority in Sectorum. S.W.A.R.M. command features,
                scripting, developer workbench, macros, and automation are available under administrator policy.
                Private galaxy hosting access follows the current server-side hosting policy.
              </p>
              <div style={{ marginTop: '12px', color: '#555555', fontStyle: 'italic' }}>
                No active Stripe subscription or renewal is required for administrator accounts.
              </div>
            </div>
          ) : displayedSub ? (
            <div>
              {!primarySub && (
                <div
                  style={{
                    background: '#f0f4ff',
                    border: '1px solid #7090d0',
                    padding: '6px 8px',
                    marginBottom: '10px',
                    fontSize: '11px',
                    color: '#103070',
                  }}
                >
                  <strong>Note:</strong> S.W.A.R.M. Command Interface is not included with this plan. To unlock automated trade and scripting, visit Change / View Plans to add S.W.A.R.M. access or upgrade to the Sectorum Bundle.
                </div>
              )}
              <div
                style={{
                  display: 'flex',
                  justifyContent: 'space-between',
                  alignItems: 'center',
                  borderBottom: '1px solid #c0c0c0',
                  paddingBottom: '6px',
                  marginBottom: '10px',
                }}
              >
                <span style={{ fontWeight: 'bold', fontSize: '14px', color: '#000080' }}>
                  {getSubscriptionDisplayName(displayedSub.planKey)}
                </span>
                <span
                  style={{
                    padding: '2px 8px',
                    fontSize: '11px',
                    fontWeight: 'bold',
                    background:
                      displayedSub.status.toLowerCase() === 'active' ? '#e6ffe6' : '#fff3cd',
                    border: `1px solid ${
                      displayedSub.status.toLowerCase() === 'active' ? '#2e7d32' : '#856404'
                    }`,
                    color:
                      displayedSub.status.toLowerCase() === 'active' ? '#1b5e20' : '#856404',
                  }}
                >
                  {displayedSub.status.toUpperCase()}
                </span>
              </div>

              <div
                style={{
                  display: 'grid',
                  gridTemplateColumns: '130px 1fr',
                  rowGap: '8px',
                  columnGap: '8px',
                  fontSize: '12px',
                }}
              >
                <strong>Entitlements:</strong>
                <div>
                  {(activeEntitlements.length ? activeEntitlements : displayedSub.entitlementKeys)
                    .map((k) =>
                      k === 'command_interface'
                        ? 'S.W.A.R.M. Command Interface'
                        : k === 'private_galaxy_basic'
                        ? 'Private Galaxy Hosting'
                        : k
                    )
                    .join(', ')}
                </div>

                <strong>Billing Type:</strong>
                <div>
                  {displayedSub.stripeManaged ? 'Stripe Automatic Renewal' : 'Manual Grant (Admin)'}
                </div>

                {displayedSub.currentPeriodEnd ? (
                  <>
                    <strong>{isCanceled ? 'Access Expires:' : 'Next Renewal:'}</strong>
                    <div>
                      {formattedEndDate}{' '}
                      {daysRemaining !== null && (
                        <span
                          style={{
                            fontWeight: isExpiringSoon ? 'bold' : 'normal',
                            color: isExpiringSoon ? '#800000' : 'inherit',
                          }}
                        >
                          ({daysRemaining} day{daysRemaining === 1 ? '' : 's'} remaining)
                        </span>
                      )}
                    </div>
                  </>
                ) : (
                  <>
                    <strong>Term:</strong>
                    <div>Perpetual / No expiration date recorded</div>
                  </>
                )}
              </div>

              {/* Portal status feedback */}
              {portalMessage && (
                <div
                  style={{
                    marginTop: '12px',
                    padding: '8px',
                    background: '#f8f9fa',
                    border: '1px solid #ccc',
                    fontSize: '11px',
                  }}
                >
                  <div>{portalMessage}</div>
                  {directPortalUrl && (
                    <div style={{ marginTop: '6px' }}>
                      <a
                        href={directPortalUrl}
                        target="_blank"
                        rel="noopener noreferrer"
                        style={{ color: '#000080', fontWeight: 'bold' }}
                      >
                        Open Stripe Billing Portal ↗
                      </a>
                    </div>
                  )}
                </div>
              )}
            </div>
          ) : (
            <div>
              <div style={{ fontWeight: 'bold', fontSize: '13px', marginBottom: '6px', color: '#800000' }}>
                NO ACTIVE SUBSCRIPTION RECORD
              </div>
              <p style={{ margin: '4px 0', lineHeight: '1.4' }}>
                No active subscription was found on this account. If you just completed checkout,
                click Refresh below or visit the plan chooser to review available subscriptions.
              </p>
            </div>
          )}
          {billingError && <div role="alert" style={{ marginTop: '10px', color: '#800000' }}>{billingError}</div>}
        </div>

        {/* Action Controls */}
        <div
          style={{
            display: 'flex',
            justifyContent: 'space-between',
            alignItems: 'center',
            gap: '8px',
            flexWrap: 'wrap',
          }}
        >
          <div style={{ display: 'flex', gap: '6px', flexWrap: 'wrap' }}>
            {!isAdmin && displayedSub?.stripeManaged && (
              <Win31Button
                type="button"
                onClick={handleOpenStripePortal}
                disabled={portalLoading}
                title="Open Stripe Billing Portal to manage card, invoices, or cancellation"
              >
                {portalLoading ? 'Opening...' : 'Manage in Stripe...'}
              </Win31Button>
            )}

            {!isAdmin && (
              <Win31Button
                type="button"
                onClick={() => {
                  onClose();
                  onOpenPlanChooser();
                }}
                title="View subscription plans and bundle savings"
              >
                Change / View Plans...
              </Win31Button>
            )}

            <Win31Button
              type="button"
              onClick={handleRefresh}
              disabled={isRefreshing}
              title="Refresh subscription status from the server"
            >
              {isRefreshing ? 'Refreshing...' : 'Refresh'}
            </Win31Button>
          </div>

          <Win31Button
            type="button"
            onClick={onClose}
            style={{ minWidth: '70px', fontWeight: 'bold' }}
          >
            Close
          </Win31Button>
        </div>
      </div>
    </DialogWindow>
  );
}
