import React, { forwardRef } from 'react';

export interface SectorumButtonProps extends React.ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: 'primary' | 'quiet' | 'secondary' | 'danger' | 'ghost' | 'warning';
  size?: 'sm' | 'md' | 'lg';
  loading?: boolean;
  icon?: React.ReactNode;
  trailingIcon?: React.ReactNode;
  children?: React.ReactNode;
}

export const SectorumButton = forwardRef<HTMLButtonElement, SectorumButtonProps>(function SectorumButton(
  {
    variant = 'primary',
    size = 'md',
    loading = false,
    disabled = false,
    icon,
    trailingIcon,
    className = '',
    children,
    ...props
  },
  ref,
) {
  const variantClass = `sectorum-btn-${variant}`;
  const sizeClass = size !== 'md' ? `sectorum-btn-${size}` : '';
  const loadingClass = loading ? 'sectorum-btn-loading' : '';
  const classNames = ['sectorum-btn', variantClass, sizeClass, loadingClass, className].filter(Boolean).join(' ');

  return (
    <button ref={ref} disabled={disabled || loading} className={classNames} {...props}>
      {loading ? (
        <span className="sectorum-btn-spinner" aria-hidden="true" />
      ) : icon ? (
        <span className="sectorum-btn-icon" aria-hidden="true">{icon}</span>
      ) : null}
      <span className="sectorum-btn-text">{children}</span>
      {!loading && trailingIcon && (
        <span className="sectorum-btn-trailing-icon" aria-hidden="true">{trailingIcon}</span>
      )}
    </button>
  );
});
