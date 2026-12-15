import { useCallback, useEffect, useRef, useState } from 'react';
import { useHostingStore, GENERATION_CLOSE_THRESHOLD } from '../../stores/useHostingStore';
import { SectorumModal } from '../ui/SectorumModal';
import { SectorumButton } from '../ui/SectorumButton';

const PRESETS = ['Casual Friends', 'PvE Friendly', 'Classic PvP'] as const;

const PRESET_DESCRIPTIONS: Record<string, string> = {
  'Casual Friends': '500 Sectors, 200 Ports, 1,000 Turns/day, standard PvE threats, no PvP.',
  'PvE Friendly': '1,000 Sectors, 400 Ports, 2,000 Turns/day, extreme PvE threats, no PvP.',
  'Classic PvP': '1,000 Sectors, 400 Ports, 2,000 Turns/day, PvP enabled, PvE threats off.',
};

/**
 * Modal for creating a new private hosted galaxy.
 *
 * Matches Flutter's PrivateGalaxyCreateWidget:
 *  - Form: galaxy name, optional password with confirmation, preset selector
 *  - Big Bang state: spinner + status message, closeable after 3 min
 *  - Generation lifetime is NOT tied to this component
 */
export function PrivateGalaxyCreateModal({
  isOpen,
  onClose,
  onSuccess,
}: {
  isOpen: boolean;
  onClose: () => void;
  onSuccess: () => void;
}) {
  const [galaxyName, setGalaxyName] = useState('');
  const [password, setPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [preset, setPreset] = useState<string>(PRESETS[0]);
  const [validationError, setValidationError] = useState('');

  const isCreatingGalaxy = useHostingStore((s) => s.isCreatingGalaxy);
  const generationStatus = useHostingStore((s) => s.generationStatus);
  const generationTicks = useHostingStore((s) => s.generationTicks);
  const createPrivateGalaxy = useHostingStore((s) => s.createPrivateGalaxy);
  const clearGenerationState = useHostingStore((s) => s.clearGenerationState);
  const error = useHostingStore((s) => s.error);
  const completionHandled = useRef(false);

  const isGenerating = isCreatingGalaxy || generationStatus === 'building';
  const isComplete = generationStatus === 'active';
  const isFailed = generationStatus === 'build_failed';
  const isTimedOut = generationStatus === 'timed_out';

  const resetForm = useCallback(() => {
    setGalaxyName('');
    setPassword('');
    setConfirmPassword('');
    setPreset(PRESETS[0]);
    setValidationError('');
  }, []);

  // Trigger success when generation completes, even if the modal was closed
  // while the server was still building. Keep this side effect in an effect so
  // StrictMode cannot invoke the callback from render twice.
  useEffect(() => {
    if (!isComplete) {
      completionHandled.current = false;
      return;
    }
    if (completionHandled.current) return;

    completionHandled.current = true;
    resetForm();
    clearGenerationState();
    onSuccess();
  }, [clearGenerationState, isComplete, isOpen, onSuccess, resetForm]);

  function handleClose() {
    resetForm();
    onClose();
  }

  async function handleCreate() {
    const name = galaxyName.trim();
    if (!name) {
      setValidationError('Galaxy name is required.');
      return;
    }
    if (password && password !== confirmPassword) {
      setValidationError('Passwords do not match.');
      return;
    }
    setValidationError('');
    await createPrivateGalaxy(name, password, preset);
  }

  // ── Big Bang generation state ──
  if (isGenerating || isFailed || isTimedOut) {
    const canClose = generationTicks > GENERATION_CLOSE_THRESHOLD || isFailed || isTimedOut;

    let statusMessage = 'GENERATING GALAXY… PLEASE WAIT.';
    if (isFailed) {
      statusMessage = 'THERE WAS AN ERROR GENERATING YOUR GALAXY. PLEASE CONTACT SUPPORT.';
    } else if (isTimedOut) {
      statusMessage = 'GENERATION TIMED OUT. CHECK BACK LATER OR CONTACT SUPPORT.';
    } else if (generationTicks > GENERATION_CLOSE_THRESHOLD) {
      statusMessage = 'GALAXY GENERATION IS STILL RUNNING.\nYOU CAN LEAVE THIS SCREEN AND COME BACK LATER.';
    }

    return (
      <SectorumModal
        isOpen={isOpen}
        onClose={canClose ? handleClose : () => {}}
        title="BIG BANG IN PROGRESS"
        eyebrow="GALAXY GENERATION"
        disableBackdropClose={!canClose}
        maxWidth="520px"
      >
        <div className="private-galaxy-create-generation">
          {!isFailed && !isTimedOut && (
            <span className="sectorum-btn-spinner private-hosting-spinner-lg" aria-hidden="true" />
          )}
          <p className="private-galaxy-create-status">{statusMessage}</p>
          {error && <p className="private-hosting-error" role="alert">{error}</p>}
          {canClose && (
            <SectorumButton variant="quiet" onClick={handleClose}>
              CLOSE
            </SectorumButton>
          )}
        </div>
      </SectorumModal>
    );
  }

  // ── Create form ──
  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={handleClose}
      title="CREATE PRIVATE GALAXY"
      eyebrow="PRIVATE HOSTING"
      maxWidth="520px"
    >
      <div className="private-galaxy-create-form">
        {(validationError || error) && (
          <p className="private-hosting-error" role="alert">{validationError || error}</p>
        )}

        <label className="private-galaxy-label" htmlFor="pgc-name">GALAXY NAME</label>
        <div className="login-input-wrap">
          <input
            id="pgc-name"
            type="text"
            maxLength={40}
            value={galaxyName}
            onChange={(e) => setGalaxyName(e.target.value)}
            placeholder="Enter galaxy name"
            style={{ paddingLeft: '13px' }}
            required
          />
        </div>

        <label className="private-galaxy-label" htmlFor="pgc-password">PASSWORD (OPTIONAL)</label>
        <div className="login-input-wrap">
          <input
            id="pgc-password"
            type="password"
            maxLength={40}
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            placeholder="Enter galaxy password"
            style={{ paddingLeft: '13px' }}
          />
        </div>

        {password && (
          <>
            <label className="private-galaxy-label" htmlFor="pgc-confirm">CONFIRM PASSWORD</label>
            <div className="login-input-wrap">
              <input
                id="pgc-confirm"
                type="password"
                maxLength={40}
                value={confirmPassword}
                onChange={(e) => setConfirmPassword(e.target.value)}
                placeholder="Confirm password"
                style={{ paddingLeft: '13px' }}
              />
            </div>
          </>
        )}

        <label className="private-galaxy-label" htmlFor="pgc-preset">PRESET</label>
        <div className="login-input-wrap">
          <select
            id="pgc-preset"
            value={preset}
            onChange={(e) => setPreset(e.target.value)}
            className="private-galaxy-select"
          >
            {PRESETS.map((p) => (
              <option key={p} value={p}>{p}</option>
            ))}
          </select>
        </div>
        <p className="private-galaxy-preset-desc">{PRESET_DESCRIPTIONS[preset] ?? ''}</p>

        <div className="sectorum-modal-actions">
          <SectorumButton variant="ghost" onClick={handleClose}>
            CANCEL
          </SectorumButton>
          <SectorumButton variant="primary" onClick={() => void handleCreate()}>
            CREATE
          </SectorumButton>
        </div>
      </div>
    </SectorumModal>
  );
}
