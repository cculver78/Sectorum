import { CallFrame } from '../../scripting/ScriptRuntime';

interface CallStackPaneProps {
  callStack: CallFrame[];
  onSelectFrame?: (frame: CallFrame) => void;
  selectedFrameId?: string;
}

export function CallStackPane({ callStack, onSelectFrame, selectedFrameId }: CallStackPaneProps) {
  return (
    <div
      style={{
        height: '100%',
        overflowY: 'auto',
        fontFamily: '"MS Sans Serif", monospace',
        fontSize: '11px',
        backgroundColor: '#ffffff',
        color: '#000000',
        padding: '4px',
      }}
    >
      <div style={{ paddingBottom: '4px', borderBottom: '1px solid #c0c0c0', color: '#666666' }}>
        Call Stack ({callStack.length} frame{callStack.length === 1 ? '' : 's'})
      </div>

      {callStack.length === 0 ? (
        <div style={{ padding: '8px', color: '#808080', textAlign: 'center', fontStyle: 'italic' }}>
          No active call frames (Script paused at top-level or idle).
        </div>
      ) : (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '2px', marginTop: '4px' }}>
          {callStack.map((frame, index) => {
            const isSelected = selectedFrameId === frame.id || (!selectedFrameId && index === callStack.length - 1);
            return (
              <div
                key={frame.id}
                onClick={() => onSelectFrame && onSelectFrame(frame)}
                style={{
                  padding: '3px 6px',
                  cursor: 'pointer',
                  backgroundColor: isSelected ? '#000080' : '#f5f5f5',
                  color: isSelected ? '#ffffff' : '#000000',
                  border: '1px solid #c0c0c0',
                  display: 'flex',
                  justifyContent: 'space-between',
                  alignItems: 'center',
                }}
              >
                <span style={{ fontWeight: 'bold' }}>
                  {index + 1}. {frame.name}()
                </span>
                <span style={{ fontSize: '10px', opacity: 0.85 }}>
                  {frame.source}:{frame.line}
                </span>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}
