export type TokenType =
  | 'NUMBER'
  | 'STRING'
  | 'IDENTIFIER'
  // Keywords
  | 'LET'
  | 'SET'
  | 'IF'
  | 'ELSE'
  | 'FOR'
  | 'IN'
  | 'WHILE'
  | 'PRINT'
  | 'SLEEP'
  | 'STOP'
  | 'AND'
  | 'OR'
  | 'NOT'
  | 'TRUE'
  | 'FALSE'
  | 'NULL'
  | 'ON'
  | 'WHEN'
  | 'COOLDOWN'
  | 'NOTIFY'
  | 'INFO'
  | 'WARNING'
  | 'CRITICAL'
  | 'FUNCTION'
  | 'RETURN'
  | 'IMPORT'
  // Operators
  | 'PLUS'
  | 'MINUS'
  | 'STAR'
  | 'SLASH'
  | 'PERCENT'
  | 'ASSIGN'
  | 'EQ'
  | 'NEQ'
  | 'LT'
  | 'LTE'
  | 'GT'
  | 'GTE'
  // Punctuation
  | 'LPAREN'
  | 'RPAREN'
  | 'LBRACE'
  | 'RBRACE'
  | 'LBRACKET'
  | 'RBRACKET'
  | 'DOT'
  | 'COMMA'
  | 'SEMICOLON'
  | 'NEWLINE'
  | 'EOF';

export interface Token {
  type: TokenType;
  value: string;
  line: number;
  column: number;
}

export class LexerError extends Error {
  constructor(
    message: string,
    public readonly line: number,
    public readonly column: number
  ) {
    super(`SCRIPT ERROR\nLine ${line}, Column ${column}:\n${message}`);
    this.name = 'LexerError';
  }
}

const KEYWORDS: Record<string, TokenType> = {
  let: 'LET',
  set: 'SET',
  if: 'IF',
  else: 'ELSE',
  for: 'FOR',
  in: 'IN',
  while: 'WHILE',
  print: 'PRINT',
  sleep: 'SLEEP',
  stop: 'STOP',
  and: 'AND',
  or: 'OR',
  not: 'NOT',
  true: 'TRUE',
  false: 'FALSE',
  null: 'NULL',
  on: 'ON',
  when: 'WHEN',
  cooldown: 'COOLDOWN',
  notify: 'NOTIFY',
  info: 'INFO',
  warning: 'WARNING',
  critical: 'CRITICAL',
  function: 'FUNCTION',
  return: 'RETURN',
  import: 'IMPORT',
};

export class Lexer {
  private pos = 0;
  private line = 1;
  private column = 1;
  private readonly length: number;

  constructor(private readonly source: string) {
    this.length = source.length;
  }

  private peek(offset = 0): string {
    const idx = this.pos + offset;
    if (idx >= this.length) return '';
    return this.source[idx];
  }

  private advance(): string {
    if (this.pos >= this.length) return '';
    const ch = this.source[this.pos++];
    if (ch === '\n') {
      this.line++;
      this.column = 1;
    } else {
      this.column++;
    }
    return ch;
  }

