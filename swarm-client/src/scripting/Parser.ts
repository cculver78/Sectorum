import {
  Token,
  TokenType,
  Lexer,
} from './Lexer';
import type {
  Program,
  Statement,
  BlockStatement,
  LetStatement,
  AssignmentStatement,
  IfStatement,
  ForStatement,
  WhileStatement,
  PrintStatement,
  SleepStatement,
  CommandStatement,
  NotifyStatement,
  EventHandlerStatement,
  FunctionDeclaration,
  ReturnStatement,
  ImportStatement,
  NotificationSeverity,
  Expression,
  BinaryOperator,
  SourceLocation,
} from './Ast';

export class ParserError extends Error {
  constructor(
    message: string,
    public readonly line: number,
    public readonly column: number
  ) {
    super(`SCRIPT ERROR\nLine ${line}, Column ${column}:\n${message}`);
    this.name = 'ParserError';
  }
}

const BINARY_PRECEDENCE: Record<string, number> = {
  or: 1,
  and: 2,
  '==': 3,
  '!=': 3,
  '<': 4,
  '<=': 4,
  '>': 4,
  '>=': 4,
  '+': 5,
  '-': 5,
  '*': 6,
  '/': 6,
  '%': 6,
};

export class Parser {
  private tokens: Token[];
  private current = 0;

  constructor(tokens: Token[], private readonly sourceName = 'main') {
    this.tokens = tokens;
  }

  static parseSource(source: string, sourceName = 'main'): Program {
    const lexer = new Lexer(source);
    const tokens = lexer.tokenize();
    const parser = new Parser(tokens, sourceName);
    return parser.parseProgram();
  }

  private peek(): Token {
    return this.tokens[this.current] || { type: 'EOF', value: '', line: 0, column: 0 };
  }

  private peekNext(): Token {
    return this.tokens[this.current + 1] || { type: 'EOF', value: '', line: 0, column: 0 };
  }

  private isAtEnd(): boolean {
    return this.peek().type === 'EOF';
  }

  private advance(): Token {
    if (!this.isAtEnd()) this.current++;
    return this.tokens[this.current - 1];
  }

  private match(...types: TokenType[]): boolean {
    for (const type of types) {
      if (this.check(type)) {
        this.advance();
        return true;
      }
    }
    return false;
  }

  private check(type: TokenType): boolean {
    if (this.isAtEnd()) return type === 'EOF';
    return this.peek().type === type;
  }

  private consume(type: TokenType, message: string): Token {
    if (this.check(type)) return this.advance();
    const token = this.peek();
    throw new ParserError(message, token.line, token.column);
  }

  private skipStatementSeparators(): void {
    while (this.match('NEWLINE', 'SEMICOLON')) {
      // consume separators
    }
  }

  private loc(token: Token): SourceLocation {
    return { line: token.line, column: token.column, source: this.sourceName };
  }

  parseProgram(): Program {
    const startToken = this.peek();
    const body: Statement[] = [];

    this.skipStatementSeparators();

    while (!this.isAtEnd()) {
      body.push(this.parseStatement());
      this.skipStatementSeparators();
    }

    return {
      type: 'Program',
      body,
      loc: this.loc(startToken),
    };
  }

