import React from 'react';

export interface SectorumProgressProps extends React.HTMLAttributes<HTMLDivElement> {
  value: number; // 0 to 100 or current
  max?: number;
  label?: string;
  valueDisplay?: React.ReactNode;
  variant?: 'primary' | 'success' | 'amber' | 'danger' | 'purple' | 'warning';
  size?: 'sm' | 'md' | 'lg';
}

export const SectorumProgress = function SectorumProgress({
  value,
  max = 100,
  label,
  valueDisplay,
  variant = 'primary',
  size = 'md',
  className = '',
  ...props
}: SectorumProgressProps) {
  const percentage = Math.min(100, Math.max(0, Math.round((value / max) * 100)));
  const variantClass = `sectorum-progress-${variant}`;
  const sizeClass = `sectorum-progress-${size}`;

  return (
    <div className={`sectorum-progress-wrapper ${className}`} {...props}>
      {(label || valueDisplay) && (
        <div className="sectorum-progress-header">
          {label && <span className="sectorum-progress-label">{label}</span>}
          {valueDisplay && <span className="sectorum-progress-val">{valueDisplay}</span>}
        </div>
      )}
      <div
        className={`sectorum-progress-bar ${variantClass} ${sizeClass}`}
        role="progressbar"
        aria-valuenow={value}
        aria-valuemin={0}
        aria-valuemax={max}
      >
        <span className="sectorum-progress-fill" style={{ width: `${percentage}%` }} />
      </div>
    </div>
  );
};
