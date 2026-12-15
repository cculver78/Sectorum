import { ScriptDiagnostic } from '../../scripting/Diagnostics';

interface DiagnosticsPaneProps {
  diagnostics: ScriptDiagnostic[];
  onSelectDiagnostic?: (diag: ScriptDiagnostic) => void;
}

export function DiagnosticsPane({ diagnostics, onSelectDiagnostic }: DiagnosticsPaneProps) {
  const errors = diagnostics.filter((d) => d.severity === 'error');
  const warnings = diagnostics.filter((d) => d.severity === 'warning');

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
      <div style={{ paddingBottom: '4px', borderBottom: '1px solid #c0c0c0', color: '#666666', display: 'flex', gap: '8px' }}>
        <span>Diagnostics:</span>
        <span style={{ color: errors.length > 0 ? '#cc0000' : '#008800', fontWeight: 'bold' }}>
          {errors.length} Error{errors.length === 1 ? '' : 's'}
        </span>
        <span style={{ color: warnings.length > 0 ? '#cc6600' : '#666666' }}>
          {warnings.length} Warning{warnings.length === 1 ? '' : 's'}
        </span>
      </div>

      {diagnostics.length === 0 ? (
        <div style={{ padding: '12px', color: '#008800', textAlign: 'center', fontWeight: 'bold' }}>
          ✓ No diagnostic issues. Script AST passed semantic validation.
        </div>
      ) : (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '4px', marginTop: '4px' }}>
          {diagnostics.map((diag, index) => {
            const isErr = diag.severity === 'error';
            return (
              <div
                key={`${diag.code}_${index}`}
                onClick={() => onSelectDiagnostic && onSelectDiagnostic(diag)}
                style={{
                  padding: '4px 6px',
                  cursor: 'pointer',
                  border: isErr ? '1px solid #ff9999' : '1px solid #ffcc66',
                  backgroundColor: isErr ? '#fff0f0' : '#fffbf0',
                  borderRadius: '2px',
                }}
              >
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                  <span style={{ fontWeight: 'bold', color: isErr ? '#cc0000' : '#cc6600' }}>
                    {isErr ? '❌' : '⚠️'} {diag.code}
                  </span>
                  <span style={{ fontSize: '10px', color: '#666666' }}>
                    Line {diag.line}, Col {diag.column}
                  </span>
                </div>
                <div style={{ marginTop: '2px', whiteSpace: 'pre-wrap', color: '#222222' }}>
                  {diag.message}
                </div>
                {diag.hint && (
                  <div style={{ marginTop: '2px', fontSize: '10px', color: '#000080', fontStyle: 'italic' }}>
                    💡 {diag.hint}
                  </div>
                )}
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}
