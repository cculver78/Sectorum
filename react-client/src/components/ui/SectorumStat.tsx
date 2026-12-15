import React from 'react';

export interface SectorumStatProps extends React.HTMLAttributes<HTMLDivElement> {
  label: string;
  value: React.ReactNode;
  hint?: string;
  icon?: React.ReactNode;
  variant?: 'default' | 'highlight' | 'warning' | 'danger' | 'success';
}

export const SectorumStat = function SectorumStat({
  label,
  value,
  hint,
  icon,
  variant = 'default',
  className = '',
  ...props
}: SectorumStatProps) {
  const variantClass = variant !== 'default' ? `sectorum-stat-${variant}` : '';
  const classNames = ['sectorum-stat', variantClass, className].filter(Boolean).join(' ');

  return (
    <div className={classNames} {...props}>
      <div className="sectorum-stat-header">
        {icon && <span className="sectorum-stat-icon" aria-hidden="true">{icon}</span>}
        <span className="sectorum-stat-label">{label}</span>
      </div>
      <strong className="sectorum-stat-value">{value}</strong>
      {hint && <span className="sectorum-stat-hint">{hint}</span>}
    </div>
  );
};
