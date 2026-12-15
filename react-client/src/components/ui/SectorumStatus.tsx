import React from 'react';

export interface SectorumStatusProps extends React.HTMLAttributes<HTMLDivElement> {
  label: string;
  value: string;
  icon?: React.ReactNode;
  variant?: 'default' | 'success' | 'warning' | 'danger' | 'info';
}

export const SectorumStatus = function SectorumStatus({
  label,
  value,
  icon,
  variant = 'default',
  className = '',
  ...props
}: SectorumStatusProps) {
  const variantClass = variant !== 'default' ? `sectorum-status-${variant}` : '';
  const classNames = ['sectorum-status-item', variantClass, className].filter(Boolean).join(' ');

  return (
    <div className={classNames} {...props}>
      {icon && <span className="sectorum-status-icon" aria-hidden="true">{icon}</span>}
      <span className="sectorum-status-content">
        <small className="sectorum-status-label">{label}</small>
        <strong className="sectorum-status-value">{value}</strong>
      </span>
    </div>
  );
};