  private parseStatement(): Statement {
    const token = this.peek();

    // 1. LetStatement: let <name> = <expr>
    if (this.match('LET')) {
      return this.parseLetStatement(token);
    }

    // 2. Set/Assignment: set <name> = <expr>
    if (this.match('SET')) {
      return this.parseSetStatement(token);
    }

    // 3. StopStatement: stop
    if (this.match('STOP')) {
      return {
        type: 'StopStatement',
        loc: this.loc(token),
      };
    }

    // 4. IfStatement: if <test> { ... }
    if (this.match('IF')) {
      return this.parseIfStatement(token);
    }

    // 5. ForStatement: for <var> in <iterable> { ... }
    if (this.match('FOR')) {
      return this.parseForStatement(token);
    }

    // 6. WhileStatement: while <test> { ... }
    if (this.match('WHILE')) {
      return this.parseWhileStatement(token);
    }

    // 7. PrintStatement: print <expr>
    if (this.match('PRINT')) {
      return this.parsePrintStatement(token);
    }

    // 8. SleepStatement: sleep <expr>
    if (this.match('SLEEP')) {
      return this.parseSleepStatement(token);
    }

    // 9. NotifyStatement: notify [info|warning|critical] <expr>
    if (this.match('NOTIFY')) {
      return this.parseNotifyStatement(token);
    }

    // 10. EventHandlerStatement: on <eventName> [when <expr>] [cooldown <duration>] { ... }
    if (this.match('ON')) {
      return this.parseEventHandlerStatement(token);
    }

    // 11. FunctionDeclaration: function <name>(<params>) { ... }
    if (this.match('FUNCTION')) {
      return this.parseFunctionDeclaration(token);
    }

    // 12. ReturnStatement: return [<expr>]
    if (this.match('RETURN')) {
      return this.parseReturnStatement(token);
    }

    // 13. ImportStatement: import "<module>"
    if (this.match('IMPORT')) {
      return this.parseImportStatement(token);
    }

    // 14. BlockStatement: { ... }
    if (this.check('LBRACE')) {
      return this.parseBlockStatement();
    }

    // 12. Assignment without 'set': identifier = <expr>
    if (token.type === 'IDENTIFIER' && this.peekNext().type === 'ASSIGN') {
      const idToken = this.advance();
      this.advance(); // consume '='
      const val = this.parseExpression();
      return {
        type: 'AssignmentStatement',
        name: idToken.value,
        value: val,
        loc: this.loc(idToken),
      };
    }

    // 11. CommandStatement or ExpressionStatement
    if (token.type === 'IDENTIFIER') {
      // Calls such as sector() are expressions, even when their name matches a command.
      if (this.peekNext().type === 'LPAREN') {
        const expr = this.parseExpression();
        return {
          type: 'ExpressionStatement',
          expression: expr,
          loc: this.loc(token),
        };
      }

      // A bare identifier at statement position is command syntax. Keeping unknown
      // names as commands lets semantic validation reject them before execution
      // instead of treating them as late, undefined-variable failures.
      if (this.peekNext().type !== 'DOT') {
        return this.parseCommandStatement();
      }
    }

    // Default: Expression statement
    const expr = this.parseExpression();
    return {
      type: 'ExpressionStatement',
      expression: expr,
      loc: this.loc(token),
    };
  }

  private parseLetStatement(startToken: Token): LetStatement {
    const idToken = this.consume('IDENTIFIER', 'Expected variable name after "let".');
    this.consume('ASSIGN', `Expected "=" after variable name "${idToken.value}".`);
    const init = this.parseExpression();
    return {
      type: 'LetStatement',
      name: idToken.value,
      init,
      loc: this.loc(startToken),
    };
  }

  private parseSetStatement(startToken: Token): AssignmentStatement {
    const idToken = this.consume('IDENTIFIER', 'Expected variable name after "set".');
    this.consume('ASSIGN', `Expected "=" after variable name "${idToken.value}".`);
    const value = this.parseExpression();
    return {
      type: 'AssignmentStatement',
      name: idToken.value,
      value,
      loc: this.loc(startToken),
    };
  }

  private parseIfStatement(startToken: Token): IfStatement {
    const test = this.parseExpression();
    this.skipStatementSeparators();
    const consequent = this.parseBlockStatement();
    this.skipStatementSeparators();

    let alternate: BlockStatement | IfStatement | undefined;
    if (this.match('ELSE')) {
      this.skipStatementSeparators();
      if (this.match('IF')) {
        alternate = this.parseIfStatement(this.tokens[this.current - 1]);
      } else {
        alternate = this.parseBlockStatement();
      }
    }

    return {
      type: 'IfStatement',
      test,
      consequent,
      alternate,
      loc: this.loc(startToken),
    };
  }

  private parseForStatement(startToken: Token): ForStatement {
    const varToken = this.consume('IDENTIFIER', 'Expected loop variable name after "for".');
    this.consume('IN', `Expected "in" after variable "${varToken.value}".`);
    const iterable = this.parseExpression();
    this.skipStatementSeparators();
    const body = this.parseBlockStatement();

    return {
      type: 'ForStatement',
      variable: varToken.value,
      iterable,
      body,
      loc: this.loc(startToken),
    };
  }

  private parseWhileStatement(startToken: Token): WhileStatement {
    const test = this.parseExpression();
    this.skipStatementSeparators();
    const body = this.parseBlockStatement();

    return {
      type: 'WhileStatement',
      test,
      body,
      loc: this.loc(startToken),
    };
  }

  private parsePrintStatement(startToken: Token): PrintStatement {
    const expr = this.parseExpression();
    return {
      type: 'PrintStatement',
      expression: expr,
      loc: this.loc(startToken),
    };
  }

