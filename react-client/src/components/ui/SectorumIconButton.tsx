import React, { forwardRef } from 'react';

export interface SectorumIconButtonProps extends React.ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: 'default' | 'ghost' | 'quiet';
  size?: 'sm' | 'md' | 'lg';
  loading?: boolean;
  'aria-label': string;
  children: React.ReactNode;
}

export const SectorumIconButton = forwardRef<HTMLButtonElement, SectorumIconButtonProps>(function SectorumIconButton(
  {
    variant = 'default',
    size = 'md',
    loading = false,
    disabled = false,
    className = '',
    children,
    ...props
  },
  ref,
) {
  const variantClass = `sectorum-icon-btn-${variant}`;
  const sizeClass = size !== 'md' ? `sectorum-icon-btn-${size}` : '';
  const loadingClass = loading ? 'sectorum-icon-btn-loading' : '';
  const classNames = ['sectorum-icon-btn', variantClass, sizeClass, loadingClass, className].filter(Boolean).join(' ');

  return (
    <button ref={ref} disabled={disabled || loading} className={classNames} {...props}>
      {loading ? <span className="sectorum-btn-spinner" aria-hidden="true" /> : children}
    </button>
  );
});
