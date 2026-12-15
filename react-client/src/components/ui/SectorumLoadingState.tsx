import React from 'react';

export interface SectorumLoadingStateProps {
  message?: string;
  hint?: string;
  size?: 'sm' | 'md' | 'lg';
  className?: string;
}

export const SectorumLoadingState = function SectorumLoadingState({
  message = 'Loading telemetry…',
  hint,
  size = 'md',
  className = '',
}: SectorumLoadingStateProps) {
  return (
    <div className={`sectorum-loading-state sectorum-loading-${size} ${className}`} role="status" aria-live="polite">
      <div className="sectorum-loading-spinner" aria-hidden="true" />
      <div className="sectorum-loading-text">
        <p className="sectorum-loading-msg">{message}</p>
        {hint && <p className="sectorum-loading-hint">{hint}</p>}
      </div>
    </div>
  );
};
