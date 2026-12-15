import React, { forwardRef } from 'react';

export interface SectorumCardProps extends React.HTMLAttributes<HTMLDivElement> {
  variant?: 'default' | 'interactive' | 'active' | 'warning' | 'danger';
  children?: React.ReactNode;
}

export const SectorumCard = forwardRef<HTMLDivElement, SectorumCardProps>(function SectorumCard(
  { variant = 'default', className = '', children, ...props },
  ref,
) {
  const variantClass = variant !== 'default' ? `sectorum-card-${variant}` : '';
  const classNames = ['sectorum-card', variantClass, className].filter(Boolean).join(' ');

  return (
    <div ref={ref} className={classNames} {...props}>
      {children}
    </div>
  );
});
