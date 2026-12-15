import { useState } from 'react';
import { useHostingStore } from '../../stores/useHostingStore';
import { useGalaxyStore } from '../../state/stores';
import { SectorumModal } from '../ui/SectorumModal';
import { SectorumButton } from '../ui/SectorumButton';
import type { HostedGalaxyStatus } from '../../models/billing';

/**
 * Dashboard modal for managing an existing private hosted galaxy.
 *
 * Matches Flutter's PrivateGalaxyDashboardWidget:
 *  - Displays galaxy name and status with colour coding
 *  - CHANGE PASSWORD with inline edit form
 *  - DELETE with confirmation prompt
 *  - CLOSE
 */
export function PrivateGalaxyDashboardModal({
  isOpen,
  onClose,
  statusData,
}: {
  isOpen: boolean;
  onClose: () => void;
  statusData: HostedGalaxyStatus;
}) {
  const [confirmingDelete, setConfirmingDelete] = useState(false);
  const [deleting, setDeleting] = useState(false);
  const [editingPassword, setEditingPassword] = useState(false);
  const [changingPassword, setChangingPassword] = useState(false);
  const [password, setPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [feedback, setFeedback] = useState('');

  const updatePassword = useHostingStore((s) => s.updatePassword);
  const deleteHostedGalaxy = useHostingStore((s) => s.deleteHostedGalaxy);
  const loadHostingStatus = useHostingStore((s) => s.loadHostingStatus);
  const loadGalaxies = useGalaxyStore((s) => s.load);
  const error = useHostingStore((s) => s.error);

  const { galaxyName, privateHostedStatus: status, lockedForBilling: locked } = statusData;
  const disabled = status === 'building' || deleting || changingPassword;

  // Status display
  let displayStatus = status.toUpperCase();
  let statusVariant: 'success' | 'warning' | 'danger' = 'success';
  if (status === 'building') {
    displayStatus = 'GENERATING (BIG BANG)';
    statusVariant = 'warning';
  } else if (status === 'build_failed') {
    displayStatus = 'BUILD FAILED';
    statusVariant = 'danger';
  } else if (locked) {
    displayStatus = 'LOCKED (BILLING)';
    statusVariant = 'danger';
  }

  // ── Password change ──
  function handleBeginPasswordEdit() {
    setPassword('');
    setConfirmPassword('');
    setFeedback('');
    setEditingPassword(true);
  }

  function handleCancelPasswordEdit() {
    setPassword('');
    setConfirmPassword('');
    setFeedback('');
    setEditingPassword(false);
  }

  async function handleSubmitPassword() {
    const pw = password.trim();
    if (!pw) {
      setFeedback('Password is required.');
      return;
    }
    if (pw !== confirmPassword.trim()) {
      setFeedback('Passwords do not match.');
      return;
    }
    setFeedback('');
    setChangingPassword(true);
    const ok = await updatePassword(statusData.galaxyID, pw);
    setChangingPassword(false);
    if (ok) {
      setPassword('');
      setConfirmPassword('');
      setEditingPassword(false);
      setFeedback('Galaxy password changed.');
    } else {
      setFeedback('Unable to change password. Please try again.');
    }
  }

  // ── Delete ──
  async function handleDelete() {
    setDeleting(true);
    const ok = await deleteHostedGalaxy(statusData.galaxyID);
    setDeleting(false);
    if (ok) {
      void loadHostingStatus();
      void loadGalaxies();
      onClose();
    }
  }

  function handleClose() {
    setConfirmingDelete(false);
    setEditingPassword(false);
    setPassword('');
    setConfirmPassword('');
    setFeedback('');
    onClose();
  }

  // ── Build the action buttons ──
  let actions: React.ReactNode;

  if (confirmingDelete) {
    actions = (
      <div className="private-galaxy-dashboard-actions">
        <p className="private-galaxy-dashboard-confirm-text">DELETE THIS GALAXY?</p>
        <div className="private-galaxy-dashboard-btn-row">
          <SectorumButton variant="danger" onClick={() => void handleDelete()} loading={deleting} disabled={deleting}>
            YES
          </SectorumButton>
          <SectorumButton variant="ghost" onClick={() => setConfirmingDelete(false)} disabled={deleting}>
            NO
          </SectorumButton>
        </div>
      </div>
    );
  } else if (editingPassword) {
    actions = (
      <div className="private-galaxy-dashboard-actions">
        <label className="private-galaxy-label" htmlFor="pgd-password">NEW PASSWORD</label>
        <div className="login-input-wrap">
          <input
            id="pgd-password"
            type="password"
            maxLength={40}
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            placeholder="New password"
            style={{ paddingLeft: '13px' }}
          />
        </div>
        <label className="private-galaxy-label" htmlFor="pgd-confirm">CONFIRM PASSWORD</label>
        <div className="login-input-wrap">
          <input
            id="pgd-confirm"
            type="password"
            maxLength={40}
            value={confirmPassword}
            onChange={(e) => setConfirmPassword(e.target.value)}
            placeholder="Confirm password"
            style={{ paddingLeft: '13px' }}
          />
        </div>
        <div className="private-galaxy-dashboard-btn-row">
          <SectorumButton
            variant="primary"
            onClick={() => void handleSubmitPassword()}
            loading={changingPassword}
            disabled={changingPassword}
          >
            {changingPassword ? 'CHANGING…' : 'SAVE PASSWORD'}
          </SectorumButton>
          <SectorumButton variant="ghost" onClick={handleCancelPasswordEdit} disabled={changingPassword}>
            CANCEL
          </SectorumButton>
        </div>
      </div>
    );
  } else {
    actions = (
      <div className="private-galaxy-dashboard-actions">
        <div className="private-galaxy-dashboard-btn-row">
          <SectorumButton
            variant="quiet"
            onClick={handleBeginPasswordEdit}
            disabled={disabled}
          >
            CHANGE PASSWORD
          </SectorumButton>
          <SectorumButton
            variant="danger"
            onClick={() => setConfirmingDelete(true)}
            disabled={disabled}
          >
            {deleting ? 'DELETING…' : 'DELETE'}
          </SectorumButton>
          <SectorumButton variant="ghost" onClick={handleClose} disabled={disabled}>
            CLOSE
          </SectorumButton>
        </div>
      </div>
    );
  }

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={handleClose}
      title="YOUR PRIVATE GALAXY"
      eyebrow="HOSTED GALAXY DASHBOARD"
      maxWidth="520px"
    >
      <div className="private-galaxy-dashboard">
        <div className="private-galaxy-dashboard-info">
          <div className="private-galaxy-dashboard-row">
            <span className="private-galaxy-dashboard-label">NAME</span>
            <strong className="private-galaxy-dashboard-value">{galaxyName}</strong>
          </div>
          <div className="private-galaxy-dashboard-row">
            <span className="private-galaxy-dashboard-label">STATUS</span>
            <strong className={`private-galaxy-dashboard-value private-galaxy-status-${statusVariant}`}>
              {displayStatus}
            </strong>
          </div>
        </div>

        {(feedback || error) && (
          <p className={`private-hosting-feedback ${feedback.includes('changed') ? 'success' : ''}`} role="status">
            {feedback || error}
          </p>
        )}

        {actions}
      </div>
    </SectorumModal>
  );
}
