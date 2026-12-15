import React from 'react';

export interface SectorEntityIconProps {
  title: string;
  subtitle: string;
  extra?: React.ReactNode;
  imageUrl: string;
  onClick?: () => void;
  badge?: React.ReactNode;
  overlay?: React.ReactNode;
  statusIndicators?: React.ReactNode;
  variant?: 'explored' | 'unexplored' | 'wormhole';
}

export function SectorEntityIcon({
  title,
  subtitle,
  extra,
  imageUrl,
  onClick,
  badge,
  overlay,
  statusIndicators,
  variant
}: SectorEntityIconProps) {
  const variantClass = variant ? `sectorum-entity-icon-img-${variant}` : '';
  
  return (
    <div className="sectorum-entity-icon-item">
      <button className="sectorum-entity-icon-btn" onClick={onClick} type="button">
        {title && <div className="sectorum-entity-icon-title">{title}</div>}
        <div className="sectorum-entity-icon-image-wrapper">
          <img src={imageUrl} alt={title || 'Entity icon'} className={`sectorum-entity-icon-img ${variantClass}`} />
          {badge && <div className="sectorum-entity-icon-badge">{badge}</div>}
        </div>
        {statusIndicators && <div className="sectorum-entity-icon-status">{statusIndicators}</div>}
        <div className="sectorum-entity-icon-subtitle">{subtitle}</div>
        {extra && <div className="sectorum-entity-icon-extra">{extra}</div>}
      </button>
      {overlay}
    </div>
  );
}
