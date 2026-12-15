import React, { useEffect, useState, useRef } from 'react';
import { usePlayerStore, useSessionStore } from '../../../state/stores';
import { useCorporationStore } from '../../../state/useCorporationStore';
import { sectorumApi } from '../../../api/client';
import { SectorumPanel } from '../../ui/SectorumPanel';
import { SectorumButton } from '../../ui/SectorumButton';
import { SectorumBadge } from '../../ui/SectorumBadge';
import { SectorumSectionHeader } from '../../ui/SectorumSectionHeader';
import { SectorumConfirmModal } from '../../ui/SectorumConfirmModal';
import { CorporationLogo } from './CorporationLogo';

interface CorporationCustomizationProps {
  isCeo: boolean;
}

export const CorporationCustomization: React.FC<CorporationCustomizationProps> = ({ isCeo }) => {
  const { player } = usePlayerStore();
  const sessionGuid = useSessionStore((state) => state.sessionGuid);
  const {
    directory,
    logoStatus,
    logoBlobUrl,
    loadingLogo,
    logoError,
    loadLogoStatus,
    uploadLogo,
    applyLogo,
    removeLogo,
    deleteLogo,
  } = useCorporationStore();

  const fileInputRef = useRef<HTMLInputElement>(null);
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [filePreviewUrl, setFilePreviewUrl] = useState<string | null>(null);
  const [validationError, setValidationError] = useState<string | null>(null);
  const [purchasing, setPurchasing] = useState(false);
  const [purchaseError, setPurchaseError] = useState<string | null>(null);
  const [showDeleteModal, setShowDeleteModal] = useState(false);

  useEffect(() => {
    void loadLogoStatus();
  }, [loadLogoStatus]);

  // Clean up object URLs on unmount
  useEffect(() => {
    return () => {
      if (filePreviewUrl) {
        URL.revokeObjectURL(filePreviewUrl);
      }
    };
  }, [filePreviewUrl]);

  if (!player || player.corporationID === 0) return null;

  const myCorp = directory.find((c) => c.corporationID === player.corporationID);
  const corpHasCustomLogo = myCorp?.hasCustomLogo || false;
  const corpLogoRevision = myCorp?.customLogoRevision || 0;

  const hasAccess = logoStatus?.hasAccess ?? (logoStatus?.isSubscriptionActive || logoStatus?.hasGalaxyCosmeticEntitlement || false);

  const selectFile = (file: File | undefined) => {
    setValidationError(null);
    if (!file) {
      setSelectedFile(null);
      if (filePreviewUrl) URL.revokeObjectURL(filePreviewUrl);
      setFilePreviewUrl(null);
      return;
    }

    const allowedTypes = ['image/png', 'image/jpeg', 'image/webp'];
    if (!allowedTypes.includes(file.type)) {
      setSelectedFile(null);
      if (filePreviewUrl) URL.revokeObjectURL(filePreviewUrl);
      setFilePreviewUrl(null);
      setValidationError('Please select a valid image file (PNG, JPG, or WebP).');
      return;
    }

    if (file.size > 2 * 1024 * 1024) {
      setSelectedFile(null);
      if (filePreviewUrl) URL.revokeObjectURL(filePreviewUrl);
      setFilePreviewUrl(null);
      setValidationError('Logo image file exceeds 2MB limit.');
      return;
    }

    if (filePreviewUrl) URL.revokeObjectURL(filePreviewUrl);
    setSelectedFile(file);
    setFilePreviewUrl(URL.createObjectURL(file));
  };

  const handleFileChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    selectFile(e.target.files?.[0]);
    e.currentTarget.value = '';
  };

  const handleFileDrop = (e: React.DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    selectFile(e.dataTransfer.files?.[0]);
  };

  const handleUploadSubmit = async () => {
    if (!selectedFile) return;
    const res = await uploadLogo(selectedFile);
    if (res.success) {
      setSelectedFile(null);
      if (filePreviewUrl) URL.revokeObjectURL(filePreviewUrl);
      setFilePreviewUrl(null);
      if (fileInputRef.current) fileInputRef.current.value = '';
    }
  };

  const handleUnlockPurchase = async () => {
    if (!sessionGuid || !player) return;
    setPurchasing(true);
    setPurchaseError(null);
    try {
      const checkoutUrl = await sectorumApi.billing.startCheckout(
        'custom_corporation_logo',
        sessionGuid,
        player.galaxyID,
        player.playerID
      );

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

  const getModerationBadgeVariant = (status: string): 'success' | 'warning' | 'danger' | 'muted' => {
    switch (status) {
      case 'Approved':
        return 'success';
      case 'Pending':
        return 'warning';
      case 'Rejected':
      case 'Disabled':
        return 'danger';
      default:
        return 'muted';
    }
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '1.5rem' }}>
      {/* 1. Entitlement Banner */}
      <SectorumPanel corners style={{ padding: '1.5rem' }}>
        <SectorumSectionHeader
          eyebrow="CORPORATION COSMETICS"
          title="Custom Corporation Logo"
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
                logoStatus?.isSubscriptionActive
                  ? 'Your active Sectorum subscription grants custom corporation logo capability across Sectorum.'
                  : 'You have purchased custom corporation logo access for this galaxy. This entitlement survives character resets within this galaxy.'
              ) : (
                'Custom logos can be unlocked à la carte for $0.99 for this galaxy, or automatically via a Private Galaxy Hosting or Sectorum Bundle subscription.'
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
                UNLOCK LOGO FOR $0.99
              </SectorumButton>
              <span style={{ fontSize: '0.75rem', color: 'var(--sectorum-text-muted)' }}>
                One-time purchase • Survives character resets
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

      {/* 2. Active Corporation Logo vs Account Stored Logo */}
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(320px, 1fr))', gap: '1.5rem' }}>
        {/* Currently Applied Corporation Logo */}
        <SectorumPanel corners style={{ padding: '1.5rem' }}>
          <SectorumSectionHeader
            eyebrow="PUBLIC IDENTITY"
            title="Corporation Live Logo"
          />
          <div style={{ display: 'flex', gap: '1.25rem', alignItems: 'center', marginTop: '1rem' }}>
            <CorporationLogo
              galaxyId={player.galaxyID}
              corporationId={player.corporationID}
              hasCustomLogo={corpHasCustomLogo}
              customLogoRevision={corpLogoRevision}
              size="lg"
            />
            <div>
              <div style={{ fontWeight: 600, fontSize: '1.1rem', marginBottom: '0.25rem' }}>
                {player.corporationName}
              </div>
              <div style={{ fontSize: '0.85rem', color: 'var(--sectorum-text-muted)', marginBottom: '0.75rem' }}>
                {corpHasCustomLogo
                  ? `Custom Logo Active (Rev ${corpLogoRevision})`
                  : 'Standard Default Insignia'}
              </div>
              {isCeo && corpHasCustomLogo && (
                <SectorumButton
                  variant="danger"
                  size="sm"
                  onClick={() => void removeLogo()}
                  loading={loadingLogo}
                >
                  REMOVE LOGO FROM CORP
                </SectorumButton>
              )}
            </div>
          </div>
        </SectorumPanel>

        {/* Your Stored Logo Profile */}
        <SectorumPanel corners style={{ padding: '1.5rem' }}>
          <SectorumSectionHeader
            eyebrow="YOUR UPLOADED ASSET"
            title="Commander Logo Profile"
          />
          <div style={{ display: 'flex', gap: '1.25rem', alignItems: 'center', marginTop: '1rem' }}>
            <div
              style={{
                width: '128px',
                height: '128px',
                backgroundColor: 'var(--sectorum-surface)',
                border: '1px solid var(--sectorum-border)',
                borderRadius: '4px',
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
                overflow: 'hidden',
                flexShrink: 0,
              }}
            >
              {logoBlobUrl ? (
                <img
                  src={logoBlobUrl}
                  alt="Your custom logo preview"
                  style={{ width: '100%', height: '100%', objectFit: 'cover' }}
                />
              ) : (
                <span style={{ fontSize: '0.8rem', color: 'var(--sectorum-text-muted)', textAlign: 'center', padding: '0.5rem' }}>
                  No Logo Uploaded
                </span>
              )}
            </div>

            <div style={{ flex: 1 }}>
              {logoStatus?.fileStatus === 'Stored' ? (
                <>
                  <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', marginBottom: '0.5rem' }}>
                    <SectorumBadge variant={getModerationBadgeVariant(logoStatus.moderationStatus)}>
                      {logoStatus.moderationStatus.toUpperCase()}
                    </SectorumBadge>
                    <span style={{ fontSize: '0.75rem', color: 'var(--sectorum-text-muted)' }}>
                      Rev {logoStatus.revision}
                    </span>
                  </div>
                  <div style={{ fontSize: '0.8rem', color: 'var(--sectorum-text-muted)', marginBottom: '0.75rem' }}>
                    {logoStatus.moderationStatus === 'Approved' && (
                      <span style={{ color: 'var(--sectorum-success)' }}>
                        Approved and ready for corporate use.
                      </span>
                    )}
                    {logoStatus.moderationStatus === 'Pending' && (
                      <span style={{ color: 'var(--sectorum-warning)' }}>
                        Under moderation review. Previews may update after approval.
                      </span>
                    )}
                    {logoStatus.moderationStatus === 'Rejected' && (
                      <div style={{ color: 'var(--sectorum-danger)' }}>
                        <div>Rejected by moderation. Please upload a compliant replacement.</div>
                        {logoStatus.moderationNote && <div style={{ marginTop: '0.25rem' }}>Moderator note: {logoStatus.moderationNote}</div>}
                      </div>
                    )}
                  </div>

                  <div style={{ display: 'flex', gap: '0.5rem', flexWrap: 'wrap' }}>
                    {isCeo && hasAccess && logoStatus.moderationStatus === 'Approved' && !corpHasCustomLogo && (
                      <SectorumButton
                        variant="primary"
                        size="sm"
                        onClick={() => void applyLogo()}
                        loading={loadingLogo}
                      >
                        APPLY TO CORPORATION
                      </SectorumButton>
                    )}
                    <SectorumButton
                      variant="ghost"
                      size="sm"
                      onClick={() => setShowDeleteModal(true)}
                      disabled={loadingLogo}
                    >
                      DELETE LOGO
                    </SectorumButton>
                  </div>
                </>
              ) : (
                <div style={{ fontSize: '0.85rem', color: 'var(--sectorum-text-muted)' }}>
                  {logoStatus?.moderationStatus === 'Rejected' ? (
                    <div>
                      <SectorumBadge variant="danger">REJECTED</SectorumBadge>
                      <div style={{ marginTop: '0.5rem', color: 'var(--sectorum-danger)' }}>
                        {logoStatus.moderationNote ? `Moderator note: ${logoStatus.moderationNote}` : 'This logo was rejected. Please upload a compliant replacement.'}
                      </div>
                    </div>
                  ) : (
                    'You do not currently have a logo uploaded for this galaxy. Upload an image below to submit it for moderation.'
                  )}
                </div>
              )}
            </div>
          </div>
        </SectorumPanel>
      </div>

      {/* 3. Upload New Logo Section */}
      <SectorumPanel corners style={{ padding: '1.5rem' }}>
        <SectorumSectionHeader
          eyebrow="IMAGE SUBMISSION"
          title="Upload Replacement / New Logo"
        />

        {!hasAccess ? (
          <div style={{ marginTop: '1rem', padding: '1rem', backgroundColor: 'rgba(255, 170, 0, 0.08)', border: '1px solid var(--sectorum-border)', borderRadius: '4px' }}>
            <p style={{ margin: 0, fontSize: '0.9rem', color: 'var(--sectorum-text)' }}>
              Logo uploads are disabled until entitlement access is unlocked. Purchase standalone access above for $0.99 or subscribe to Private Galaxy Hosting.
            </p>
          </div>
        ) : (
          <div style={{ marginTop: '1rem', display: 'flex', flexDirection: 'column', gap: '1rem' }}>
            <p style={{ margin: 0, fontSize: '0.85rem', color: 'var(--sectorum-text-muted)' }}>
              Upload a square image (recommended: 256×256 pixels, PNG/JPG/WebP, max 2MB). Logos must adhere to Community Guidelines and are reviewed by moderators.
            </p>

            <div
              onDragOver={(event) => event.preventDefault()}
              onDrop={handleFileDrop}
              style={{ display: 'flex', alignItems: 'center', gap: '1rem', flexWrap: 'wrap', padding: '1rem', border: '1px dashed var(--sectorum-border)', borderRadius: '4px' }}
            >
              <input
                ref={fileInputRef}
                type="file"
                accept="image/png,image/jpeg,image/webp"
                onChange={handleFileChange}
                style={{ display: 'none' }}
                id="corp-logo-file-picker"
                disabled={loadingLogo}
              />
              <SectorumButton
                variant="secondary"
                onClick={() => fileInputRef.current?.click()}
                disabled={loadingLogo}
              >
                SELECT IMAGE FILE...
              </SectorumButton>

              <span style={{ fontSize: '0.8rem', color: 'var(--sectorum-text-muted)' }}>
                or drop a PNG, JPG, or WebP image here
              </span>

              {selectedFile && (
                <span style={{ fontSize: '0.85rem', color: 'var(--sectorum-text)' }}>
                  {selectedFile.name} ({(selectedFile.size / 1024).toFixed(0)} KB)
                </span>
              )}
            </div>

            {validationError && (
              <div role="alert" style={{ color: 'var(--sectorum-danger)', fontSize: '0.85rem' }}>
                {validationError}
              </div>
            )}

            {filePreviewUrl && (
              <div style={{ display: 'flex', alignItems: 'center', gap: '1rem', padding: '0.75rem', backgroundColor: 'var(--sectorum-surface)', borderRadius: '4px', maxWidth: '360px' }}>
                <img
                  src={filePreviewUrl}
                  alt="Selected logo preview"
                  style={{ width: '64px', height: '64px', objectFit: 'cover', borderRadius: '4px' }}
                />
                <div>
                  <div style={{ fontSize: '0.85rem', fontWeight: 600 }}>Ready to Upload</div>
                  <SectorumButton
                    variant="primary"
                    size="sm"
                    onClick={() => void handleUploadSubmit()}
                    loading={loadingLogo}
                    style={{ marginTop: '0.5rem' }}
                  >
                    SUBMIT FOR MODERATION
                  </SectorumButton>
                </div>
              </div>
            )}

            {logoError && (
              <div role="alert" style={{ color: 'var(--sectorum-danger)', fontSize: '0.85rem' }}>
                {logoError}
              </div>
            )}
          </div>
        )}
      </SectorumPanel>

      {/* Delete Confirmation Modal */}
      <SectorumConfirmModal
        isOpen={showDeleteModal}
        title="Delete Corporation Logo"
        message="Are you sure you want to delete your stored custom logo? It will be removed from your corporation if applied, and deleted from your uploads. This action cannot be undone."
        confirmText="DELETE LOGO"
        isDanger={true}
        onConfirm={() => {
          setShowDeleteModal(false);
          void deleteLogo();
        }}
        onCancel={() => setShowDeleteModal(false)}
      />
    </div>
  );
};
