import React from 'react';
import { SectorumButton } from './SectorumButton';

export interface SectorumEmptyStateProps {
  icon?: React.ReactNode;
  title: string;
  description?: string;
  actionLabel?: string;
  onAction?: () => void;
  className?: string;
}

export const SectorumEmptyState = function SectorumEmptyState({
  icon,
  title,
  description,
  actionLabel,
  onAction,
  className = '',
}: SectorumEmptyStateProps) {
  return (
    <div className={`sectorum-empty-state ${className}`}>
      {icon && <div className="sectorum-empty-icon" aria-hidden="true">{icon}</div>}
      <h3 className="sectorum-empty-title">{title}</h3>
      {description && <p className="sectorum-empty-desc">{description}</p>}
      {actionLabel && onAction && (
        <SectorumButton variant="primary" size="sm" onClick={onAction}>
          {actionLabel}
        </SectorumButton>
      )}
    </div>
  );
};