  tokenize(): Token[] {
    const tokens: Token[] = [];

    while (this.pos < this.length) {
      const ch = this.peek();

      // Skip whitespace (except newlines)
      if (ch === ' ' || ch === '\t' || ch === '\r') {
        this.advance();
        continue;
      }

      // Newlines
      if (ch === '\n') {
        const startLine = this.line;
        const startCol = this.column;
        this.advance();
        // Collapse multiple adjacent newlines
        while (this.peek() === '\n' || this.peek() === '\r' || this.peek() === ' ' || this.peek() === '\t') {
          if (this.peek() === '\n') {
            this.advance();
          } else {
            this.advance();
          }
        }
        tokens.push({ type: 'NEWLINE', value: '\n', line: startLine, column: startCol });
        continue;
      }

      // Comments: # or //
      if (ch === '#' || (ch === '/' && this.peek(1) === '/')) {
        while (this.pos < this.length && this.peek() !== '\n') {
          this.advance();
        }
        continue;
      }

      const tokenLine = this.line;
      const tokenCol = this.column;

      // Numbers (integers, floats, time literals e.g. 1000, 1.5, 500ms, 1s)
      if (this.isDigit(ch) || (ch === '.' && this.isDigit(this.peek(1)))) {
        let numStr = '';
        let hasDot = false;

        while (this.pos < this.length) {
          const c = this.peek();
          if (this.isDigit(c)) {
            numStr += this.advance();
          } else if (c === '.' && !hasDot && this.isDigit(this.peek(1))) {
            hasDot = true;
            numStr += this.advance();
          } else {
            break;
          }
        }

        // Check for time suffix (e.g. 1s, 500ms, 2.5s)
        if (this.peek() === 'm' && this.peek(1) === 's') {
          this.advance(); // m
          this.advance(); // s
          const ms = parseFloat(numStr);
          tokens.push({ type: 'NUMBER', value: String(ms), line: tokenLine, column: tokenCol });
          continue;
        } else if (this.peek() === 's' && !this.isAlphaNumeric(this.peek(1))) {
          this.advance(); // s
          const ms = parseFloat(numStr) * 1000;
          tokens.push({ type: 'NUMBER', value: String(ms), line: tokenLine, column: tokenCol });
          continue;
        }

        tokens.push({ type: 'NUMBER', value: numStr, line: tokenLine, column: tokenCol });
        continue;
      }

      // Strings (double quoted "...")
      if (ch === '"' || ch === "'") {
        const quote = this.advance();
        let str = '';
        let closed = false;

        while (this.pos < this.length) {
          const c = this.peek();
          if (c === quote) {
            this.advance();
            closed = true;
            break;
          }
          if (c === '\n') {
            throw new LexerError('Unterminated string literal.', tokenLine, tokenCol);
          }
          if (c === '\\') {
            this.advance();
            const esc = this.advance();
            if (esc === 'n') str += '\n';
            else if (esc === 't') str += '\t';
            else if (esc === 'r') str += '\r';
            else if (esc === '\\') str += '\\';
            else if (esc === quote) str += quote;
            else str += esc;
          } else {
            str += this.advance();
          }
        }

        if (!closed) {
          throw new LexerError('Unterminated string literal.', tokenLine, tokenCol);
        }

        tokens.push({ type: 'STRING', value: str, line: tokenLine, column: tokenCol });
        continue;
      }

      // Two-character operators
      if (ch === '=' && this.peek(1) === '=') {
        this.advance();
        this.advance();
        tokens.push({ type: 'EQ', value: '==', line: tokenLine, column: tokenCol });
        continue;
      }
      if (ch === '!' && this.peek(1) === '=') {
        this.advance();
        this.advance();
        tokens.push({ type: 'NEQ', value: '!=', line: tokenLine, column: tokenCol });
        continue;
      }
      if (ch === '<' && this.peek(1) === '=') {
        this.advance();
        this.advance();
        tokens.push({ type: 'LTE', value: '<=', line: tokenLine, column: tokenCol });
        continue;
      }
      if (ch === '>' && this.peek(1) === '=') {
        this.advance();
        this.advance();
        tokens.push({ type: 'GTE', value: '>=', line: tokenLine, column: tokenCol });
        continue;
      }
      if (ch === '&' && this.peek(1) === '&') {
        this.advance();
        this.advance();
        tokens.push({ type: 'AND', value: 'and', line: tokenLine, column: tokenCol });
        continue;
      }
      if (ch === '|' && this.peek(1) === '|') {
        this.advance();
        this.advance();
        tokens.push({ type: 'OR', value: 'or', line: tokenLine, column: tokenCol });
        continue;
      }

      // Single-character operators & delimiters
      switch (ch) {
        case '+':
          this.advance();
          tokens.push({ type: 'PLUS', value: '+', line: tokenLine, column: tokenCol });
          continue;
        case '-':
          this.advance();
          tokens.push({ type: 'MINUS', value: '-', line: tokenLine, column: tokenCol });
          continue;
        case '*':
          this.advance();
          tokens.push({ type: 'STAR', value: '*', line: tokenLine, column: tokenCol });
          continue;
        case '/':
          this.advance();
          tokens.push({ type: 'SLASH', value: '/', line: tokenLine, column: tokenCol });
          continue;
        case '%':
          this.advance();
          tokens.push({ type: 'PERCENT', value: '%', line: tokenLine, column: tokenCol });
          continue;
        case '=':
          this.advance();
          tokens.push({ type: 'ASSIGN', value: '=', line: tokenLine, column: tokenCol });
          continue;
        case '<':
          this.advance();
          tokens.push({ type: 'LT', value: '<', line: tokenLine, column: tokenCol });
          continue;
        case '>':
          this.advance();
          tokens.push({ type: 'GT', value: '>', line: tokenLine, column: tokenCol });
          continue;
        case '!':
          this.advance();
          tokens.push({ type: 'NOT', value: 'not', line: tokenLine, column: tokenCol });
          continue;
        case '(':
          this.advance();
          tokens.push({ type: 'LPAREN', value: '(', line: tokenLine, column: tokenCol });
          continue;
        case ')':
          this.advance();
          tokens.push({ type: 'RPAREN', value: ')', line: tokenLine, column: tokenCol });
          continue;
        case '{':
          this.advance();
          tokens.push({ type: 'LBRACE', value: '{', line: tokenLine, column: tokenCol });
          continue;
        case '}':
          this.advance();
          tokens.push({ type: 'RBRACE', value: '}', line: tokenLine, column: tokenCol });
          continue;
        case '[':
          this.advance();
          tokens.push({ type: 'LBRACKET', value: '[', line: tokenLine, column: tokenCol });
          continue;
        case ']':
          this.advance();
          tokens.push({ type: 'RBRACKET', value: ']', line: tokenLine, column: tokenCol });
          continue;
        case '.':
          this.advance();
          tokens.push({ type: 'DOT', value: '.', line: tokenLine, column: tokenCol });
          continue;
        case ',':
          this.advance();
          tokens.push({ type: 'COMMA', value: ',', line: tokenLine, column: tokenCol });
          continue;
        case ';':
          this.advance();
          tokens.push({ type: 'SEMICOLON', value: ';', line: tokenLine, column: tokenCol });
          continue;
      }

      // Identifiers and Keywords
      if (this.isAlpha(ch)) {
        let ident = '';
        while (this.pos < this.length && this.isAlphaNumeric(this.peek())) {
          ident += this.advance();
        }

        const lower = ident.toLowerCase();
        const kwType = KEYWORDS[lower];
        if (kwType) {
          tokens.push({ type: kwType, value: lower, line: tokenLine, column: tokenCol });
        } else {
          tokens.push({ type: 'IDENTIFIER', value: ident, line: tokenLine, column: tokenCol });
        }
        continue;
      }

      throw new LexerError(`Unexpected character: "${ch}"`, tokenLine, tokenCol);
    }

    tokens.push({ type: 'EOF', value: '', line: this.line, column: this.column });
    return tokens;
  }

  private isDigit(ch: string): boolean {
    return ch >= '0' && ch <= '9';
  }

  private isAlpha(ch: string): boolean {
    return (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || ch === '_';
  }

  private isAlphaNumeric(ch: string): boolean {
    return this.isAlpha(ch) || this.isDigit(ch);
  }
}
