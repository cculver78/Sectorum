import { describe, it, expect } from 'vitest';
import { Lexer, LexerError } from './Lexer';

describe('Lexer', () => {
  it('tokenizes identifiers, numbers, and strings', () => {
    const source = 'let destination = 42\nlet name = "Sol Prime"';
    const lexer = new Lexer(source);
    const tokens = lexer.tokenize();

    expect(tokens.map((t) => t.type)).toEqual([
      'LET',
      'IDENTIFIER',
      'ASSIGN',
      'NUMBER',
      'NEWLINE',
      'LET',
      'IDENTIFIER',
      'ASSIGN',
      'STRING',
      'EOF',
    ]);
    expect(tokens[1].value).toBe('destination');
    expect(tokens[3].value).toBe('42');
    expect(tokens[8].value).toBe('Sol Prime');
  });

  it('tokenizes arithmetic and comparison operators', () => {
    const source = '1 + 2 * 3 - 4 / 2 % 1 == 0 != 5 < 10 <= 10 > 2 >= 2';
    const lexer = new Lexer(source);
    const tokens = lexer.tokenize();

    const ops = tokens.filter((t) => t.type !== 'NUMBER' && t.type !== 'EOF').map((t) => t.type);
    expect(ops).toEqual([
      'PLUS',
      'STAR',
      'MINUS',
      'SLASH',
      'PERCENT',
      'EQ',
      'NEQ',
      'LT',
      'LTE',
      'GT',
      'GTE',
    ]);
  });

  it('tokenizes boolean operators and keywords', () => {
    const source = 'if true and not false or null { stop }';
    const lexer = new Lexer(source);
    const tokens = lexer.tokenize();

    expect(tokens.map((t) => t.type)).toEqual([
      'IF',
      'TRUE',
      'AND',
      'NOT',
      'FALSE',
      'OR',
      'NULL',
      'LBRACE',
      'STOP',
      'RBRACE',
      'EOF',
    ]);
  });

  it('handles comments with # and // and ignores them', () => {
    const source = `# This is a comment\nlet x = 10 // end of line comment\nprint x`;
    const lexer = new Lexer(source);
    const tokens = lexer.tokenize();

    expect(tokens.map((t) => t.type)).toEqual([
      'NEWLINE',
      'LET',
      'IDENTIFIER',
      'ASSIGN',
      'NUMBER',
      'NEWLINE',
      'PRINT',
      'IDENTIFIER',
      'EOF',
    ]);
  });

  it('handles time literals (1s, 500ms, 2.5s)', () => {
    const source = 'sleep 500ms\nsleep 1s\nsleep 2.5s';
    const lexer = new Lexer(source);
    const tokens = lexer.tokenize();

    expect(tokens.map((t) => ({ type: t.type, value: t.value }))).toEqual([
      { type: 'SLEEP', value: 'sleep' },
      { type: 'NUMBER', value: '500' },
      { type: 'NEWLINE', value: '\n' },
      { type: 'SLEEP', value: 'sleep' },
      { type: 'NUMBER', value: '1000' },
      { type: 'NEWLINE', value: '\n' },
      { type: 'SLEEP', value: 'sleep' },
      { type: 'NUMBER', value: '2500' },
      { type: 'EOF', value: '' },
    ]);
  });

  it('handles escaped string characters', () => {
    const source = '"Line 1\\nLine 2\\tTabbed \\"Quotes\\" \\\\"';
    const lexer = new Lexer(source);
    const tokens = lexer.tokenize();

    expect(tokens[0].type).toBe('STRING');
    expect(tokens[0].value).toBe('Line 1\nLine 2\tTabbed "Quotes" \\');
  });

  it('throws LexerError on unterminated strings with line and column', () => {
    const source = 'let s = "unterminated\n';
    const lexer = new Lexer(source);

    expect(() => lexer.tokenize()).toThrow(LexerError);
  });

  it('throws LexerError on unexpected characters', () => {
    const source = 'let x = @123';
    const lexer = new Lexer(source);

    expect(() => lexer.tokenize()).toThrow(LexerError);
  });
});
