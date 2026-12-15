import React from 'react';

export interface SectorumDividerProps extends React.HTMLAttributes<HTMLDivElement> {
  label?: string;
}

export const SectorumDivider = function SectorumDivider({
  label,
  className = '',
  ...props
}: SectorumDividerProps) {
  return (
    <div className={`sectorum-divider ${className}`} {...props}>
      <span className="sectorum-divider-line" />
      {label && <small className="sectorum-divider-label">{label}</small>}
      {label && <span className="sectorum-divider-line" />}
    </div>
  );
};