  private parseSleepStatement(startToken: Token): SleepStatement {
    const durationExpr = this.parseExpression();
    return {
      type: 'SleepStatement',
      durationExpr,
      loc: this.loc(startToken),
    };
  }

  private parseNotifyStatement(startToken: Token): NotifyStatement {
    let severity: NotificationSeverity = 'info';
    if (this.match('INFO')) {
      severity = 'info';
    } else if (this.match('WARNING')) {
      severity = 'warning';
    } else if (this.match('CRITICAL')) {
      severity = 'critical';
    }

    const message = this.parseExpression();
    return {
      type: 'NotifyStatement',
      severity,
      message,
      loc: this.loc(startToken),
    };
  }

  private parseEventHandlerStatement(startToken: Token): EventHandlerStatement {
    this.skipStatementSeparators();
    let eventName = '';
    if (this.check('IDENTIFIER')) {
      eventName = this.advance().value;
    } else {
      throw new ParserError('Expected event name after "on".', this.peek().line, this.peek().column);
    }

    let condition: Expression | undefined;
    let cooldownMs: number | undefined;

    while (true) {
      this.skipStatementSeparators();
      if (this.match('WHEN')) {
        this.skipStatementSeparators();
        condition = this.parseExpression();
      } else if (this.match('COOLDOWN')) {
        this.skipStatementSeparators();
        const cdToken = this.consume('NUMBER', 'Expected duration or number after "cooldown".');
        cooldownMs = parseFloat(cdToken.value);
      } else {
        break;
      }
    }

    this.skipStatementSeparators();
    const body = this.parseBlockStatement();

    return {
      type: 'EventHandlerStatement',
      eventName,
      condition,
      cooldownMs,
      body,
      loc: this.loc(startToken),
    };
  }

  private parseFunctionDeclaration(startToken: Token): FunctionDeclaration {
    const idToken = this.consume('IDENTIFIER', 'Expected function name after "function".');
    this.consume('LPAREN', `Expected "(" after function name "${idToken.value}".`);
    const params: string[] = [];
    if (!this.check('RPAREN')) {
      do {
        this.skipStatementSeparators();
        if (this.check('RPAREN')) break;
        const paramToken = this.consume('IDENTIFIER', 'Expected parameter name in function declaration.');
        params.push(paramToken.value);
        this.skipStatementSeparators();
      } while (this.match('COMMA'));
    }
    this.consume('RPAREN', 'Expected ")" after function parameter list.');
    this.skipStatementSeparators();
    const body = this.parseBlockStatement();
    return {
      type: 'FunctionDeclaration',
      name: idToken.value,
      params,
      body,
      loc: this.loc(startToken),
    };
  }

  private parseReturnStatement(startToken: Token): ReturnStatement {
    if (this.check('NEWLINE') || this.check('SEMICOLON') || this.check('RBRACE') || this.isAtEnd()) {
      return {
        type: 'ReturnStatement',
        loc: this.loc(startToken),
      };
    }
    const argument = this.parseExpression();
    return {
      type: 'ReturnStatement',
      argument,
      loc: this.loc(startToken),
    };
  }

  private parseImportStatement(startToken: Token): ImportStatement {
    let moduleName = '';
    if (this.check('STRING')) {
      const strToken = this.advance();
      moduleName = strToken.value;
    } else if (this.check('IDENTIFIER')) {
      const idToken = this.advance();
      moduleName = idToken.value;
    } else {
      throw new ParserError('Expected module name string or identifier after "import".', startToken.line, startToken.column);
    }
    return {
      type: 'ImportStatement',
      moduleName,
      loc: this.loc(startToken),
    };
  }

  private parseBlockStatement(): BlockStatement {
    const openBrace = this.consume('LBRACE', 'Expected "{" to start block.');
    const body: Statement[] = [];

    this.skipStatementSeparators();

    while (!this.check('RBRACE') && !this.isAtEnd()) {
      body.push(this.parseStatement());
      this.skipStatementSeparators();
    }

    this.consume('RBRACE', 'Expected "}" after block.');

    return {
      type: 'BlockStatement',
      body,
      loc: this.loc(openBrace),
    };
  }

  private parseCommandStatement(): CommandStatement {
    const cmdToken = this.advance();
    const command = cmdToken.value;
    const args: Expression[] = [];

    // Parse command arguments until end of line / separator / EOF / block end
    while (
      !this.isAtEnd() &&
      !this.check('NEWLINE') &&
      !this.check('SEMICOLON') &&
      !this.check('RBRACE')
    ) {
      // In a command, identifiers (e.g. 'fuel', 'max', 'destination') or literals are parsed as arguments
      const arg = this.parsePrimaryOrUnary();
      args.push(arg);
    }

    return {
      type: 'CommandStatement',
      command,
      args,
      loc: this.loc(cmdToken),
    };
  }

