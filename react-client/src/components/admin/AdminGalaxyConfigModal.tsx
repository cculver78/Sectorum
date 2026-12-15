import { useEffect, useMemo, useState, type ChangeEvent, type FormEvent } from 'react';
import type { Galaxy } from '../../models';
import { useSessionStore } from '../../state/stores';
import { sectorumApi } from '../../api/client';
import { SectorumModal } from '../ui/SectorumModal';
import { SectorumButton } from '../ui/SectorumButton';
import { funEncrypt } from '../../api/crypto';

interface Props {
  galaxy: Galaxy;
  onClose: () => void;
  onRefresh: () => void;
}

interface RootFields {
  galaxyName: string;
  seed: string;
  password: string;
  resetPassword: boolean;
  description: string;
  eliminationMode: string;
  privateGame: boolean;
  readyForJoin: boolean;
  locked: boolean;
  closed: boolean;
  gameOver: boolean;
}

function propertyString(value: unknown): string {
  return value === null || value === undefined ? '' : String(value);
}

function createRootFields(galaxy: Galaxy): RootFields {
  return {
    galaxyName: galaxy.galaxyName,
    seed: String(galaxy.seed),
    password: '',
    resetPassword: false,
    description: galaxy.description,
    eliminationMode: String(galaxy.eliminationMode),
    privateGame: galaxy.privateGame,
    readyForJoin: galaxy.readyForJoin,
    locked: galaxy.locked,
    closed: galaxy.closed,
    gameOver: galaxy.gameOver,
  };
}

function createDynamicFields(galaxy: Galaxy): Record<string, string> {
  return Object.fromEntries(
    Object.entries(galaxy.properties).map(([key, value]) => [key, propertyString(value)]),
  );
}

