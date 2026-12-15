import { describe, it, expect } from 'vitest';
import { Parser } from './Parser';
import { ScriptValidator } from './ScriptValidator';

describe('ScriptValidator', () => {
  const validator = new ScriptValidator();

  it('validates correct script AST without issues', () => {
    const source = `
      let fuel = cargo("fuel")
      if fuel < 20 {
        dock
        buy fuel max
        undock
      } else {
        print "Fuel adequate"
      }
    `;
    const program = Parser.parseSource(source);
    const result = validator.validate(program);

    expect(result.valid).toBe(true);
    expect(result.issues).toHaveLength(0);
  });

  it('rejects PvP command attack with clear error', () => {
    const source = `
      warp 42
      attack 100
    `;
    const program = Parser.parseSource(source);
    const result = validator.validate(program);

    expect(result.valid).toBe(false);
    expect(result.error).toContain('ATTACK is not permitted in scripts');
  });

  it('rejects PvP command raid with clear error', () => {
    const source = `
      raid 100
    `;
    const program = Parser.parseSource(source);
    const result = validator.validate(program);

    expect(result.valid).toBe(false);
    expect(result.error).toContain('RAID is not permitted in scripts');
  });

  it('rejects macro management and script management console commands inside scripts', () => {
    const source = `
      macro run scout
    `;
    const program = Parser.parseSource(source);
    const result = validator.validate(program);

    expect(result.valid).toBe(false);
    expect(result.error).toContain('cannot be executed from a script');
  });

  it('accepts language StopStatement without rejecting', () => {
    const source = `
      if turns() < 10 {
        print "Low turns"
        stop
      }
    `;
    const program = Parser.parseSource(source);
    const result = validator.validate(program);

    expect(result.valid).toBe(true);
  });

  it('rejects unknown functions', () => {
    const source = `
      let data = getEverythingInGalaxy()
    `;
    const program = Parser.parseSource(source);
    const result = validator.validate(program);

    expect(result.valid).toBe(false);
    expect(result.error).toContain('Unknown function "getEverythingInGalaxy"');
  });

  it('rejects unknown bare commands during pre-flight validation', () => {
    const program = Parser.parseSource('warp 42\nbogus command');
    const result = validator.validate(program);

    expect(result.valid).toBe(false);
    expect(result.error).toContain('Unknown command "bogus"');
  });

  it('rejects nesting depth exceeding limit 10', () => {
    let deep = 'print "deep"';
    for (let i = 0; i < 11; i++) {
      deep = `if true { ${deep} }`;
    }
    const program = Parser.parseSource(deep);
    const result = validator.validate(program);

    expect(result.valid).toBe(false);
    expect(result.error).toContain('maximum nested block depth');
  });

  it('validates user-defined functions and allows calling them in scripts', () => {
    const source = `
      function calcTax(amount, rate) {
        let tax = amount * rate
        return tax
      }
      let bill = calcTax(100, 0.1)
      print bill
    `;
    const program = Parser.parseSource(source);
    const result = validator.validate(program);

    expect(result.valid).toBe(true);
    expect(result.functions).toContain('calcTax');
  });

  it('rejects return statement outside function bodies', () => {
    const source = `
      let x = 10
      return x
    `;
    const program = Parser.parseSource(source);
    const result = validator.validate(program);

    expect(result.valid).toBe(false);
    expect(result.error).toContain('The "return" statement can only be used inside a function body');
  });

  it('rejects nested imports inside blocks, conditionals, or functions', () => {
    const source = `
      if true {
        import "nav-utils"
      }
    `;
    const program = Parser.parseSource(source);
    const result = validator.validate(program);

    expect(result.valid).toBe(false);
    expect(result.error).toContain('Import statements must be placed at the top level');
  });

  it('detects and rejects direct and indirect recursion cycles', () => {
    const directSource = `
      function factorial(n) {
        if n <= 1 { return 1 }
        return n * factorial(n - 1)
      }
    `;
    const directProg = Parser.parseSource(directSource);
    const directRes = validator.validate(directProg);
    expect(directRes.valid).toBe(false);
    expect(directRes.error).toContain('Recursion detected');

    const indirectSource = `
      function alpha(x) {
        return beta(x)
      }
      function beta(y) {
        return gamma(y)
      }
      function gamma(z) {
        return alpha(z)
      }
    `;
    const indirectProg = Parser.parseSource(indirectSource);
    const indirectRes = validator.validate(indirectProg);
    expect(indirectRes.valid).toBe(false);
    expect(indirectRes.error).toContain('Recursion detected');
  });

  it('rejects indirect mutations when NOTIFICATION_ONLY event calls function A -> module function B -> buy fuel max', () => {
    const moduleSource = `
      function performRefuel() {
        dock
        buy fuel max
        undock
      }
    `;
    const moduleProg = Parser.parseSource(moduleSource);

    const scriptSource = `
      import "refuel-module"

      function helper() {
        performRefuel()
      }

      on attacked {
        notify warning "Under attack"
        helper()
      }
    `;
    const scriptProg = Parser.parseSource(scriptSource);

    const scriptValidator = new ScriptValidator({
      moduleResolver: (name) => (name === 'refuel-module' ? moduleProg : null),
    });

    const result = scriptValidator.validate(scriptProg);
    expect(result.valid).toBe(false);
    expect(result.error).toContain('notification only');
    expect(result.error).toContain('performs gameplay mutations and cannot be called here');
  });
});
