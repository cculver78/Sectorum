import { useState } from 'react';
import { DialogWindow } from '../../components/DialogWindow';
import { useHistoryStore, SourceSnapshot } from '../../state/useHistoryStore';
import { UnifiedDiffViewer } from './UnifiedDiffViewer';

interface VersionHistoryDialogProps {
  targetId: string;
  targetName: string;
  currentSource: string;
  onRestore: (restoredSource: string) => void;
  onClose: () => void;
}

export function VersionHistoryDialog({
  targetId,
  targetName,
  currentSource,
  onRestore,
  onClose,
}: VersionHistoryDialogProps) {
  const snapshots = useHistoryStore((state) => state.getSnapshots(targetId));
  const [selectedSnapshotId, setSelectedSnapshotId] = useState<string | null>(
    snapshots.length > 0 ? snapshots[snapshots.length - 1].id : null,
  );

  const selectedSnapshot: SourceSnapshot | undefined = snapshots.find((s) => s.id === selectedSnapshotId);

  const handleRestore = () => {
    if (selectedSnapshot) {
      onRestore(selectedSnapshot.source);
      onClose();
    }
  };

  return (
    <DialogWindow
      title={`Version History — ${targetName}`}
      onClose={onClose}
      initialWidth={760}
      initialHeight={500}
      minWidth={540}
      minHeight={340}
    >
      <div style={{ display: 'flex', flexDirection: 'column', height: '100%', gap: '8px' }}>
        <div style={{ flex: 1, display: 'flex', gap: '8px', overflow: 'hidden' }}>
          {/* Snapshots List */}
          <div
            style={{
              width: '240px',
              border: '2px solid #808080',
              backgroundColor: '#ffffff',
              display: 'flex',
              flexDirection: 'column',
              flexShrink: 0,
            }}
          >
            <div style={{ padding: '4px', backgroundColor: '#f0f0f0', borderBottom: '1px solid #808080', fontWeight: 'bold', fontSize: '11px' }}>
              Snapshots ({snapshots.length}/20)
            </div>
            <div style={{ flex: 1, overflowY: 'auto', padding: '2px' }}>
              {snapshots.length === 0 ? (
                <div style={{ padding: '12px', color: '#808080', fontSize: '11px', textAlign: 'center', fontStyle: 'italic' }}>
                  No previous snapshots saved. Snapshots are recorded automatically upon each save when changes occur.
                </div>
              ) : (
                snapshots.map((snap, idx) => {
                  const isSelected = snap.id === selectedSnapshotId;
                  const dateStr = new Date(snap.timestamp).toLocaleString();
                  return (
                    <div
                      key={snap.id}
                      onClick={() => setSelectedSnapshotId(snap.id)}
                      style={{
                        padding: '4px 6px',
                        cursor: 'pointer',
                        fontSize: '11px',
                        backgroundColor: isSelected ? '#000080' : 'transparent',
                        color: isSelected ? '#ffffff' : '#000000',
                        borderBottom: '1px dotted #cccccc',
                      }}
                    >
                      <div style={{ fontWeight: 'bold' }}>
                        Version {idx + 1} {snap.label ? `— ${snap.label}` : ''}
                      </div>
                      <div style={{ fontSize: '10px', opacity: 0.8 }}>{dateStr}</div>
                    </div>
                  );
                })
              )}
            </div>
          </div>

          {/* Diff Preview Pane */}
          <div style={{ flex: 1, display: 'flex', flexDirection: 'column', overflow: 'hidden' }}>
            {selectedSnapshot ? (
              <UnifiedDiffViewer
                oldText={selectedSnapshot.source}
                newText={currentSource}
                oldLabel={`Selected Version (${new Date(selectedSnapshot.timestamp).toLocaleTimeString()})`}
                newLabel="Current Editor Content"
              />
            ) : (
              <div style={{ flex: 1, border: '1px solid #808080', backgroundColor: '#000000', display: 'flex', alignItems: 'center', justifyContent: 'center', color: '#808080' }}>
                Select a version snapshot on the left to preview diff.
              </div>
            )}
          </div>
        </div>

        {/* Footer Actions */}
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', borderTop: '1px solid #808080', paddingTop: '4px' }}>
          <span style={{ fontSize: '11px', color: '#555555' }}>
            Restoring replaces current editor buffer. You can still undo or re-save.
          </span>
          <div style={{ display: 'flex', gap: '4px' }}>
            <button
              type="button"
              className="win31-button"
              onClick={handleRestore}
              disabled={!selectedSnapshot}
              style={{ fontWeight: 'bold' }}
            >
              Restore This Version
            </button>
            <button type="button" className="win31-button" onClick={onClose}>
              Close
            </button>
          </div>
        </div>
      </div>
    </DialogWindow>
  );
}
