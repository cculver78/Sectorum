import React from 'react';
import { API_BASE_URL } from '../../../api/client';

export interface CorporationLogoProps {
  galaxyId: number;
  corporationId: number;
  hasCustomLogo: boolean;
  customLogoRevision: number;
  size?: 'sm' | 'md' | 'lg' | 'xl';
  className?: string;
}

export const CorporationLogo: React.FC<CorporationLogoProps> = ({
  galaxyId,
  corporationId,
  hasCustomLogo,
  customLogoRevision,
  size = 'md',
  className = '',
}) => {
  const sizeMap = {
    sm: '32px',
    md: '64px',
    lg: '128px',
    xl: '256px'
  };

  const containerStyle: React.CSSProperties = {
    width: sizeMap[size],
    height: sizeMap[size],
    flexShrink: 0,
    borderRadius: '4px',
    overflow: 'hidden',
    backgroundColor: 'var(--sectorum-surface)',
    border: '1px solid var(--sectorum-border)',
    display: 'flex',
    alignItems: 'center',
    justifyContent: 'center',
    color: 'var(--sectorum-text-muted)',
    fontSize: size === 'sm' ? '0.8rem' : '2rem',
  };

  const sizeClass = `sectorum-corp-logo-${size}`;
  const containerClasses = `sectorum-corp-logo-container ${sizeClass} ${className}`.trim();

  if (hasCustomLogo && galaxyId > 0 && corporationId > 0) {
    const src = `${API_BASE_URL}logos/galaxies/${galaxyId}/corporations/${corporationId}/logo?rev=${customLogoRevision}`;
    return (
      <div className={containerClasses} style={containerStyle}>
        <img
          src={src}
          alt="Corporation Logo"
          className="sectorum-corp-logo-img"
          style={{ width: '100%', height: '100%', objectFit: 'cover' }}
          onError={(e) => {
            if (e.currentTarget.src.includes('managecorporation.png')) return;
            e.currentTarget.src = '/assets/images/managecorporation.png';
            e.currentTarget.style.objectFit = 'contain';
            e.currentTarget.style.width = '80%';
            e.currentTarget.style.height = '80%';
            e.currentTarget.style.opacity = '0.5';
          }}
        />
      </div>
    );
  }

  // Fallback styling for no custom logo
  return (
    <div className={`${containerClasses} sectorum-corp-logo-fallback`} style={containerStyle} aria-label="Default Corporation Logo">
      <img
        src="/assets/images/managecorporation.png"
        alt="Default Corporation Logo"
        style={{ width: '80%', height: '80%', objectFit: 'contain', opacity: 0.5 }}
      />
    </div>
  );
};
