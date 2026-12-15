import { useState, useEffect } from 'react';
import { Win31Window } from '../Win31Window';
import { Win31Button } from '../Win31Button';
import { useSessionStore } from '../../state/useSessionStore';
import { useBillingStore } from '../../state/useBillingStore';
import { PlanChooserDialog } from './PlanChooserDialog';

export function SwarmSubscriptionDialog() {
  const [showPlans, setShowPlans] = useState(false);
  const [portalError, setPortalError] = useState('');

  const user = useSessionStore(state => state.user);
  const logout = useSessionStore(state => state.logout);
  const { openBillingPortal, billingError } = useBillingStore();

  // Load plans proactively when showing the subscription screen
  const loadBillingPlans = useBillingStore(state => state.loadBillingPlans);
  useEffect(() => {
    void loadBillingPlans();
  }, [loadBillingPlans]);

  const handleManageBilling = async () => {
    setPortalError('');
    const result = await openBillingPortal();
    if (result === 'NOSTRIPECUSTOMER') {
      setPortalError('No billing account found. Purchase a subscription first, or contact support if you believe this is an error.');
    }
  };

  if (showPlans) {
    return <PlanChooserDialog onBack={() => setShowPlans(false)} />;
  }

  return (
    <div style={{ display: 'flex', justifyContent: 'center', alignItems: 'center', height: '100vh', background: '#008080' }}>
      <Win31Window title="S.W.A.R.M. Access Required" active={true} style={{ width: '480px' }}>
        <div style={{ marginBottom: '15px' }}>
          <div style={{ fontWeight: 'bold', marginBottom: '10px', fontSize: '14px' }}>
            S.W.A.R.M. ACCESS REQUIRED
          </div>
          <div style={{ marginBottom: '10px' }}>
            {user ? `Welcome, ${user.loginID}.` : 'Welcome.'} Your Sectorum account is valid, but this
            account does not currently have access to the S.W.A.R.M. advanced command interface.
          </div>
          <div style={{ marginBottom: '10px' }}>
            Subscribe to gain access, or manage an existing subscription through the Billing portal.
          </div>
        </div>

        {(billingError || portalError) && (
          <div style={{ color: 'maroon', marginBottom: '10px', fontWeight: 'bold' }}>
            {portalError || billingError}
          </div>
        )}

        <div style={{ display: 'flex', gap: '8px', justifyContent: 'center', flexWrap: 'wrap' }}>
          <Win31Button type="button" onClick={() => setShowPlans(true)}>
            View Plans
          </Win31Button>
          <Win31Button type="button" onClick={handleManageBilling}>
            Manage Billing
          </Win31Button>
          <Win31Button type="button" onClick={logout}>
            Back to Login
          </Win31Button>
        </div>
      </Win31Window>
    </div>
  );
}
