import { useEffect } from 'react';
import { Win31Window } from '../Win31Window';
import { Win31Button } from '../Win31Button';
import { useBillingStore } from '../../state/useBillingStore';
import { useSessionStore } from '../../state/useSessionStore';
import {
  formatPlanPrice,
  formatSavings,
  calculateBundleSavings,
  getPlanDescription,
  isSubscriptionActive,
} from '../../utils/formatBilling';

interface PlanChooserDialogProps {
  onBack: () => void;
}

export function PlanChooserDialog({ onBack }: PlanChooserDialogProps) {
  const {
    plans,
    isLoadingPlans,
    isConfirmingSubscription,
    checkoutInProgress,
    checkoutTimedOut,
    lastCheckoutPlanKey,
    billingError,
    loadBillingPlans,
    startCheckout,
    refreshAccess,
    openBillingPortal,
  } = useBillingStore();

  const logout = useSessionStore(state => state.logout);
  const subscriptions = useBillingStore(state => state.subscriptions);

  useEffect(() => {
    if (plans.length === 0) {
      void loadBillingPlans();
    }
  }, [plans.length, loadBillingPlans]);

  const bundleSavings = calculateBundleSavings(plans);
  const noPlans = plans.length === 0;
  const allUnavailable = plans.length > 0 && plans.every(p => !p.available);

  // ── Post-checkout: hosting-activated state ───────────────────────────
  const hostingActivated = lastCheckoutPlanKey === 'private_galaxy_basic'
    && !isConfirmingSubscription
    && !checkoutTimedOut
    && checkoutInProgress === false
    && subscriptions.some(s => s.entitlementKeys.includes('private_galaxy_basic') && isSubscriptionActive(s));

  // ── Post-checkout: confirming / timeout ──────────────────────────────
  if (isConfirmingSubscription) {
    return (
      <div style={{ display: 'flex', justifyContent: 'center', alignItems: 'center', height: '100vh', background: '#008080' }}>
        <Win31Window title="Confirming Subscription" active={true} style={{ width: '420px' }}>
          <div style={{ textAlign: 'center', padding: '20px 0' }}>
            <div style={{ fontWeight: 'bold', marginBottom: '10px' }}>CONFIRMING...</div>
            <div>Waiting for your subscription to activate. Please complete payment in the Stripe checkout window.</div>
            <div style={{ marginTop: '15px', fontStyle: 'italic' }}>This may take a few moments.</div>
          </div>
        </Win31Window>
      </div>
    );
  }

  if (checkoutTimedOut) {
    return (
      <div style={{ display: 'flex', justifyContent: 'center', alignItems: 'center', height: '100vh', background: '#008080' }}>
        <Win31Window title="Subscription Status" active={true} style={{ width: '420px' }}>
          <div style={{ textAlign: 'center', padding: '20px 0' }}>
            <div style={{ fontWeight: 'bold', marginBottom: '10px' }}>SUBSCRIPTION NOT YET CONFIRMED</div>
            <div>
              Your subscription may still be processing. If you completed the Stripe checkout,
              click Refresh Status to check again.
            </div>
            <div style={{ display: 'flex', gap: '8px', justifyContent: 'center', marginTop: '15px' }}>
              <Win31Button type="button" onClick={() => void refreshAccess()}>
                Refresh Status
              </Win31Button>
              <Win31Button type="button" onClick={onBack}>
                Back
              </Win31Button>
            </div>
          </div>
        </Win31Window>
      </div>
    );
  }

  // ── Post-checkout: hosting activated (no SWARM access) ───────────────
  if (hostingActivated) {
    const handleOpenBilling = async () => {
      await openBillingPortal();
    };

    return (
      <div style={{ display: 'flex', justifyContent: 'center', alignItems: 'center', height: '100vh', background: '#008080' }}>
        <Win31Window title="Hosting Activated" active={true} style={{ width: '460px' }}>
          <div style={{ textAlign: 'center', padding: '20px 0' }}>
            <div style={{ fontWeight: 'bold', marginBottom: '10px', fontSize: '14px' }}>
              PRIVATE GALAXY HOSTING ACTIVATED
            </div>
            <div style={{ marginBottom: '10px' }}>
              Your hosting subscription is active.
            </div>
            <div style={{ marginBottom: '15px' }}>
              This plan does not include S.W.A.R.M. access.
              To add S.W.A.R.M., use Billing to switch to the Sectorum Bundle.
            </div>
            <div style={{ display: 'flex', gap: '8px', justifyContent: 'center' }}>
              <Win31Button type="button" onClick={() => void handleOpenBilling()}>
                Open Billing
              </Win31Button>
              <Win31Button type="button" onClick={logout}>
                Back to Login
              </Win31Button>
            </div>
          </div>
        </Win31Window>
      </div>
    );
  }

  // ── Error display for ACTIVE_SUBSCRIPTION_EXISTS ─────────────────────
  if (billingError === 'ACTIVE_SUBSCRIPTION_EXISTS') {
    return (
      <div style={{ display: 'flex', justifyContent: 'center', alignItems: 'center', height: '100vh', background: '#008080' }}>
        <Win31Window title="Subscription Exists" active={true} style={{ width: '440px' }}>
          <div style={{ textAlign: 'center', padding: '20px 0' }}>
            <div style={{ fontWeight: 'bold', marginBottom: '10px' }}>ACTIVE SUBSCRIPTION EXISTS</div>
            <div style={{ marginBottom: '15px' }}>
              You already have an active Sectorum subscription.
              Use Billing to manage or change your plan.
            </div>
            <div style={{ display: 'flex', gap: '8px', justifyContent: 'center' }}>
              <Win31Button type="button" onClick={() => void openBillingPortal()}>
                Open Billing Portal
              </Win31Button>
              <Win31Button type="button" onClick={onBack}>
                Cancel
              </Win31Button>
            </div>
          </div>
        </Win31Window>
      </div>
    );
  }

  // ── Plan Chooser ─────────────────────────────────────────────────────
  return (
    <div style={{ display: 'flex', justifyContent: 'center', alignItems: 'center', height: '100vh', background: '#008080' }}>
      <Win31Window title="S.W.A.R.M. - Subscription Plans" active={true} style={{ width: '640px', maxHeight: '90vh', overflow: 'auto' }}>

        {isLoadingPlans && (
          <div style={{ textAlign: 'center', padding: '20px' }}>Loading subscription plans...</div>
        )}

        {!isLoadingPlans && (noPlans || allUnavailable) && (
          <div style={{ textAlign: 'center', padding: '20px' }}>
            Subscription plans are temporarily unavailable. Please try again later.
          </div>
        )}

        {billingError && billingError !== 'ACTIVE_SUBSCRIPTION_EXISTS' && (
          <div style={{ color: 'maroon', marginBottom: '10px', fontWeight: 'bold', textAlign: 'center' }}>
            {billingError}
          </div>
        )}

        {!isLoadingPlans && !allUnavailable && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '12px' }}>
            {plans.map(plan => {
              const isBundle = plan.planKey === 'sectorum_bundle';
              const isHosting = plan.planKey === 'private_galaxy_basic';
              const isSwarm = plan.planKey === 'swarm_access';
              const description = getPlanDescription(plan.planKey);

              return (
                <div
                  key={plan.planKey}
                  style={{
                    border: '2px solid #000',
                    padding: '12px',
                    background: isBundle ? '#ffffcc' : '#ffffff',
                    position: 'relative',
                  }}
                >
                  <div style={{ fontWeight: 'bold', fontSize: '13px', marginBottom: '4px' }}>
                    {plan.displayName.toUpperCase()}
                  </div>

                  {plan.available && (
                    <div style={{ fontWeight: 'bold', marginBottom: '8px' }}>
                      {formatPlanPrice(plan.amount, plan.currency, plan.interval).toUpperCase()}
                    </div>
                  )}

                  {description && (
                    <div style={{ marginBottom: '8px', fontSize: '12px' }}>{description}</div>
                  )}

                  {(isHosting || isSwarm) && plan.available && (
                    <div style={{ color: 'maroon', fontWeight: 'bold', marginBottom: '8px', fontSize: '12px' }}>
                      {isHosting
                        ? '⚠ DOES NOT INCLUDE S.W.A.R.M. ACCESS'
                        : '⚠ DOES NOT INCLUDE PRIVATE GALAXY HOSTING'}
                    </div>
                  )}

                  {isBundle && bundleSavings > 0 && plan.available && (
                    <div style={{ marginBottom: '8px' }}>
                      <span style={{ fontWeight: 'bold', color: '#006600' }}>★ BEST VALUE</span>
                      {' '}
                      <span style={{ fontWeight: 'bold' }}>
                        {formatSavings(bundleSavings, plan.currency, plan.interval)}
                      </span>
                    </div>
                  )}

                  {!plan.available ? (
                    <Win31Button type="button" disabled style={{ opacity: 0.5 }}>
                      Currently Unavailable
                    </Win31Button>
                  ) : (
                    <Win31Button
                      type="button"
                      disabled={checkoutInProgress}
                      onClick={() => void startCheckout(plan.planKey)}
                    >
                      {isHosting ? 'Choose Hosting' : isBundle ? 'Choose Bundle' : 'Choose S.W.A.R.M.'}
                    </Win31Button>
                  )}
                </div>
              );
            })}
          </div>
        )}

        <div style={{ display: 'flex', gap: '8px', justifyContent: 'center', marginTop: '12px' }}>
          <Win31Button type="button" onClick={onBack} disabled={checkoutInProgress}>
            Back
          </Win31Button>
        </div>
      </Win31Window>
    </div>
  );
}
