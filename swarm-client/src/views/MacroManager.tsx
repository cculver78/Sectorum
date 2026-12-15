import React, { useState } from 'react';
import { DialogWindow } from '../components/DialogWindow';
import { Win31Button } from '../components/Win31Button';
import { useMacroStore, MAX_COMMAND_DELAY_MS, MIN_COMMAND_DELAY_MS } from '../state/useMacroStore';
import { useAutomationStore } from '../state/useAutomationStore';
import { MacroExecutor } from '../automation/MacroExecutor';

interface MacroManagerProps {
  onClose: () => void;
  onRunMacro?: (macroName: string) => void;
}

function formatDate(isoString: string): string {
  try {
    const d = new Date(isoString);
    const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
    return `${months[d.getMonth()]} ${d.getDate()} ${d.getFullYear()}`;
  } catch {
    return 'Unknown';
  }
}

export function MacroManager({ onClose, onRunMacro }: MacroManagerProps) {
  const {
    macros,
    settings,
    activeMacroName,
    currentStep,
    totalSteps,
    createMacro,
    updateMacro,
    deleteMacro,
    updateSettings,
    exportMacros,
    importMacros,
  } = useMacroStore();

  const { activeType, activeName } = useAutomationStore();
  const isAutomationRunning = activeType !== 'NONE';
  const isRunning = activeType === 'MACRO';

  const [selectedId, setSelectedId] = useState<string | null>(macros[0]?.id || null);
  const [dialogMode, setDialogMode] = useState<'none' | 'new' | 'edit' | 'settings' | 'export' | 'import'>('none');

  // Form states for New / Edit
  const [formName, setFormName] = useState('');
  const [formDescription, setFormDescription] = useState('');
  const [formCommands, setFormCommands] = useState('');
  const [formError, setFormError] = useState('');

  // Settings states
  const [delayInput, setDelayInput] = useState(settings.commandDelayMs);
  const [confirmInput, setConfirmInput] = useState(settings.confirmBeforeRun);
  const [stepNumbersInput, setStepNumbersInput] = useState(settings.showStepNumbers);

  // Import / Export states
  const [importText, setImportText] = useState('');
  const [importStatus, setImportStatus] = useState<string | null>(null);
  const [exportText, setExportText] = useState('');

  const selectedMacro = macros.find((m) => m.id === selectedId);

  const handleOpenNew = () => {
    setFormName('');
    setFormDescription('');
    setFormCommands('');
    setFormError('');
    setDialogMode('new');
  };

  const handleOpenEdit = () => {
    if (!selectedMacro) return;
    setFormName(selectedMacro.name);
    setFormDescription(selectedMacro.description || '');
    setFormCommands(selectedMacro.commands.join('\n'));
    setFormError('');
    setDialogMode('edit');
  };

  const handleSaveForm = (e: React.FormEvent) => {
    e.preventDefault();
    setFormError('');

    if (dialogMode === 'new') {
      const res = createMacro({
        name: formName,
        description: formDescription,
        commands: formCommands,
      });
      if (!res.success) {
        setFormError(res.error || 'Failed to create macro.');
        return;
      }
      if (res.macro) {
        setSelectedId(res.macro.id);
      }
      setDialogMode('none');
    } else if (dialogMode === 'edit' && selectedMacro) {
      const res = updateMacro(selectedMacro.id, {
        name: formName,
        description: formDescription,
        commands: formCommands,
      });
      if (!res.success) {
        setFormError(res.error || 'Failed to update macro.');
        return;
      }
      setDialogMode('none');
    }
  };

  const handleDelete = () => {
    if (!selectedMacro) return;
    if (confirm(`Are you sure you want to delete macro "${selectedMacro.name}"?`)) {
      deleteMacro(selectedMacro.id);
      setSelectedId(null);
    }
  };

  const handleRun = () => {
    if (!selectedMacro || isAutomationRunning) return;
    if (settings.confirmBeforeRun) {
      if (!confirm(`Run macro "${selectedMacro.name}"?`)) return;
    }
    if (onRunMacro) {
      onRunMacro(selectedMacro.name);
    } else {
      void MacroExecutor.executeMacro(selectedMacro);
    }
  };

  const handleStop = () => {
    MacroExecutor.stop('User stopped macro from Macro Manager.');
  };

  const handleOpenSettings = () => {
    setDelayInput(settings.commandDelayMs);
    setConfirmInput(settings.confirmBeforeRun);
    setStepNumbersInput(settings.showStepNumbers);
    setDialogMode('settings');
  };

  const handleSaveSettings = (e: React.FormEvent) => {
    e.preventDefault();
    updateSettings({
      commandDelayMs: delayInput,
      confirmBeforeRun: confirmInput,
      showStepNumbers: stepNumbersInput,
    });
    setDialogMode('none');
  };

  const handleOpenExport = () => {
    setExportText(exportMacros(selectedMacro?.id));
    setDialogMode('export');
  };

  const handleOpenImport = () => {
    setImportText('');
    setImportStatus(null);
    setDialogMode('import');
  };

  const handleImportSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!importText.trim()) return;
    const res = importMacros(importText);
    if (res.errors.length > 0) {
      setImportStatus(`Import encountered errors:\n${res.errors.join('\n')}`);
    } else {
      setImportStatus(`Successfully imported ${res.imported} macro(s).`);
      setTimeout(() => {
        setDialogMode('none');
      }, 1200);
    }
  };

  return (
    <DialogWindow
      title="S.W.A.R.M. Macro Manager"
      onClose={onClose}
      initialWidth={620}
      initialHeight={420}
      minWidth={440}
      minHeight={280}
    >
        {/* RUNNING BANNER */}
        {isAutomationRunning && (
          <div
            style={{
              backgroundColor: '#ffffcc',
              border: '2px solid #808000',
              padding: '6px 10px',
              marginBottom: '8px',
              display: 'flex',
              justifyContent: 'space-between',
              alignItems: 'center',
            }}
          >
            <div>
              <strong style={{ color: '#800000' }}>{activeType} RUNNING:</strong>{' '}
              {activeName || activeMacroName}
              {isRunning ? ` (Step ${currentStep} of ${totalSteps})` : ''}
            </div>
            {isRunning && (
              <Win31Button type="button" onClick={handleStop} style={{ color: '#800000', fontWeight: 'bold' }}>
                STOP MACRO
              </Win31Button>
            )}
          </div>
        )}

        {/* MAIN TABLE */}
        <div
          style={{
            backgroundColor: '#ffffff',
            border: '2px solid',
            borderTopColor: '#000000',
            borderLeftColor: '#000000',
            borderRightColor: '#ffffff',
            borderBottomColor: '#ffffff',
            height: '180px',
            overflowY: 'auto',
            marginBottom: '10px',
          }}
        >
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: '13px', textAlign: 'left' }}>
            <thead>
              <tr style={{ backgroundColor: '#c0c0c0', borderBottom: '1px solid #808080' }}>
                <th style={{ padding: '4px 8px' }}>Name</th>
                <th style={{ padding: '4px 8px' }}>Commands</th>
                <th style={{ padding: '4px 8px' }}>Updated</th>
              </tr>
            </thead>
            <tbody>
              {macros.map((m) => {
                const isSelected = m.id === selectedId;
                return (
                  <tr
                    key={m.id}
                    onClick={() => setSelectedId(m.id)}
                    style={{
                      backgroundColor: isSelected ? '#000080' : 'transparent',
                      color: isSelected ? '#ffffff' : '#000000',
                      cursor: 'pointer',
                      userSelect: 'none',
                    }}
                  >
                    <td style={{ padding: '4px 8px', fontWeight: 'bold' }}>{m.name}</td>
                    <td style={{ padding: '4px 8px' }}>{m.commands.length}</td>
                    <td style={{ padding: '4px 8px' }}>{formatDate(m.updatedAt)}</td>
                  </tr>
                );
              })}
              {macros.length === 0 && (
                <tr>
                  <td colSpan={3} style={{ padding: '12px', textAlign: 'center', color: '#808080' }}>
                    No macros defined. Click [New] to create one.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>

        {/* PREVIEW OF SELECTED MACRO */}
        {selectedMacro && (
          <div
            style={{
              backgroundColor: '#f0f0f0',
              border: '1px solid #808080',
              padding: '6px 10px',
              marginBottom: '10px',
              maxHeight: '120px',
              overflowY: 'auto',
              fontSize: '12px',
            }}
          >
            <div>
              <strong>{selectedMacro.name}</strong>
              {selectedMacro.description && <span style={{ marginLeft: '10px', color: '#555' }}>— {selectedMacro.description}</span>}
            </div>
            <div style={{ marginTop: '4px', fontFamily: 'Courier New, monospace' }}>
              {selectedMacro.commands.map((cmd, i) => (
                <div key={i}>
                  {i + 1}. {cmd}
                </div>
              ))}
            </div>
          </div>
        )}

        {/* ACTIONS TOOLBAR */}
        <div style={{ display: 'flex', gap: '6px', flexWrap: 'wrap', justifyContent: 'space-between' }}>
          <div style={{ display: 'flex', gap: '6px', flexWrap: 'wrap' }}>
            <Win31Button type="button" onClick={handleRun} disabled={!selectedMacro || isAutomationRunning}>
              Run
            </Win31Button>
            <Win31Button type="button" onClick={handleOpenNew}>
              New
            </Win31Button>
            <Win31Button type="button" onClick={handleOpenEdit} disabled={!selectedMacro || isAutomationRunning}>
              Edit
            </Win31Button>
            <Win31Button type="button" onClick={handleDelete} disabled={!selectedMacro || isAutomationRunning}>
              Delete
            </Win31Button>
            <Win31Button type="button" onClick={handleOpenExport} disabled={!selectedMacro}>
              Export
            </Win31Button>
            <Win31Button type="button" onClick={handleOpenImport}>
              Import
            </Win31Button>
            <Win31Button type="button" onClick={handleOpenSettings}>
              Preferences
            </Win31Button>
          </div>
          <Win31Button type="button" onClick={onClose}>
            Close
          </Win31Button>
        </div>

        {/* SUB-DIALOG: NEW / EDIT */}
        {(dialogMode === 'new' || dialogMode === 'edit') && (
          <DialogWindow
            title={dialogMode === 'new' ? 'New Macro' : `Edit Macro: ${selectedMacro?.name}`}
            onClose={() => setDialogMode('none')}
            initialWidth={420}
            initialHeight={360}
            minWidth={380}
            minHeight={300}
          >
            <form onSubmit={handleSaveForm} style={{ padding: '12px' }}>
              {formError && (
                <div
                  style={{
                    backgroundColor: '#ffdddd',
                    border: '1px solid #cc0000',
                    color: '#880000',
                    padding: '6px',
                    marginBottom: '8px',
                    fontSize: '12px',
                    whiteSpace: 'pre-wrap',
                  }}
                >
                  {formError}
                </div>
              )}

              <div style={{ marginBottom: '8px' }}>
                <label style={{ display: 'block', fontSize: '12px', marginBottom: '2px', fontWeight: 'bold' }}>
                  Macro Name:
                </label>
                <input
                  className="win31-input"
                  style={{ width: '100%' }}
                  value={formName}
                  onChange={(e) => setFormName(e.target.value)}
                  placeholder="e.g. SCOUT"
                  maxLength={32}
                  required
                />
              </div>

              <div style={{ marginBottom: '8px' }}>
                <label style={{ display: 'block', fontSize: '12px', marginBottom: '2px' }}>Description:</label>
                <input
                  className="win31-input"
                  style={{ width: '100%' }}
                  value={formDescription}
                  onChange={(e) => setFormDescription(e.target.value)}
                  placeholder="Optional summary"
                />
              </div>

              <div style={{ marginBottom: '12px' }}>
                <label style={{ display: 'block', fontSize: '12px', marginBottom: '2px', fontWeight: 'bold' }}>
                  Commands (one per line, max 50):
                </label>
                <textarea
                  className="win31-input"
                  style={{ width: '100%', height: '120px', fontFamily: 'Courier New, monospace', fontSize: '12px' }}
                  value={formCommands}
                  onChange={(e) => setFormCommands(e.target.value)}
                  placeholder="dock&#10;status&#10;undock"
                  required
                />
              </div>

              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px' }}>
                <Win31Button type="submit">Save</Win31Button>
                <Win31Button type="button" onClick={() => setDialogMode('none')}>
                  Cancel
                </Win31Button>
              </div>
            </form>
          </DialogWindow>
        )}

        {/* SUB-DIALOG: SETTINGS */}
        {dialogMode === 'settings' && (
          <div
            style={{
              position: 'absolute',
              top: '50%',
              left: '50%',
              transform: 'translate(-50%, -50%)',
              backgroundColor: '#c0c0c0',
              border: '2px solid #ffffff',
              boxShadow: '4px 4px 10px rgba(0,0,0,0.5)',
              zIndex: 10000,
              width: '380px',
            }}
          >
            <div className="win31-titlebar">
              <span>Automation Preferences</span>
            </div>
            <form onSubmit={handleSaveSettings} style={{ padding: '12px' }}>
              <div style={{ marginBottom: '10px' }}>
                <label style={{ display: 'block', fontSize: '12px', marginBottom: '4px', fontWeight: 'bold' }}>
                  Command Delay (ms): {delayInput} ms
                </label>
                <input
                  type="range"
                  min={MIN_COMMAND_DELAY_MS}
                  max={MAX_COMMAND_DELAY_MS}
                  step={100}
                  value={delayInput}
                  onChange={(e) => setDelayInput(Number(e.target.value))}
                  style={{ width: '100%' }}
                />
                <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: '11px', color: '#555' }}>
                  <span>500 ms (Min)</span>
                  <span>1000 ms (Default)</span>
                  <span>5000 ms (Max)</span>
                </div>
              </div>

              <div style={{ marginBottom: '8px' }}>
                <label style={{ fontSize: '12px', display: 'flex', alignItems: 'center', gap: '6px' }}>
                  <input
                    type="checkbox"
                    checked={confirmInput}
                    onChange={(e) => setConfirmInput(e.target.checked)}
                  />
                  Confirm before running macros
                </label>
              </div>

              <div style={{ marginBottom: '8px' }}>
                <label style={{ fontSize: '12px', display: 'flex', alignItems: 'center', gap: '6px' }}>
                  <input
                    type="checkbox"
                    checked={stepNumbersInput}
                    onChange={(e) => setStepNumbersInput(e.target.checked)}
                  />
                  Show step numbers during execution
                </label>
              </div>

              <div style={{ marginBottom: '14px' }}>
                <label style={{ fontSize: '12px', display: 'flex', alignItems: 'center', gap: '6px', color: '#555' }}>
                  <input type="checkbox" checked={true} disabled />
                  Stop on first error (Mandatory in Phase 4)
                </label>
              </div>

              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px' }}>
                <Win31Button type="submit">Save</Win31Button>
                <Win31Button type="button" onClick={() => setDialogMode('none')}>
                  Cancel
                </Win31Button>
              </div>
            </form>
          </div>
        )}

        {/* SUB-DIALOG: EXPORT */}
        {dialogMode === 'export' && (
          <div
            style={{
              position: 'absolute',
              top: '50%',
              left: '50%',
              transform: 'translate(-50%, -50%)',
              backgroundColor: '#c0c0c0',
              border: '2px solid #ffffff',
              boxShadow: '4px 4px 10px rgba(0,0,0,0.5)',
              zIndex: 10000,
              width: '420px',
            }}
          >
            <div className="win31-titlebar">
              <span>Export Macro JSON</span>
            </div>
            <div style={{ padding: '12px' }}>
              <textarea
                readOnly
                className="win31-input"
                style={{ width: '100%', height: '140px', fontFamily: 'Courier New, monospace', fontSize: '11px' }}
                value={exportText}
              />
              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px', marginTop: '10px' }}>
                <Win31Button
                  type="button"
                  onClick={() => {
                    navigator.clipboard?.writeText(exportText);
                    alert('Copied macro JSON to clipboard.');
                  }}
                >
                  Copy to Clipboard
                </Win31Button>
                <Win31Button type="button" onClick={() => setDialogMode('none')}>
                  Close
                </Win31Button>
              </div>
            </div>
          </div>
        )}

        {/* SUB-DIALOG: IMPORT */}
        {dialogMode === 'import' && (
          <div
            style={{
              position: 'absolute',
              top: '50%',
              left: '50%',
              transform: 'translate(-50%, -50%)',
              backgroundColor: '#c0c0c0',
              border: '2px solid #ffffff',
              boxShadow: '4px 4px 10px rgba(0,0,0,0.5)',
              zIndex: 10000,
              width: '420px',
            }}
          >
            <div className="win31-titlebar">
              <span>Import Macro JSON</span>
            </div>
            <form onSubmit={handleImportSubmit} style={{ padding: '12px' }}>
              {importStatus && (
                <div
                  style={{
                    backgroundColor: '#eef',
                    border: '1px solid #008',
                    padding: '6px',
                    marginBottom: '8px',
                    fontSize: '12px',
                    whiteSpace: 'pre-wrap',
                  }}
                >
                  {importStatus}
                </div>
              )}
              <textarea
                className="win31-input"
                style={{ width: '100%', height: '140px', fontFamily: 'Courier New, monospace', fontSize: '11px' }}
                value={importText}
                onChange={(e) => setImportText(e.target.value)}
                placeholder='Paste macro JSON here, e.g.:&#10;{&#10;  "name": "refuel",&#10;  "commands": ["dock", "undock"]&#10;}'
                required
              />
              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px', marginTop: '10px' }}>
                <Win31Button type="submit">Import</Win31Button>
                <Win31Button type="button" onClick={() => setDialogMode('none')}>
                  Cancel
                </Win31Button>
              </div>
            </form>
          </div>
        )}
    </DialogWindow>
  );
}