function sanitizeUpdateValue(value: string): string {
  return value.replace(/[|¦=<>'"&\r\n]/g, '');
}

function getErrorMessage(error: unknown, fallback: string): string {
  return error instanceof Error ? error.message : fallback;
}

export function AdminGalaxyConfigModal({ galaxy, onClose, onRefresh }: Props) {
  const user = useSessionStore((state) => state.user);
  const sessionGuid = useSessionStore((state) => state.sessionGuid);
  const [fullGalaxy, setFullGalaxy] = useState<Galaxy | null>(null);
  const [loadingDetails, setLoadingDetails] = useState(true);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [activeTab, setActiveTab] = useState('ROOT');
  const [rootFields, setRootFields] = useState<RootFields>(() => createRootFields(galaxy));
  const [dynamicFields, setDynamicFields] = useState<Record<string, string>>(
    () => createDynamicFields(galaxy),
  );

  const editableGalaxy = fullGalaxy ?? galaxy;
  const tabs = useMemo(() => {
    const propertyTabs = Object.keys(editableGalaxy.propertyTypes ?? {})
      .filter((key) => key.trim() && key.toUpperCase() !== 'ROOT')
      .sort((left, right) => left.localeCompare(right));
    return ['ROOT', ...propertyTabs];
  }, [editableGalaxy.propertyTypes]);

  useEffect(() => {
    let cancelled = false;

    if (!sessionGuid) {
      setLoadingDetails(false);
      return () => {
        cancelled = true;
      };
    }

    setLoadingDetails(true);
    setError(null);
    setFullGalaxy(null);
    setActiveTab('ROOT');
    void sectorumApi.admin
      .getGalaxy(galaxy.galaxyID, sessionGuid)
      .then((loadedGalaxy) => {
        if (cancelled) return;
        setFullGalaxy(loadedGalaxy);
        setRootFields(createRootFields(loadedGalaxy));
        setDynamicFields(createDynamicFields(loadedGalaxy));
      })
      .catch((loadError: unknown) => {
        if (!cancelled) {
          setError(getErrorMessage(loadError, 'Unable to load galaxy configuration.'));
        }
      })
      .finally(() => {
        if (!cancelled) setLoadingDetails(false);
      });

    return () => {
      cancelled = true;
    };
  }, [galaxy.galaxyID, sessionGuid]);

  const handleRootChange = (event: ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => {
    const { name, value, type } = event.target;
    if (type === 'checkbox') {
      setRootFields((previous) => ({
        ...previous,
        [name]: (event.target as HTMLInputElement).checked,
      }));
      return;
    }
    setRootFields((previous) => ({ ...previous, [name]: value }));
  };

  const handleDynamicChange = (key: string, value: string) => {
    setDynamicFields((previous) => ({ ...previous, [key]: value }));
  };

  const handleSave = async (event: FormEvent) => {
    event.preventDefault();
    if (!user || loadingDetails) return;

    setLoading(true);
    setError(null);

    try {
      const fields: string[] = [];
      const appendField = (key: string, value: string) => {
        fields.push(`${key}=${sanitizeUpdateValue(value)}`);
      };

      appendField('galaxyID', String(editableGalaxy.galaxyID));
      appendField('galaxyName', rootFields.galaxyName);
      appendField('seed', rootFields.seed);
      appendField('eliminationMode', rootFields.eliminationMode);
      appendField('private', rootFields.privateGame ? '1' : '0');
      appendField('description', rootFields.description);
      appendField('readyForJoin', rootFields.readyForJoin ? '1' : '0');
      appendField('locked', rootFields.locked ? '1' : '0');
      appendField('closed', rootFields.closed ? '1' : '0');
      appendField('gameOver', rootFields.gameOver ? '1' : '0');
      appendField('resetpassword', rootFields.resetPassword ? '1' : '0');

      const password = rootFields.password.trim();
      if (password) {
        appendField('password', funEncrypt(password, String(editableGalaxy.galaxyID)));
      }

      const rootKeys = new Set([
        'galaxyID', 'galaxyName', 'seed', 'eliminationMode', 'private',
        'description', 'readyForJoin', 'locked', 'closed', 'gameOver',
        'password', 'resetpassword',
      ]);
      Object.entries(dynamicFields).forEach(([key, value]) => {
        if (!rootKeys.has(key)) appendField(key, value);
      });

      const result = await sectorumApi.admin.updateGalaxy(fields.join('¦'), user.sessionGUID);
      if (result === 'SUCCESS') {
        await onRefresh();
        onClose();
      } else {
        setError(result || 'Failed to update galaxy.');
      }
    } catch (saveError: unknown) {
      setError(getErrorMessage(saveError, 'Unknown error updating galaxy.'));
    } finally {
      setLoading(false);
    }
  };

  const handleAction = async (action: () => Promise<string>, successMessage: string) => {
    if (!user || loadingDetails || !window.confirm('Are you sure you want to perform this action?')) return;

    setLoading(true);
    setError(null);
    try {
      const result = await action();
      if (result === 'SUCCESS') {
        alert(successMessage);
        await onRefresh();
        onClose();
      } else {
        setError(result || 'The action failed.');
      }
    } catch (actionError: unknown) {
      setError(getErrorMessage(actionError, 'Action failed.'));
    } finally {
      setLoading(false);
    }
  };

  const activePropertyType = editableGalaxy.propertyTypes?.[activeTab] ?? '';

  return (
    <SectorumModal
      title={`CONFIGURE GALAXY: ${editableGalaxy.galaxyName}`}
      isOpen={true}
      onClose={onClose}
      maxWidth="800px"
    >
      <div className="sectorum-admin-config">
        <div className="sectorum-tabs" style={{ display: 'flex', gap: '8px', marginBottom: '16px', overflowX: 'auto' }}>
          {tabs.map((tab) => (
            <SectorumButton
              key={tab}
              variant={activeTab === tab ? 'primary' : 'ghost'}
              size="sm"
              onClick={() => setActiveTab(tab)}
            >
              #{tab.toUpperCase()}
            </SectorumButton>
          ))}
        </div>

        {error && (
          <div className="sectorum-error-text" style={{ marginBottom: '16px', color: 'var(--color-danger)' }}>
            {error}
          </div>
        )}

        <form onSubmit={handleSave} className="sectorum-admin-form">
          <div style={{ padding: '16px', maxHeight: '60vh', overflowY: 'auto' }}>
            {loadingDetails ? (
              <p className="text-muted">LOADING GALAXY CONFIGURATION…</p>
            ) : activeTab === 'ROOT' ? (
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '12px 16px', alignItems: 'start' }}>
                <div className="form-group" style={{ display: 'flex', flexDirection: 'column', gap: '4px' }}>
                  <label>Galaxy Name</label>
                  <input className="sectorum-input" name="galaxyName" value={rootFields.galaxyName} onChange={handleRootChange} />
                </div>
                <div className="form-group" style={{ display: 'flex', flexDirection: 'column', gap: '4px' }}>
                  <label>Seed</label>
                  <input className="sectorum-input" type="number" name="seed" value={rootFields.seed} onChange={handleRootChange} />
                </div>
                <div className="form-group" style={{ display: 'flex', flexDirection: 'column', gap: '4px' }}>
                  <label>Password (Leave blank to keep)</label>
                  <input className="sectorum-input" type="password" name="password" value={rootFields.password} onChange={handleRootChange} disabled={rootFields.resetPassword} />
                </div>
                <div className="form-group" style={{ display: 'flex', alignItems: 'center', gap: '8px', marginTop: '22px' }}>
                  <input type="checkbox" name="resetPassword" checked={rootFields.resetPassword} onChange={handleRootChange} />
                  <label style={{ margin: 0 }}>Clear / Reset Password</label>
                </div>
                <div className="form-group" style={{ display: 'flex', flexDirection: 'column', gap: '4px', gridColumn: '1 / -1' }}>
                  <label>Description</label>
                  <textarea className="sectorum-input" name="description" value={rootFields.description} onChange={handleRootChange} rows={3} />
                </div>
                <div className="form-group" style={{ display: 'flex', flexDirection: 'column', gap: '4px' }}>
                  <label>Elimination Mode</label>
                  <input className="sectorum-input" type="number" name="eliminationMode" value={rootFields.eliminationMode} onChange={handleRootChange} />
                </div>

                <div style={{ gridColumn: '1 / -1', display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '12px', marginTop: '12px' }}>
                  {([
                    ['privateGame', 'Private Game'],
                    ['readyForJoin', 'Ready For Join'],
                    ['locked', 'Locked'],
                    ['closed', 'Closed'],
                    ['gameOver', 'Game Over'],
                  ] as const).map(([name, label]) => (
                    <label key={name} style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
                      <input type="checkbox" name={name} checked={rootFields[name]} onChange={handleRootChange} />
                      {label}
                    </label>
                  ))}
                </div>
              </div>
            ) : (
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '12px 16px', alignItems: 'start' }}>
                {activePropertyType.split(',').map((key) => key.trim()).filter(Boolean).map((key) => (
                  <div className="form-group" key={key} style={{ display: 'flex', flexDirection: 'column', gap: '4px' }}>
                    <label>{key}</label>
                    <input
                      className="sectorum-input"
                      type="text"
                      value={dynamicFields[key] ?? ''}
                      onChange={(event) => handleDynamicChange(key, event.target.value)}
                    />
                  </div>
                ))}
              </div>
            )}
          </div>

          <div style={{ display: 'flex', gap: '8px', marginTop: '24px', flexWrap: 'wrap' }}>
            <SectorumButton type="submit" variant="primary" loading={loading} disabled={loading || loadingDetails}>
              SAVE
            </SectorumButton>
            <SectorumButton
              type="button"
              variant="quiet"
              onClick={() => void handleAction(() => sectorumApi.admin.clearGalaxyCache(editableGalaxy.galaxyID, user?.sessionGUID ?? ''), 'Cache Cleared')}
              disabled={loading || loadingDetails}
            >
              CLEAR CACHE
            </SectorumButton>
            <SectorumButton
              type="button"
              variant="quiet"
              onClick={() => void handleAction(() => sectorumApi.admin.runExturn(editableGalaxy.galaxyID, user?.sessionGUID ?? ''), 'Exturn complete')}
              disabled={loading || loadingDetails}
            >
              RUN EXTURN
            </SectorumButton>
            <SectorumButton
              type="button"
              variant="quiet"
              onClick={() => void handleAction(() => sectorumApi.admin.runBigBang(editableGalaxy.galaxyID, user?.sessionGUID ?? ''), 'Big Bang complete')}
              disabled={loading || loadingDetails}
            >
              BIG BANG
            </SectorumButton>
            <SectorumButton
              type="button"
              variant="danger"
              onClick={() => void handleAction(() => sectorumApi.admin.deleteGalaxy(editableGalaxy.galaxyID, user?.sessionGUID ?? ''), 'Galaxy Deleted')}
              disabled={loading || loadingDetails}
            >
              DELETE
            </SectorumButton>
            <div style={{ flex: 1 }} />
            <SectorumButton type="button" variant="ghost" onClick={onClose} disabled={loading}>
              CLOSE
            </SectorumButton>
          </div>
        </form>
      </div>
    </SectorumModal>
  );
}
