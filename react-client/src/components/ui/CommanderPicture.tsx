import React, { useEffect, useState } from 'react';
import { API_BASE_URL } from '../../api/client';

export interface CommanderPictureProps {
  userId?: number;
  hasCustom?: boolean;
  revision?: number;
  size?: 'sm' | 'md' | 'lg' | 'xl' | number;
  alt?: string;
  className?: string;
  previewUrl?: string;
  shape?: 'circle' | 'square';
}

const DEFAULT_FALLBACK_AVATAR = '/assets/images/crewcaptain.png';

export const CommanderPicture: React.FC<CommanderPictureProps> = ({
  userId,
  hasCustom = false,
  revision = 0,
  size = 'md',
  alt = 'Commander Portrait',
  className = '',
  previewUrl,
  shape = 'circle',
}) => {
  const [imgError, setImgError] = useState(false);

  const sizePixels = typeof size === 'number'
    ? `${size}px`
    : {
        sm: '32px',
        md: '48px',
        lg: '64px',
        xl: '128px',
      }[size] || '48px';

  const containerStyle: React.CSSProperties = {
    width: sizePixels,
    height: sizePixels,
    minWidth: sizePixels,
    minHeight: sizePixels,
    borderRadius: shape === 'circle' ? '50%' : '6px',
    overflow: 'hidden',
    backgroundColor: 'var(--sectorum-surface-raised, #182232)',
    border: '1px solid var(--sectorum-border, rgba(140, 180, 220, 0.25))',
    display: 'flex',
    alignItems: 'center',
    justifyContent: 'center',
    flexShrink: 0,
    boxShadow: '0 2px 6px rgba(0, 0, 0, 0.4)',
    position: 'relative',
  };

  const imageSrc = previewUrl
    ? previewUrl
    : (hasCustom && userId && userId > 0 && !imgError)
      ? `${API_BASE_URL}pictures/users/${userId}/picture?rev=${revision || 0}`
      : DEFAULT_FALLBACK_AVATAR;

  useEffect(() => {
    setImgError(false);
  }, [userId, hasCustom, revision, previewUrl]);

  const isFallback = imageSrc === DEFAULT_FALLBACK_AVATAR || imgError;

  return (
    <div
      className={`sectorum-commander-picture-container ${className}`.trim()}
      style={containerStyle}
      title={alt}
      aria-label={alt}
    >
      <img
        src={imageSrc}
        alt={alt}
        className="sectorum-commander-picture-img"
        style={{
          width: '100%',
          height: '100%',
          objectFit: isFallback ? 'contain' : 'cover',
          opacity: isFallback ? 0.85 : 1,
          transform: isFallback ? 'scale(0.92)' : 'none',
          transition: 'transform 0.2s ease, opacity 0.2s ease',
        }}
        onError={() => {
          if (!imgError) {
            setImgError(true);
          }
        }}
      />
    </div>
  );
};
