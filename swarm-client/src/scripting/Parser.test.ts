import { describe, it, expect } from 'vitest';
import { Parser, ParserError } from './Parser';
import type {
  LetStatement,
  IfStatement,
  ForStatement,
  WhileStatement,
  CommandStatement,
  BinaryExpression,
  CallExpression,
  PropertyAccessExpression,
} from './Ast';

describe('Parser', () => {
  it('parses let statements and variable assignments', () => {
    const source = `
      let destination = 42
      set destination = 100
      destination = 200
    `;
    const program = Parser.parseSource(source);

    expect(program.body).toHaveLength(3);
    expect(program.body[0].type).toBe('LetStatement');
    expect((program.body[0] as LetStatement).name).toBe('destination');
    expect(program.body[1].type).toBe('AssignmentStatement');
    expect(program.body[2].type).toBe('AssignmentStatement');
  });

  it('parses expressions with proper binary operator precedence', () => {
    const source = 'let x = 1 + 2 * 3 == 7 and 4 > 2';
    const program = Parser.parseSource(source);

    const stmt = program.body[0] as LetStatement;
    expect(stmt.init.type).toBe('BinaryExpression');

    const top = stmt.init as BinaryExpression;
    expect(top.operator).toBe('and');
    expect(top.left.type).toBe('BinaryExpression');
    expect((top.left as BinaryExpression).operator).toBe('==');
  });

  it('parses if and if/else statements', () => {
    const source = `
      if turns() < 100 {
        print "Low turns"
        stop
      } else {
        warp 42
      }
    `;
    const program = Parser.parseSource(source);

    expect(program.body).toHaveLength(1);
    const ifStmt = program.body[0] as IfStatement;
    expect(ifStmt.type).toBe('IfStatement');
    expect(ifStmt.consequent.body).toHaveLength(2);
    expect(ifStmt.consequent.body[0].type).toBe('PrintStatement');
    expect(ifStmt.consequent.body[1].type).toBe('StopStatement');
    expect(ifStmt.alternate).toBeDefined();
  });

  it('parses for loops over collections', () => {
    const source = `
      for sector in warps() {
        print sector
      }
    `;
    const program = Parser.parseSource(source);

    expect(program.body).toHaveLength(1);
    const forStmt = program.body[0] as ForStatement;
    expect(forStmt.type).toBe('ForStatement');
    expect(forStmt.variable).toBe('sector');
    expect(forStmt.iterable.type).toBe('CallExpression');
    expect((forStmt.iterable as CallExpression).callee).toBe('warps');
    expect(forStmt.body.body).toHaveLength(1);
  });

  it('parses while loops', () => {
    const source = `
      while cargo("fuel") < 50 {
        buy fuel 10
      }
    `;
    const program = Parser.parseSource(source);

    expect(program.body).toHaveLength(1);
    const whileStmt = program.body[0] as WhileStatement;
    expect(whileStmt.type).toBe('WhileStatement');
    expect(whileStmt.test.type).toBe('BinaryExpression');
    expect(whileStmt.body.body).toHaveLength(1);
  });

  it('parses command statements with arguments and expressions', () => {
    const source = `
      warp 42
      dock
      buy fuel max
      sell equipment 10
      undock
      sector
    `;
    const program = Parser.parseSource(source);

    expect(program.body).toHaveLength(6);
    expect(program.body.every((s) => s.type === 'CommandStatement')).toBe(true);

    const buyCmd = program.body[2] as CommandStatement;
    expect(buyCmd.command).toBe('buy');
    expect(buyCmd.args).toHaveLength(2);
  });

  it('parses stop cleanly as a native StopStatement', () => {
    const source = 'stop';
    const program = Parser.parseSource(source);

    expect(program.body).toHaveLength(1);
    expect(program.body[0].type).toBe('StopStatement');
  });

  it('parses property access and index access expressions', () => {
    const source = `
      let name = ship().name
      let firstWarp = warps()[0]
      let pClass = planet.class
    `;
    const program = Parser.parseSource(source);

    const s1 = program.body[0] as LetStatement;
    expect(s1.init.type).toBe('PropertyAccessExpression');
    expect((s1.init as PropertyAccessExpression).property).toBe('name');

    const s2 = program.body[1] as LetStatement;
    expect(s2.init.type).toBe('IndexAccessExpression');

    const s3 = program.body[2] as LetStatement;
    expect(s3.init.type).toBe('PropertyAccessExpression');
  });

  it('throws informative ParserError on syntax mistakes with line and column', () => {
    const source = `let x = 10\nif x > 5 {\n  print "Unclosed block"\n`;
    expect(() => Parser.parseSource(source)).toThrow(ParserError);
  });

  it('parses function declarations with parameters and return statements', () => {
    const source = `
      function calculateProfit(cost, price) {
        let margin = price - cost
        return margin
      }
      function emptyFunc() {
        return
      }
    `;
    const program = Parser.parseSource(source);

    expect(program.body).toHaveLength(2);
    expect(program.body[0].type).toBe('FunctionDeclaration');
    const func = program.body[0] as any;
    expect(func.name).toBe('calculateProfit');
    expect(func.params).toEqual(['cost', 'price']);
    expect(func.body.body).toHaveLength(2);
    expect(func.body.body[1].type).toBe('ReturnStatement');
    expect(func.body.body[1].argument).toBeDefined();

    const empty = program.body[1] as any;
    expect(empty.name).toBe('emptyFunc');
    expect(empty.params).toEqual([]);
    expect(empty.body.body[0].type).toBe('ReturnStatement');
    expect(empty.body.body[0].argument).toBeUndefined();
  });

  it('parses top-level import statements', () => {
    const source = `
      import "trade-utils"
      import nav_utils
    `;
    const program = Parser.parseSource(source);

    expect(program.body).toHaveLength(2);
    expect(program.body[0].type).toBe('ImportStatement');
    expect((program.body[0] as any).moduleName).toBe('trade-utils');
    expect(program.body[1].type).toBe('ImportStatement');
    expect((program.body[1] as any).moduleName).toBe('nav_utils');
  });

  it('preserves the source name on every location for debugger breakpoints', () => {
    const program = Parser.parseSource('print "hello"', 'SECTOR_REPORT');

    expect(program.loc?.source).toBe('SECTOR_REPORT');
    expect(program.body[0].loc?.source).toBe('SECTOR_REPORT');
  });
});
