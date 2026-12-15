import React from 'react';
import { SectorumButton } from './SectorumButton';

export interface SectorumErrorStateProps {
  title?: string;
  error: string;
  onRetry?: () => void;
  className?: string;
}

export const SectorumErrorState = function SectorumErrorState({
  title = 'Command / Telemetry Error',
  error,
  onRetry,
  className = '',
}: SectorumErrorStateProps) {
  return (
    <div className={`sectorum-error-state ${className}`} role="alert">
      <div className="sectorum-error-icon" aria-hidden="true">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
          <circle cx="12" cy="12" r="10" />
          <line x1="12" y1="8" x2="12" y2="12" />
          <line x1="12" y1="16" x2="12.01" y2="16" />
        </svg>
      </div>
      <div className="sectorum-error-body">
        <h4 className="sectorum-error-title">{title}</h4>
        <p className="sectorum-error-message">{error}</p>
      </div>
      {onRetry && (
        <SectorumButton variant="quiet" size="sm" onClick={onRetry}>
          Retry
        </SectorumButton>
      )}
    </div>
  );
};
