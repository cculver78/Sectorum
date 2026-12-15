import React, { useState } from 'react';
import { DialogWindow } from '../components/DialogWindow';
import { Win31Button } from '../components/Win31Button';
import {
  exportWindowLayoutsJson,
  importWindowLayoutsJson,
  createShareableLayoutUrl,
  getSavedNamedLayouts,
  saveNamedLayout,
  deleteNamedLayout,
  applyLayoutGlobally,
  createDefaultWindowLayouts,
  createWideConsoleWindowLayouts,
  createCompactWindowLayouts,
  type WindowLayouts,
} from '../state/useWindowLayout';

interface LayoutManagerProps {
  layouts: WindowLayouts;
  userId?: number | null;
  onClose: () => void;
  onApplyLayout?: (layouts: WindowLayouts) => void;
}

export function LayoutManager({
  layouts,
  userId,
  onClose,
  onApplyLayout,
}: LayoutManagerProps) {
  const [activeTab, setActiveTab] = useState<'share' | 'import' | 'presets' | 'profiles'>('share');
  const [importText, setImportText] = useState('');
  const [newProfileName, setNewProfileName] = useState('');
  const [message, setMessage] = useState<{ text: string; isError?: boolean } | null>(null);
  const [savedProfiles, setSavedProfiles] = useState<Record<string, WindowLayouts>>(() => getSavedNamedLayouts(userId));

  const jsonExport = exportWindowLayoutsJson(layouts);
  const shareableUrl = createShareableLayoutUrl(layouts);

  const showNotification = (text: string, isError = false) => {
    setMessage({ text, isError });
    setTimeout(() => setMessage(null), 5000);
  };

  const handleCopyLink = async () => {
    try {
      await navigator.clipboard.writeText(shareableUrl);
      showNotification('Shareable layout URL copied to clipboard! Open it in any browser to restore.');
    } catch {
      showNotification('Failed to copy to clipboard. Please copy manually from the box.', true);
    }
  };

  const handleCopyJson = async () => {
    try {
      await navigator.clipboard.writeText(jsonExport);
      showNotification('Layout JSON copied to clipboard!');
    } catch {
      showNotification('Failed to copy to clipboard. Please copy manually from the box.', true);
    }
  };

  const handleDownloadJson = () => {
    try {
      const blob = new Blob([jsonExport], { type: 'application/json' });
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `swarm-layout-${new Date().toISOString().slice(0, 10)}.json`;
      document.body.appendChild(a);
      a.click();
      document.body.removeChild(a);
      URL.revokeObjectURL(url);
      showNotification('Layout file downloaded.');
    } catch (err) {
      showNotification(`Download failed: ${err instanceof Error ? err.message : String(err)}`, true);
    }
  };

  const handleFileUpload = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;

    const reader = new FileReader();
    reader.onload = (event) => {
      const content = event.target?.result;
      if (typeof content === 'string') {
        const res = importWindowLayoutsJson(content);
        if (res.success && res.layouts) {
          applyLayoutGlobally(res.layouts, userId);
          onApplyLayout?.(res.layouts);
          showNotification('Layout successfully imported from file and applied!');
        } else {
          showNotification(res.error || 'Failed to import layout from file.', true);
        }
      }
    };
    reader.readAsText(file);
    e.target.value = '';
  };

  const handleImportSubmit = () => {
    if (!importText.trim()) {
      showNotification('Please paste a JSON layout or shareable layout link.', true);
      return;
    }

    const res = importWindowLayoutsJson(importText);
    if (res.success && res.layouts) {
      applyLayoutGlobally(res.layouts, userId);
      onApplyLayout?.(res.layouts);
      setImportText('');
      showNotification('Layout successfully imported and applied!');
    } else {
      showNotification(res.error || 'Failed to parse layout.', true);
    }
  };

  const handleApplyPreset = (type: 'grid' | 'wide' | 'compact') => {
    let next: WindowLayouts;
    if (type === 'wide') {
      next = createWideConsoleWindowLayouts();
    } else if (type === 'compact') {
      next = createCompactWindowLayouts();
    } else {
      next = createDefaultWindowLayouts();
    }
    applyLayoutGlobally(next, userId);
    onApplyLayout?.(next);
    showNotification(`Applied ${type.toUpperCase()} layout preset!`);
  };

  const handleSaveProfile = () => {
    const name = newProfileName.trim();
    if (!name) {
      showNotification('Please enter a profile name.', true);
      return;
    }

    saveNamedLayout(name, layouts, userId);
    setSavedProfiles(getSavedNamedLayouts(userId));
    setNewProfileName('');
    showNotification(`Saved layout profile "${name}"!`);
  };

  const handleLoadProfile = (name: string) => {
    const profile = savedProfiles[name];
    if (profile) {
      applyLayoutGlobally(profile, userId);
      onApplyLayout?.(profile);
      showNotification(`Loaded layout profile "${name}"!`);
    }
  };

  const handleDeleteProfile = (name: string) => {
    deleteNamedLayout(name, userId);
    setSavedProfiles(getSavedNamedLayouts(userId));
    showNotification(`Deleted profile "${name}".`);
  };

  return (
    <DialogWindow
      title="S.W.A.R.M. Window Layout Manager"
      onClose={onClose}
      initialWidth={680}
      initialHeight={480}
      minWidth={460}
      minHeight={320}
    >
      <div style={{ display: 'flex', flexDirection: 'column', height: '100%', gap: '8px' }}>
        {/* Navigation Tabs */}
        <div style={{ display: 'flex', gap: '4px', borderBottom: '2px solid #808080', paddingBottom: '4px' }}>
          <Win31Button
            type="button"
            onClick={() => setActiveTab('share')}
            style={{ fontWeight: activeTab === 'share' ? 'bold' : 'normal' }}
          >
            Export & Share
          </Win31Button>
          <Win31Button
            type="button"
            onClick={() => setActiveTab('import')}
            style={{ fontWeight: activeTab === 'import' ? 'bold' : 'normal' }}
          >
            Import Layout
          </Win31Button>
          <Win31Button
            type="button"
            onClick={() => setActiveTab('presets')}
            style={{ fontWeight: activeTab === 'presets' ? 'bold' : 'normal' }}
          >
            Layout Presets
          </Win31Button>
          <Win31Button
            type="button"
            onClick={() => setActiveTab('profiles')}
            style={{ fontWeight: activeTab === 'profiles' ? 'bold' : 'normal' }}
          >
            Saved Profiles ({Object.keys(savedProfiles).length})
          </Win31Button>
        </div>

        {/* Message / Status Alert */}
        {message && (
          <div
            role="status"
            style={{
              padding: '6px 8px',
              backgroundColor: message.isError ? '#ffebeb' : '#ebffeb',
              color: message.isError ? '#800000' : '#006000',
              border: `1px solid ${message.isError ? '#800000' : '#006000'}`,
              fontSize: '12px',
              fontWeight: 'bold',
            }}
          >
            {message.text}
          </div>
        )}

        {/* TAB 1: EXPORT & CROSS-BROWSER SHARE */}
        {activeTab === 'share' && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '10px', flex: 1, overflowY: 'auto' }}>
            <div style={{ fontSize: '12px', color: '#222' }}>
              <strong>1-Click Cross-Browser URL:</strong>
              <p style={{ margin: '4px 0', fontSize: '11px', color: '#555' }}>
                Open this direct link on any browser or device (Chrome, Firefox, Safari, Edge, laptop, or desktop) to load your exact window positions and sizes instantly.
              </p>
              <div style={{ display: 'flex', gap: '6px', marginTop: '4px' }}>
                <input
                  type="text"
                  readOnly
                  value={shareableUrl}
                  style={{ flex: 1, padding: '4px', fontSize: '11px', fontFamily: 'monospace' }}
                  onClick={(e) => (e.target as HTMLInputElement).select()}
                />
                <Win31Button type="button" onClick={handleCopyLink}>
                  Copy Link
                </Win31Button>
              </div>
            </div>

            <div style={{ fontSize: '12px', color: '#222', flex: 1, display: 'flex', flexDirection: 'column' }}>
              <strong>Raw Layout JSON:</strong>
              <p style={{ margin: '4px 0', fontSize: '11px', color: '#555' }}>
                You can also copy the layout configuration text or save it to a JSON file.
              </p>
              <textarea
                readOnly
                value={jsonExport}
                style={{
                  flex: 1,
                  minHeight: '120px',
                  fontFamily: 'monospace',
                  fontSize: '11px',
                  padding: '6px',
                  resize: 'none',
                }}
                onClick={(e) => (e.target as HTMLTextAreaElement).select()}
              />
              <div style={{ display: 'flex', gap: '8px', marginTop: '6px' }}>
                <Win31Button type="button" onClick={handleCopyJson}>
                  Copy JSON
                </Win31Button>
                <Win31Button type="button" onClick={handleDownloadJson}>
                  Download .json File
                </Win31Button>
              </div>
            </div>
          </div>
        )}

        {/* TAB 2: IMPORT LAYOUT */}
        {activeTab === 'import' && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '10px', flex: 1 }}>
            <div style={{ fontSize: '12px', color: '#222' }}>
              <strong>Paste Layout JSON or Shareable URL:</strong>
              <p style={{ margin: '4px 0', fontSize: '11px', color: '#555' }}>
                Paste a layout JSON object or a shareable S.W.A.R.M. URL from another browser below:
              </p>
              <textarea
                value={importText}
                onChange={(e) => setImportText(e.target.value)}
                placeholder='Paste {"sector": {...}, "console": {...}} or https://...?#layout=...'
                style={{
                  width: '100%',
                  height: '140px',
                  fontFamily: 'monospace',
                  fontSize: '11px',
                  padding: '6px',
                  boxSizing: 'border-box',
                }}
              />
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginTop: '6px' }}>
                <Win31Button type="button" onClick={handleImportSubmit} style={{ fontWeight: 'bold' }}>
                  Apply & Save Layout
                </Win31Button>

                <label style={{ display: 'inline-block' }}>
                  <input
                    type="file"
                    accept=".json,application/json"
                    onChange={handleFileUpload}
                    style={{ display: 'none' }}
                  />
                  <span
                    className="win31-button"
                    style={{
                      display: 'inline-block',
                      padding: '4px 10px',
                      cursor: 'pointer',
                      fontSize: '12px',
                    }}
                  >
                    Upload .json File...
                  </span>
                </label>
              </div>
            </div>
          </div>
        )}

        {/* TAB 3: LAYOUT PRESETS */}
        {activeTab === 'presets' && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '12px', flex: 1 }}>
            <div style={{ fontSize: '12px', color: '#222' }}>
              <strong>Select a Built-in Layout Preset:</strong>
              <p style={{ margin: '4px 0 10px 0', fontSize: '11px', color: '#555' }}>
                Quickly arrange your cockpit for different display sizes and gameplay workflows.
              </p>

              <div style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
                <div style={{ border: '1px solid #808080', padding: '8px', backgroundColor: '#fff' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                    <div>
                      <strong>Standard Grid (3x2)</strong>
                      <div style={{ fontSize: '11px', color: '#666' }}>
                        Default balanced layout: 3 columns (Telemetry / Console / Ship) over 2 rows (Port / Events / Contacts).
                      </div>
                    </div>
                    <Win31Button type="button" onClick={() => handleApplyPreset('grid')}>
                      Apply Grid
                    </Win31Button>
                  </div>
                </div>

                <div style={{ border: '1px solid #808080', padding: '8px', backgroundColor: '#fff' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                    <div>
                      <strong>Wide Console</strong>
                      <div style={{ fontSize: '11px', color: '#666' }}>
                        Expands the center command console for intensive scripting, macro logging, and terminal command workflows.
                      </div>
                    </div>
                    <Win31Button type="button" onClick={() => handleApplyPreset('wide')}>
                      Apply Wide
                    </Win31Button>
                  </div>
                </div>

                <div style={{ border: '1px solid #808080', padding: '8px', backgroundColor: '#fff' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                    <div>
                      <strong>Compact (2-Column Stack)</strong>
                      <div style={{ fontSize: '11px', color: '#666' }}>
                        Two-column vertically stacked layout optimized for smaller laptop displays and narrow browser viewports.
                      </div>
                    </div>
                    <Win31Button type="button" onClick={() => handleApplyPreset('compact')}>
                      Apply Compact
                    </Win31Button>
                  </div>
                </div>
              </div>
            </div>
          </div>
        )}

        {/* TAB 4: SAVED PROFILES */}
        {activeTab === 'profiles' && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '10px', flex: 1 }}>
            <div style={{ fontSize: '12px', color: '#222' }}>
              <strong>Save Current Arrangement:</strong>
              <div style={{ display: 'flex', gap: '6px', marginTop: '4px' }}>
                <input
                  type="text"
                  placeholder="Profile Name (e.g., Trading Setup, Combat Watch)"
                  value={newProfileName}
                  onChange={(e) => setNewProfileName(e.target.value)}
                  onKeyDown={(e) => e.key === 'Enter' && handleSaveProfile()}
                  style={{ flex: 1, padding: '4px', fontSize: '12px' }}
                />
                <Win31Button type="button" onClick={handleSaveProfile}>
                  Save Profile
                </Win31Button>
              </div>
            </div>

            <div style={{ fontSize: '12px', color: '#222', flex: 1, display: 'flex', flexDirection: 'column' }}>
              <strong>Saved Layout Profiles ({Object.keys(savedProfiles).length}):</strong>
              <div
                style={{
                  flex: 1,
                  minHeight: '120px',
                  border: '1px solid #808080',
                  backgroundColor: '#fff',
                  overflowY: 'auto',
                  marginTop: '4px',
                  padding: '4px',
                }}
              >
                {Object.keys(savedProfiles).length === 0 ? (
                  <div style={{ fontSize: '11px', color: '#888', padding: '8px', textAlign: 'center' }}>
                    No saved layout profiles yet. Type a name above to save your current setup!
                  </div>
                ) : (
                  Object.keys(savedProfiles).map((name) => (
                    <div
                      key={name}
                      style={{
                        display: 'flex',
                        justifyContent: 'space-between',
                        alignItems: 'center',
                        padding: '4px 6px',
                        borderBottom: '1px solid #e0e0e0',
                      }}
                    >
                      <span style={{ fontWeight: 'bold', fontSize: '12px' }}>{name}</span>
                      <div style={{ display: 'flex', gap: '4px' }}>
                        <Win31Button type="button" onClick={() => handleLoadProfile(name)}>
                          Load
                        </Win31Button>
                        <Win31Button type="button" onClick={() => handleDeleteProfile(name)} style={{ color: '#800000' }}>
                          Delete
                        </Win31Button>
                      </div>
                    </div>
                  ))
                )}
              </div>
            </div>
          </div>
        )}

        {/* Footer actions */}
        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px', borderTop: '1px solid #808080', paddingTop: '6px' }}>
          <Win31Button type="button" onClick={onClose}>
            Close
          </Win31Button>
        </div>
      </div>
    </DialogWindow>
  );
}
