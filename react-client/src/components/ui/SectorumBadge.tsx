import React from 'react';

export interface SectorumBadgeProps extends React.HTMLAttributes<HTMLSpanElement> {
  variant?: 'default' | 'success' | 'warning' | 'danger' | 'info' | 'purple' | 'muted';
  size?: 'sm' | 'md';
  dot?: boolean;
  children: React.ReactNode;
}

export const SectorumBadge = function SectorumBadge({
  variant = 'default',
  size = 'md',
  dot = false,
  className = '',
  children,
  ...props
}: SectorumBadgeProps) {
  const variantClass = `sectorum-badge-${variant}`;
  const sizeClass = size !== 'md' ? `sectorum-badge-${size}` : '';
  const classNames = ['sectorum-badge', variantClass, sizeClass, className].filter(Boolean).join(' ');

  return (
    <span className={classNames} {...props}>
      {dot && <span className="sectorum-badge-dot" aria-hidden="true" />}
      <span>{children}</span>
    </span>
  );
};
