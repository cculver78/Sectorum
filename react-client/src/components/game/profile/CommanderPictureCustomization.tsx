import React, { useEffect, useState, useRef } from 'react';
import { usePlayerPictureStore } from '../../../state/usePlayerPictureStore';
import { useSessionStore, usePlayerStore } from '../../../state/stores';
import { sectorumApi } from '../../../api/client';
import { SectorumPanel } from '../../ui/SectorumPanel';
import { SectorumSectionHeader } from '../../ui/SectorumSectionHeader';
import { SectorumBadge } from '../../ui/SectorumBadge';
import { SectorumButton } from '../../ui/SectorumButton';
import { CommanderPicture } from '../../ui/CommanderPicture';

export const CommanderPictureCustomization: React.FC = () => {
  const { player } = usePlayerStore();
  const { sessionGuid } = useSessionStore();
  const {
    status,
    loading,
    error,
    uploading,
    uploadError,
    canceling,
    loadStatus,
    uploadPicture,
    cancelPending,
  } = usePlayerPictureStore();

  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [localPreviewUrl, setLocalPreviewUrl] = useState<string | null>(null);
  const [clientValidationMsg, setClientValidationMsg] = useState<string | null>(null);
  const [purchasing, setPurchasing] = useState(false);
  const [purchaseError, setPurchaseError] = useState<string | null>(null);
  const [pendingPreviewUrl, setPendingPreviewUrl] = useState<string | null>(null);
  const [pendingPreviewError, setPendingPreviewError] = useState<string | null>(null);
  const fileInputRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    void loadStatus();
  }, [loadStatus]);

  useEffect(() => {
    return () => {
      if (localPreviewUrl) {
        URL.revokeObjectURL(localPreviewUrl);
      }
    };
  }, [localPreviewUrl]);

  const pendingPicId = status?.pendingPictureId;
  useEffect(() => {
    if (!pendingPicId || !sessionGuid) {
      setPendingPreviewUrl(null);
      setPendingPreviewError(null);
      return;
    }

    let disposed = false;
    let objectUrl: string | null = null;
    setPendingPreviewUrl(null);
    setPendingPreviewError(null);
    sectorumApi.picture.getPrivatePictureBlob(pendingPicId, sessionGuid)
      .then((blob) => {
        objectUrl = URL.createObjectURL(blob);
        if (disposed) {
          URL.revokeObjectURL(objectUrl);
        } else {
          setPendingPreviewUrl(objectUrl);
        }
      })
      .catch((err: unknown) => {
        if (!disposed) {
          setPendingPreviewError(err instanceof Error ? err.message : 'Unable to load the private picture preview.');
        }
      });

    return () => {
      disposed = true;
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [pendingPicId, sessionGuid]);

  if (!player) return null;

  const hasAccess = Boolean(status?.hasAccess);
  const approvedPicId = status?.approvedPictureId;
  const isPending = Boolean(pendingPicId && status?.pendingModerationStatus === 'Pending');
  const isHidden = status?.approvedModerationStatus === 'Hidden';
  const isApproved = Boolean(approvedPicId && status?.approvedModerationStatus === 'Approved');

  const handleFileSelect = (file: File) => {
    setClientValidationMsg(null);
    if (!['image/png', 'image/jpeg', 'image/webp'].includes(file.type.toLowerCase())) {
      setClientValidationMsg('Please select a valid image file (PNG, JPEG, or WebP).');
      return;
    }

    if (file.size > 2 * 1024 * 1024) {
      setClientValidationMsg('Image file size must be less than 2MB.');
      return;
    }

    if (localPreviewUrl) {
      URL.revokeObjectURL(localPreviewUrl);
    }

    setSelectedFile(file);
    setLocalPreviewUrl(URL.createObjectURL(file));
  };

  const handleDrop = (e: React.DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    if (!hasAccess || uploading) return;
    const file = e.dataTransfer.files?.[0];
    if (file) {
      handleFileSelect(file);
    }
  };

  const handleUploadSubmit = async () => {
    if (!selectedFile) return;
    const res = await uploadPicture(selectedFile);
    if (res.success) {
      setSelectedFile(null);
      if (localPreviewUrl) {
        URL.revokeObjectURL(localPreviewUrl);
        setLocalPreviewUrl(null);
      }
    }
  };

  const handleUnlockPurchase = async () => {
    if (!sessionGuid || purchasing) return;
    setPurchasing(true);
    setPurchaseError(null);
    try {
      const checkoutUrl = await sectorumApi.billing.startCheckout('custom_player_picture', sessionGuid);
      if (checkoutUrl && checkoutUrl.startsWith('https://')) {
        window.location.href = checkoutUrl;
      } else {
        setPurchaseError(checkoutUrl || 'Checkout initialization failed.');
      }
    } catch (err: any) {
      setPurchaseError(err?.message || 'Checkout failed.');
    } finally {
      setPurchasing(false);
    }
  };

  const handleCancelPending = async () => {
    if (!confirm('Are you sure you want to cancel your pending picture submission?')) return;
    await cancelPending();
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '1.5rem' }}>
      {/* 1. Entitlement Banner */}
      <SectorumPanel corners style={{ padding: '1.5rem' }}>
        <SectorumSectionHeader
          eyebrow="ACCOUNT COSMETICS"
          title="Custom Commander Picture"
          dot
        />

        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: '1rem', marginTop: '1rem' }}>
          <div>
            <div style={{ display: 'flex', alignItems: 'center', gap: '0.75rem', marginBottom: '0.5rem' }}>
              <span style={{ fontSize: '0.9rem', color: 'var(--sectorum-text-muted)' }}>ENTITLEMENT STATUS:</span>
              {hasAccess ? (
                <SectorumBadge variant="success" size="md">
                  ACCESS UNLOCKED
                </SectorumBadge>
              ) : (
                <SectorumBadge variant="warning" size="md">
                  LOCKED — PURCHASE REQUIRED
                </SectorumBadge>
              )}
            </div>
            <p style={{ margin: 0, fontSize: '0.85rem', color: 'var(--sectorum-text-muted)', maxWidth: '640px' }}>
              {hasAccess ? (
                status?.isSubscriptionActive
                  ? 'Your active Sectorum subscription grants custom commander portrait privileges across all galaxies.'
                  : 'You have unlocked the account-wide Custom Player Picture. This cosmetic applies to your account across all galaxies and survives character resets.'
              ) : (
                'Unlock a custom commander portrait for your Sectorum account for $1.00 (one-time purchase), or access it automatically via a Private Galaxy Hosting or Sectorum Bundle subscription.'
              )}
            </p>
          </div>

          {!hasAccess && (
            <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-end', gap: '0.5rem' }}>
              <SectorumButton
                variant="primary"
                onClick={() => void handleUnlockPurchase()}
                loading={purchasing}
              >
                UNLOCK PICTURE FOR $1.00
              </SectorumButton>
              <span style={{ fontSize: '0.75rem', color: 'var(--sectorum-text-muted)' }}>
                One-time purchase • Account-wide • No virtual currency
              </span>
            </div>
          )}
        </div>

        {purchaseError && (
          <div role="alert" style={{ marginTop: '1rem', color: 'var(--sectorum-danger)', fontSize: '0.85rem' }}>
            {purchaseError}
          </div>
        )}
      </SectorumPanel>

      {/* Grace period warning if applicable */}
      {status?.scheduledDeletionDate && !hasAccess && (
        <div
          role="alert"
          style={{
            padding: '1rem 1.25rem',
            backgroundColor: 'rgba(230, 160, 40, 0.15)',
            border: '1px solid rgba(230, 160, 40, 0.4)',
            borderRadius: '4px',
            color: '#f0c050',
            fontSize: '0.85rem',
            display: 'flex',
            alignItems: 'center',
            gap: '0.75rem',
          }}
        >
          <i className="bi bi-clock-history" style={{ fontSize: '1.25rem' }}></i>
          <div>
            <strong>Grace Period Active:</strong> Your picture entitlement is currently inactive. Your approved image will be scheduled for permanent deletion on{' '}
            {new Date(status.scheduledDeletionDate).toLocaleDateString()}. Reactivating your entitlement before this date will restore public display immediately.
          </div>
        </div>
      )}

      {status?.rejectedPictureId && !isPending && (
        <div role="alert" style={{ padding: '1rem 1.25rem', backgroundColor: 'rgba(230, 70, 70, 0.12)', border: '1px solid rgba(230, 70, 70, 0.35)', borderRadius: '4px', color: 'var(--sectorum-danger)', fontSize: '0.85rem' }}>
          <strong>Picture Rejected:</strong> {status.rejectedModerationNote || 'The submitted picture did not pass moderation.'}
          {status.rejectionCooldownUntil && (
            <div style={{ marginTop: '0.35rem' }}>
              You can submit another picture after {new Date(status.rejectionCooldownUntil).toLocaleTimeString()}.
            </div>
          )}
        </div>
      )}

      {/* 2. Current Commander Picture Preview */}
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(320px, 1fr))', gap: '1.5rem' }}>
        <SectorumPanel corners style={{ padding: '1.5rem' }}>
          <SectorumSectionHeader
            eyebrow="ACTIVE COMMANDER PORTRAIT"
            title="Public Identity"
          />
          <div style={{ display: 'flex', gap: '1.5rem', alignItems: 'center', marginTop: '1rem' }}>
            <CommanderPicture
              userId={player.userID}
              hasCustom={hasAccess && isApproved}
              revision={status?.currentRevision || 0}
              size="xl"
              shape="square"
              alt={player.playerName}
            />
            <div>
              <div style={{ fontWeight: 600, fontSize: '1.2rem', marginBottom: '0.25rem' }}>
                {player.playerName}
              </div>
              <div style={{ fontSize: '0.85rem', color: 'var(--sectorum-text-muted)', marginBottom: '0.75rem' }}>
                  {hasAccess && isApproved ? (
                  <span style={{ color: 'var(--sectorum-success, #4ade80)' }}>
                    ● Custom Picture Active (Rev {status?.currentRevision})
                  </span>
                ) : isHidden ? (
                  <span style={{ color: 'var(--sectorum-danger, #f87171)' }}>
                    ● Hidden by Administrator
                  </span>
                ) : (
                  <span>Standard Fleet Officer Portrait</span>
                )}
              </div>
              {isHidden && status?.moderationNote && (
                <div style={{ fontSize: '0.8rem', color: 'var(--sectorum-danger)', marginBottom: '0.5rem' }}>
                  Moderator Note: {status.moderationNote}
                </div>
              )}
              <div style={{ fontSize: '0.75rem', color: 'var(--sectorum-text-muted)' }}>
                Displayed on your personal command console and corporation roster.
              </div>
            </div>
          </div>
        </SectorumPanel>

        {/* 3. Pending Submission Status (if any) */}
        {isPending && pendingPicId && (
          <SectorumPanel corners style={{ padding: '1.5rem', borderColor: 'rgba(230, 180, 50, 0.4)' }}>
            <SectorumSectionHeader
              eyebrow="MODERATION QUEUE"
              title="Pending Replacement"
            />
            <div style={{ display: 'flex', gap: '1.25rem', alignItems: 'center', marginTop: '1rem' }}>
              <CommanderPicture
                previewUrl={pendingPreviewUrl || undefined}
                size="lg"
                shape="square"
                alt="Pending Replacement"
              />
              <div style={{ flex: 1 }}>
                <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', marginBottom: '0.25rem' }}>
                  <SectorumBadge variant="warning" size="sm">
                    PENDING REVIEW
                  </SectorumBadge>
                  {status?.pendingSubmissionDate && (
                    <span style={{ fontSize: '0.75rem', color: 'var(--sectorum-text-muted)' }}>
                      {new Date(status.pendingSubmissionDate).toLocaleDateString()}
                    </span>
                  )}
                </div>
                <p style={{ margin: '0 0 0.75rem', fontSize: '0.8rem', color: 'var(--sectorum-text-muted)' }}>
                  Your new image is awaiting review by a game administrator. Your existing approved picture remains active in the meantime.
                </p>
                <SectorumButton
                  variant="secondary"
                  size="sm"
                  onClick={() => void handleCancelPending()}
                  loading={canceling}
                >
                  CANCEL SUBMISSION
                </SectorumButton>
              </div>
            </div>
            {pendingPreviewError && (
              <div role="alert" style={{ marginTop: '0.75rem', color: 'var(--sectorum-danger)', fontSize: '0.8rem' }}>
                {pendingPreviewError}
              </div>
            )}
          </SectorumPanel>
        )}
      </div>

      {/* 4. Upload New Commander Picture */}
      <SectorumPanel corners style={{ padding: '1.5rem', opacity: hasAccess ? 1 : 0.6 }}>
        <SectorumSectionHeader
          eyebrow="IMAGE SUBMISSION"
          title={isApproved ? "Upload Replacement Picture" : "Upload Commander Picture"}
        />

        <div style={{ marginTop: '1rem' }}>
          <p style={{ margin: '0 0 1rem', fontSize: '0.85rem', color: 'var(--sectorum-text-muted)' }}>
            Upload a portrait image for your commander profile. Images are automatically cropped and scaled to 256×256 pixels. Maximum file size is 2MB. Supported formats: PNG, JPEG, WebP. Content must adhere to community guidelines and is reviewed prior to publication.
          </p>

          <input
            type="file"
            ref={fileInputRef}
            onChange={(e) => {
              const file = e.target.files?.[0];
              if (file) handleFileSelect(file);
            }}
            accept="image/png,image/jpeg,image/webp"
            style={{ display: 'none' }}
            disabled={!hasAccess || uploading}
          />

          <div
            onDragOver={(e) => e.preventDefault()}
            onDrop={handleDrop}
            onClick={() => {
              if (hasAccess && !uploading) {
                fileInputRef.current?.click();
              }
            }}
            style={{
              border: '2px dashed var(--sectorum-border, rgba(140, 180, 220, 0.3))',
              borderRadius: '6px',
              padding: '2rem 1rem',
              textAlign: 'center',
              backgroundColor: 'rgba(20, 30, 45, 0.4)',
              cursor: hasAccess && !uploading ? 'pointer' : 'not-allowed',
              display: 'flex',
              flexDirection: 'column',
              alignItems: 'center',
              gap: '0.75rem',
            }}
          >
            {localPreviewUrl ? (
              <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: '0.75rem' }}>
                <img
                  src={localPreviewUrl}
                  alt="Selected Preview"
                  style={{
                    width: '128px',
                    height: '128px',
                    borderRadius: '6px',
                    objectFit: 'cover',
                    border: '1px solid var(--sectorum-border)',
                  }}
                />
                <span style={{ fontSize: '0.85rem', color: 'var(--sectorum-accent)' }}>
                  {selectedFile?.name} ({(selectedFile?.size ? (selectedFile.size / 1024).toFixed(1) : 0)} KB)
                </span>
                <span style={{ fontSize: '0.75rem', color: 'var(--sectorum-text-muted)' }}>
                  Click or drag another file to replace
                </span>
              </div>
            ) : (
              <>
                <i className="bi bi-cloud-arrow-up" style={{ fontSize: '2.5rem', color: 'var(--sectorum-text-muted)' }}></i>
                <div>
                  <strong style={{ fontSize: '1rem', display: 'block', marginBottom: '0.25rem' }}>
                    {hasAccess ? 'Click to browse or drop an image here' : 'Unlock picture entitlement to upload'}
                  </strong>
                  <span style={{ fontSize: '0.8rem', color: 'var(--sectorum-text-muted)' }}>
                    PNG, JPEG, WebP up to 2MB (256x256 crop)
                  </span>
                </div>
              </>
            )}
          </div>

          {clientValidationMsg && (
            <div role="alert" style={{ marginTop: '0.75rem', color: 'var(--sectorum-danger)', fontSize: '0.85rem' }}>
              {clientValidationMsg}
            </div>
          )}

          {uploadError && (
            <div role="alert" style={{ marginTop: '0.75rem', color: 'var(--sectorum-danger)', fontSize: '0.85rem' }}>
              {uploadError}
            </div>
          )}

          {selectedFile && hasAccess && (
            <div style={{ marginTop: '1.25rem', display: 'flex', gap: '0.75rem', justifyContent: 'flex-end' }}>
              <SectorumButton
                variant="ghost"
                onClick={() => {
                  setSelectedFile(null);
                  if (localPreviewUrl) {
                    URL.revokeObjectURL(localPreviewUrl);
                    setLocalPreviewUrl(null);
                  }
                }}
                disabled={uploading}
              >
                CANCEL
              </SectorumButton>
              <SectorumButton
                variant="primary"
                onClick={() => void handleUploadSubmit()}
                loading={uploading}
              >
                SUBMIT FOR REVIEW
              </SectorumButton>
            </div>
          )}
        </div>
      </SectorumPanel>
    </div>
  );
};