  // ==================== EXPRESSION PARSING ====================

  parseExpression(): Expression {
    return this.parseBinaryExpression(1);
  }

  private parseBinaryExpression(minPrecedence: number): Expression {
    let left = this.parseUnary();

    while (true) {
      const opToken = this.peek();
      const opStr = opToken.value.toLowerCase();
      const precedence = BINARY_PRECEDENCE[opStr];

      if (precedence === undefined || precedence < minPrecedence) {
        break;
      }

      this.advance(); // consume operator
      const right = this.parseBinaryExpression(precedence + 1);

      left = {
        type: 'BinaryExpression',
        operator: opStr as BinaryOperator,
        left,
        right,
        loc: left.loc,
      };
    }

    return left;
  }

  private parseUnary(): Expression {
    const token = this.peek();

    if (this.match('MINUS')) {
      const argument = this.parseUnary();
      return {
        type: 'UnaryExpression',
        operator: '-',
        argument,
        loc: this.loc(token),
      };
    }

    if (this.match('NOT')) {
      const argument = this.parseUnary();
      return {
        type: 'UnaryExpression',
        operator: 'not',
        argument,
        loc: this.loc(token),
      };
    }

    return this.parsePostfix();
  }

  private parsePostfix(): Expression {
    let expr = this.parsePrimary();

    while (true) {
      if (this.match('DOT')) {
        const propToken = this.consume('IDENTIFIER', 'Expected property name after "."');
        expr = {
          type: 'PropertyAccessExpression',
          object: expr,
          property: propToken.value,
          loc: expr.loc,
        };
      } else if (this.match('LBRACKET')) {
        const indexExpr = this.parseExpression();
        this.consume('RBRACKET', 'Expected "]" after index expression.');
        expr = {
          type: 'IndexAccessExpression',
          object: expr,
          index: indexExpr,
          loc: expr.loc,
        };
      } else {
        break;
      }
    }

    return expr;
  }

  private parsePrimaryOrUnary(): Expression {
    return this.parseUnary();
  }

  private parsePrimary(): Expression {
    const token = this.peek();

    if (this.match('NUMBER')) {
      return {
        type: 'NumberLiteral',
        value: Number(token.value),
        loc: this.loc(token),
      };
    }

    if (this.match('STRING')) {
      return {
        type: 'StringLiteral',
        value: token.value,
        loc: this.loc(token),
      };
    }

    if (this.match('TRUE')) {
      return {
        type: 'BooleanLiteral',
        value: true,
        loc: this.loc(token),
      };
    }

    if (this.match('FALSE')) {
      return {
        type: 'BooleanLiteral',
        value: false,
        loc: this.loc(token),
      };
    }

    if (this.match('NULL')) {
      return {
        type: 'NullLiteral',
        value: null,
        loc: this.loc(token),
      };
    }

    if (this.match('LBRACKET')) {
      const elements: Expression[] = [];
      if (!this.check('RBRACKET')) {
        do {
          this.skipStatementSeparators();
          elements.push(this.parseExpression());
          this.skipStatementSeparators();
        } while (this.match('COMMA'));
      }
      this.consume('RBRACKET', 'Expected "]" after list elements.');
      return {
        type: 'ListLiteral',
        elements,
        loc: this.loc(token),
      };
    }

    if (this.match('LPAREN')) {
      const expr = this.parseExpression();
      this.consume('RPAREN', 'Expected ")" after expression.');
      return expr;
    }

    if (this.match('IDENTIFIER')) {
      const name = token.value;
      // Function call: name(arg1, arg2)
      if (this.match('LPAREN')) {
        const args: Expression[] = [];
        if (!this.check('RPAREN')) {
          do {
            this.skipStatementSeparators();
            args.push(this.parseExpression());
            this.skipStatementSeparators();
          } while (this.match('COMMA'));
        }
        this.consume('RPAREN', `Expected ")" after arguments in call to "${name}".`);
        return {
          type: 'CallExpression',
          callee: name,
          args,
          loc: this.loc(token),
        };
      }

      return {
        type: 'Identifier',
        name,
        loc: this.loc(token),
      };
    }

    throw new ParserError(`Unexpected token: "${token.value || token.type}"`, token.line, token.column);
  }
}
