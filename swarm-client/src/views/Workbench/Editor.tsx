import React, { useRef, useState, useMemo } from 'react';
import { useDebuggerStore } from '../../state/useDebuggerStore';
import { BUILTIN_NAMES } from '../../scripting/Builtins';
import { EVENT_NAMES } from '../../events/EventPolicy';
import { COMMAND_DEFINITIONS } from '../../parser/commandRegistry';

interface EditorProps {
  source: string;
  sourceName: string;
  onChange: (newSource: string) => void;
  onSave?: () => void;
  activeLine?: number | null;
  readOnly?: boolean;
  extraCompletions?: string[];
}

const KEYWORDS = [
  'let', 'set', 'if', 'else', 'for', 'in', 'while', 'print', 'sleep',
  'stop', 'and', 'or', 'not', 'true', 'false', 'null', 'on', 'when',
  'cooldown', 'notify', 'info', 'warning', 'critical', 'function',
  'return', 'import'
];

export function Editor({
  source,
  sourceName,
  onChange,
  onSave,
  activeLine,
  readOnly = false,
  extraCompletions = [],
}: EditorProps) {
  const textareaRef = useRef<HTMLTextAreaElement | null>(null);
  const gutterRef = useRef<HTMLDivElement | null>(null);

  const breakpoints = useDebuggerStore((state) => state.breakpoints);
  const toggleBreakpoint = useDebuggerStore((state) => state.toggleBreakpoint);

  // Autocomplete state
  const [autocompleteOpen, setAutocompleteOpen] = useState(false);
  const [autocompletePrefix, setAutocompletePrefix] = useState('');
  const [autocompleteIndex, setAutocompleteIndex] = useState(0);

  // Find & Replace state
  const [findOpen, setFindOpen] = useState(false);
  const [findQuery, setFindQuery] = useState('');
  const [replaceQuery, setReplaceQuery] = useState('');
  const [matchCase, setMatchCase] = useState(false);

  const lines = useMemo(() => source.split('\n'), [source]);

  // Autocomplete candidate list
  const allCompletions = useMemo(() => {
    const commands = Object.keys(COMMAND_DEFINITIONS);
    return Array.from(
      new Set([
        ...KEYWORDS,
        ...BUILTIN_NAMES,
        ...EVENT_NAMES,
        ...commands,
        ...extraCompletions,
      ]),
    ).sort();
  }, [extraCompletions]);

  const filteredCompletions = useMemo(() => {
    if (!autocompletePrefix) return [];
    const prefix = matchCase ? autocompletePrefix : autocompletePrefix.toLowerCase();
    return allCompletions.filter((c) => {
      const candidate = matchCase ? c : c.toLowerCase();
      return candidate.startsWith(prefix) && candidate !== prefix;
    }).slice(0, 10);
  }, [allCompletions, autocompletePrefix, matchCase]);

  // Sync scrolling between textarea and gutter
  const handleScroll = () => {
    if (textareaRef.current && gutterRef.current) {
      gutterRef.current.scrollTop = textareaRef.current.scrollTop;
    }
  };

  const handleKeyDown = (e: React.KeyboardEvent<HTMLTextAreaElement>) => {
    // Autocomplete navigation
    if (autocompleteOpen && filteredCompletions.length > 0) {
      if (e.key === 'ArrowDown') {
        e.preventDefault();
        setAutocompleteIndex((prev) => (prev + 1) % filteredCompletions.length);
        return;
      }
      if (e.key === 'ArrowUp') {
        e.preventDefault();
        setAutocompleteIndex((prev) => (prev - 1 + filteredCompletions.length) % filteredCompletions.length);
        return;
      }
      if (e.key === 'Enter' || e.key === 'Tab') {
        e.preventDefault();
        applyCompletion(filteredCompletions[autocompleteIndex]);
        return;
      }
      if (e.key === 'Escape') {
        e.preventDefault();
        setAutocompleteOpen(false);
        return;
      }
    }

    // Ctrl+S / Cmd+S -> Save
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 's') {
      e.preventDefault();
      if (onSave) onSave();
      return;
    }

    // Ctrl+F -> Find
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'f') {
      e.preventDefault();
      setFindOpen((prev) => !prev);
      return;
    }

    // Tab key -> 2 spaces indentation
    if (e.key === 'Tab') {
      e.preventDefault();
      if (!textareaRef.current) return;
      const start = textareaRef.current.selectionStart;
      const end = textareaRef.current.selectionEnd;
      const newSource = source.substring(0, start) + '  ' + source.substring(end);
      onChange(newSource);
      setTimeout(() => {
        if (textareaRef.current) {
          textareaRef.current.selectionStart = textareaRef.current.selectionEnd = start + 2;
        }
      }, 0);
      return;
    }

    // Ctrl+/ -> Comment Toggle
    if ((e.ctrlKey || e.metaKey) && e.key === '/') {
      e.preventDefault();
      toggleComment();
      return;
    }
  };

  const toggleComment = () => {
    if (!textareaRef.current) return;
    const start = textareaRef.current.selectionStart;
    const end = textareaRef.current.selectionEnd;

    const lineStart = source.lastIndexOf('\n', start - 1) + 1;
    let lineEnd = source.indexOf('\n', end);
    if (lineEnd === -1) lineEnd = source.length;

    const selectedBlock = source.substring(lineStart, lineEnd);
    const blockLines = selectedBlock.split('\n');

    const allCommented = blockLines.every((l) => l.trimStart().startsWith('#'));
    const newLines = blockLines.map((l) => {
      if (allCommented) {
        return l.replace(/^(\s*)#\s?/, '$1');
      } else {
        return l.replace(/^(\s*)(.*)/, '$1# $2');
      }
    });

    const replaced = newLines.join('\n');
    const newSource = source.substring(0, lineStart) + replaced + source.substring(lineEnd);
    onChange(newSource);
  };

  const handleChange = (e: React.ChangeEvent<HTMLTextAreaElement>) => {
    const val = e.target.value;
    onChange(val);

    // Detect word at cursor for autocomplete
    const cursor = e.target.selectionStart;
    const beforeCursor = val.slice(0, cursor);
    const match = beforeCursor.match(/[a-zA-Z_][a-zA-Z0-9_-]*$/);
    if (match && match[0].length >= 2) {
      setAutocompletePrefix(match[0]);
      setAutocompleteIndex(0);
      setAutocompleteOpen(true);
    } else {
      setAutocompleteOpen(false);
    }
  };

  const applyCompletion = (completion: string) => {
    if (!textareaRef.current) return;
    const cursor = textareaRef.current.selectionStart;
    const beforeCursor = source.slice(0, cursor);
    const afterCursor = source.slice(cursor);
    const match = beforeCursor.match(/[a-zA-Z_][a-zA-Z0-9_-]*$/);
    if (!match) return;

    const startPos = cursor - match[0].length;
    const newSource = source.slice(0, startPos) + completion + afterCursor;
    onChange(newSource);
    setAutocompleteOpen(false);

    setTimeout(() => {
      if (textareaRef.current) {
        const nextPos = startPos + completion.length;
        textareaRef.current.selectionStart = textareaRef.current.selectionEnd = nextPos;
        textareaRef.current.focus();
      }
    }, 0);
  };

  // Find & Replace actions
  const handleFindNext = () => {
    if (!findQuery || !textareaRef.current) return;
    const currentPos = textareaRef.current.selectionEnd;
    const src = matchCase ? source : source.toLowerCase();
    const query = matchCase ? findQuery : findQuery.toLowerCase();

    let nextPos = src.indexOf(query, currentPos);
    if (nextPos === -1) {
      nextPos = src.indexOf(query, 0); // wrap around
    }

    if (nextPos !== -1) {
      textareaRef.current.focus();
      textareaRef.current.selectionStart = nextPos;
      textareaRef.current.selectionEnd = nextPos + findQuery.length;
    }
  };

  const handleReplaceCurrent = () => {
    if (!findQuery || !textareaRef.current) return;
    const start = textareaRef.current.selectionStart;
    const end = textareaRef.current.selectionEnd;
    const selected = source.substring(start, end);

    const matches = matchCase
      ? selected === findQuery
      : selected.toLowerCase() === findQuery.toLowerCase();

    if (matches) {
      const newSource = source.substring(0, start) + replaceQuery + source.substring(end);
      onChange(newSource);
      setTimeout(() => handleFindNext(), 0);
    } else {
      handleFindNext();
    }
  };

  const handleReplaceAll = () => {
    if (!findQuery) return;
    const flags = matchCase ? 'g' : 'gi';
    const regex = new RegExp(findQuery.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'), flags);
    const newSource = source.replace(regex, replaceQuery);
    onChange(newSource);
  };

  return (
    <div
      className="swarm-workbench-editor"
      style={{
        display: 'flex',
        flexDirection: 'column',
        height: '100%',
        position: 'relative',
        backgroundColor: '#000000',
        color: '#c0c0c0',
        fontFamily: '"Courier New", monospace',
        fontSize: '13px',
        overflow: 'hidden',
        border: '2px solid #808080',
      }}
    >
      {/* Floating Find & Replace Bar */}
      {findOpen && (
        <div
          style={{
            position: 'absolute',
            top: 4,
            right: 20,
            zIndex: 100,
            backgroundColor: 'var(--win-surface, #c0c0c0)',
            color: '#000000',
            border: '2px solid var(--win-border-darker, #000000)',
            padding: '6px 8px',
            display: 'flex',
            flexDirection: 'column',
            gap: '4px',
            boxShadow: '2px 2px 0 #000000',
            fontSize: '11px',
            fontFamily: '"MS Sans Serif", sans-serif',
          }}
        >
          <div style={{ display: 'flex', gap: '4px', alignItems: 'center' }}>
            <span style={{ width: '50px' }}>Find:</span>
            <input
              type="text"
              className="win31-input"
              value={findQuery}
              onChange={(e) => setFindQuery(e.target.value)}
              onKeyDown={(e) => e.key === 'Enter' && handleFindNext()}
              style={{ width: '140px', fontSize: '11px', padding: '1px 3px' }}
              placeholder="Search..."
              autoFocus
            />
            <button type="button" className="win31-button" onClick={handleFindNext} style={{ padding: '1px 6px' }}>
              Next
            </button>
            <button type="button" className="win31-button" onClick={() => setFindOpen(false)} style={{ padding: '1px 4px' }}>
              ✕
            </button>
          </div>
          <div style={{ display: 'flex', gap: '4px', alignItems: 'center' }}>
            <span style={{ width: '50px' }}>Replace:</span>
            <input
              type="text"
              className="win31-input"
              value={replaceQuery}
              onChange={(e) => setReplaceQuery(e.target.value)}
              style={{ width: '140px', fontSize: '11px', padding: '1px 3px' }}
              placeholder="Replace with..."
            />
            <button type="button" className="win31-button" onClick={handleReplaceCurrent} style={{ padding: '1px 6px' }}>
              Replace
            </button>
            <button type="button" className="win31-button" onClick={handleReplaceAll} style={{ padding: '1px 6px' }}>
              All
            </button>
          </div>
          <div style={{ display: 'flex', gap: '8px', alignItems: 'center', marginTop: '2px' }}>
            <label style={{ display: 'flex', alignItems: 'center', gap: '4px', cursor: 'pointer' }}>
              <input
                type="checkbox"
                checked={matchCase}
                onChange={(e) => setMatchCase(e.target.checked)}
              />
              Match Case
            </label>
          </div>
        </div>
      )}

      {/* Main Editor Body (Gutter + Textarea) */}
      <div style={{ display: 'flex', flex: 1, height: '100%', overflow: 'hidden' }}>
        {/* Line Number & Breakpoint Gutter */}
        <div
          ref={gutterRef}
          style={{
            width: '46px',
            backgroundColor: '#1a1a1a',
            color: '#808080',
            userSelect: 'none',
            overflowY: 'hidden',
            textAlign: 'right',
            paddingRight: '6px',
            paddingTop: '4px',
            lineHeight: '18px',
            borderRight: '1px solid #333333',
            flexShrink: 0,
          }}
        >
          {lines.map((_, index) => {
            const lineNum = index + 1;
            const isBreakpoint = Object.values(breakpoints).some(
              (bp) => bp.source === sourceName && bp.line === lineNum && bp.enabled,
            );
            const isActive = activeLine === lineNum;

            return (
              <div
                key={lineNum}
                onClick={() => toggleBreakpoint(sourceName, lineNum)}
                title={`Toggle breakpoint at line ${lineNum}`}
                style={{
                  height: '18px',
                  cursor: 'pointer',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'space-between',
                  paddingLeft: '4px',
                  backgroundColor: isActive ? '#3b3b00' : 'transparent',
                }}
              >
                <span style={{ width: '10px', fontSize: '10px', color: '#ff3333', textAlign: 'center' }}>
                  {isBreakpoint ? '●' : isActive ? '▶' : ''}
                </span>
                <span style={{ color: isActive ? '#ffff55' : '#808080', fontSize: '11px' }}>
                  {lineNum}
                </span>
              </div>
            );
          })}
        </div>

        {/* Text Area */}
        <div style={{ position: 'relative', flex: 1, height: '100%' }}>
          <textarea
            ref={textareaRef}
            value={source}
            onChange={handleChange}
            onKeyDown={handleKeyDown}
            onScroll={handleScroll}
            readOnly={readOnly}
            spellCheck={false}
            style={{
              width: '100%',
              height: '100%',
              backgroundColor: '#000000',
              color: '#00ff66',
              fontFamily: 'inherit',
              fontSize: 'inherit',
              lineHeight: '18px',
              padding: '4px 8px',
              border: 'none',
              outline: 'none',
              resize: 'none',
              whiteSpace: 'pre',
              overflowWrap: 'normal',
              overflowX: 'auto',
              tabSize: 2,
            }}
          />

          {/* Autocomplete Popup */}
          {autocompleteOpen && filteredCompletions.length > 0 && (
            <div
              style={{
                position: 'absolute',
                bottom: 10,
                left: 10,
                backgroundColor: '#ffffff',
                color: '#000000',
                border: '2px solid #000080',
                boxShadow: '2px 2px 0 #000000',
                zIndex: 200,
                maxHeight: '160px',
                overflowY: 'auto',
                fontSize: '12px',
                fontFamily: '"MS Sans Serif", monospace',
                minWidth: '160px',
              }}
            >
              <div style={{ backgroundColor: '#000080', color: '#ffffff', padding: '2px 4px', fontSize: '10px', fontWeight: 'bold' }}>
                Suggestions (Enter / Tab)
              </div>
              {filteredCompletions.map((item, idx) => (
                <div
                  key={item}
                  onClick={() => applyCompletion(item)}
                  style={{
                    padding: '2px 6px',
                    cursor: 'pointer',
                    backgroundColor: idx === autocompleteIndex ? '#000080' : '#ffffff',
                    color: idx === autocompleteIndex ? '#ffffff' : '#000000',
                  }}
                >
                  {item}
                </div>
              ))}
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
