import React, { useEffect, useState } from 'react';
import { SectorumApiError, sectorumApi } from '../../api/client';
import { ProtocolCodes } from '../../api/protocolCodes';
import { useSessionStore } from '../../state/stores';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { SectorumModal } from '../../components/ui/SectorumModal';

const MAX_FEEDBACK_LENGTH = 2500;

interface PlayerFeedbackModalProps {
  isOpen: boolean;
  galaxyId: number;
  onClose: () => void;
}

export function PlayerFeedbackModal({ isOpen, galaxyId, onClose }: PlayerFeedbackModalProps) {
  const sessionGuid = useSessionStore((state) => state.sessionGuid);
  const [feedback, setFeedback] = useState('');
  const [error, setError] = useState('');
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [isSent, setIsSent] = useState(false);

  useEffect(() => {
    if (isOpen) {
      setFeedback('');
      setError('');
      setIsSent(false);
    }
  }, [isOpen]);

  const submitFeedback = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmedFeedback = feedback.trim();
    if (!trimmedFeedback || isSubmitting) return;

    setIsSubmitting(true);
    setError('');
    try {
      await sectorumApi.submitPlayerFeedback(galaxyId, trimmedFeedback, sessionGuid);
      setIsSent(true);
    } catch (submitError) {
      if (submitError instanceof SectorumApiError && submitError.code === ProtocolCodes.SESSION_EXPIRED) {
        setError('Your session expired. Please log in again before sending feedback.');
      } else {
        setError(submitError instanceof Error ? submitError.message : 'Feedback could not be sent. Please try again.');
      }
    } finally {
      setIsSubmitting(false);
    }
  };

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={onClose}
      title="SEND FEEDBACK"
      eyebrow="COMMANDER SUPPORT"
      maxWidth="620px"
      disableBackdropClose={isSubmitting}
    >
      {isSent ? (
        <div role="status" style={{ display: 'grid', gap: '1rem' }}>
          <p>Thanks for helping improve Sectorum. Your report has been sent.</p>
          <SectorumButton variant="primary" onClick={onClose}>CLOSE</SectorumButton>
        </div>
      ) : (
        <form onSubmit={submitFeedback} style={{ display: 'grid', gap: '1rem' }}>
          <p>
            Tell us what happened or what you would like to see. Your report includes your account and current game context to help us investigate.
          </p>
          <label htmlFor="player-feedback-message" className="sectorum-eyebrow">YOUR MESSAGE</label>
          <textarea
            id="player-feedback-message"
            value={feedback}
            onChange={(event) => setFeedback(event.target.value)}
            maxLength={MAX_FEEDBACK_LENGTH}
            rows={7}
            required
            autoFocus
            placeholder="Describe your feedback..."
            style={{ width: '100%', resize: 'vertical' }}
          />
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '1rem', flexWrap: 'wrap' }}>
            <span className="text-muted" aria-live="polite">{feedback.length}/{MAX_FEEDBACK_LENGTH}</span>
            {error && <span role="alert" style={{ color: 'var(--sectorum-danger)' }}>{error}</span>}
          </div>
          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '0.75rem' }}>
            <SectorumButton type="button" variant="ghost" onClick={onClose} disabled={isSubmitting}>CANCEL</SectorumButton>
            <SectorumButton type="submit" variant="primary" loading={isSubmitting} disabled={!feedback.trim()}>
              SEND FEEDBACK
            </SectorumButton>
          </div>
        </form>
      )}
    </SectorumModal>
  );
}
