import React from 'react';

export interface SectorumSectionHeaderProps extends Omit<React.HTMLAttributes<HTMLDivElement>, 'title'> {
  eyebrow?: string;
  title: React.ReactNode;
  actions?: React.ReactNode;
  dot?: boolean;
  dotColor?: 'primary' | 'amber' | 'success' | 'danger' | 'info' | 'purple';
  count?: React.ReactNode;
}

export const SectorumSectionHeader = function SectorumSectionHeader({
  eyebrow,
  title,
  actions,
  dot = false,
  dotColor = 'primary',
  count,
  className = '',
  ...props
}: SectorumSectionHeaderProps) {
  return (
    <div className={`sectorum-section-header ${className}`} {...props}>
      <div className="sectorum-section-header-title-wrap">
        {eyebrow && <span className="sectorum-eyebrow">{eyebrow}</span>}
        <div className="sectorum-section-heading-row">
          {dot && <span className={`sectorum-dot sectorum-dot-${dotColor}`} aria-hidden="true" />}
          {typeof title === 'string' ? <h2>{title}</h2> : title}
          {count !== undefined && <span className="sectorum-count-badge">{count}</span>}
        </div>
      </div>
      {actions && <div className="sectorum-section-header-actions">{actions}</div>}
    </div>
  );
};
