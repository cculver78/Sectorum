import { describe, it, expect } from 'vitest';
import { Lexer } from './Lexer';
import { Parser } from './Parser';
import { ScriptValidator } from './ScriptValidator';
import { EventHandlerStatement, NotifyStatement } from './Ast';

describe('Event Scripting & Validation', () => {
  describe('Lexer', () => {
    it('tokenizes event keywords correctly', () => {
      const source = 'on cargoChanged when event.commodity == "fuel" cooldown 15s { notify warning "Low fuel" }';
      const lexer = new Lexer(source);
      const tokens = lexer.tokenize();

      const types = tokens.map((t) => t.type);
      expect(types).toContain('ON');
      expect(types).toContain('WHEN');
      expect(types).toContain('COOLDOWN');
      expect(types).toContain('NOTIFY');
      expect(types).toContain('WARNING');
    });
  });

  describe('Parser', () => {
    it('parses on event handler statement with when and cooldown', () => {
      const source = 'on cargoChanged when event.current <= 10 cooldown 20s {\n  notify critical "Fuel critical!"\n}';
      const program = Parser.parseSource(source);

      expect(program.body).toHaveLength(1);
      const handler = program.body[0] as EventHandlerStatement;
      expect(handler.type).toBe('EventHandlerStatement');
      expect(handler.eventName).toBe('cargoChanged');
      expect(handler.cooldownMs).toBe(20000);
      expect(handler.condition).not.toBeNull();
      expect(handler.body.body).toHaveLength(1);

      const notify = handler.body.body[0] as NotifyStatement;
      expect(notify.type).toBe('NotifyStatement');
      expect(notify.severity).toBe('critical');
    });
  });

  describe('ScriptValidator', () => {
    it('accepts valid event handlers and safe automation commands', () => {
      const source = `
        let alertThreshold = 20
        on cargoChanged when event.commodity == "fuel" and event.current < alertThreshold cooldown 10s {
          notify warning "Fuel is low"
        }
        on docked cooldown 5s {
          buy "fuel" 50
        }
      `;
      const program = Parser.parseSource(source);
      const val = ScriptValidator.validate(program);

      expect(val.valid).toBe(true);
      expect(val.handlerCount).toBe(2);
    });

    it('rejects top-level commands in event scripts', () => {
      const source = `
        print "Top level command"
        on docked {
          buy "fuel" 10
        }
      `;
      const program = Parser.parseSource(source);
      const val = ScriptValidator.validate(program);

      expect(val.valid).toBe(false);
      expect(val.error).toContain('Top-level commands and flow control are not permitted');
    });

    it('rejects mutation commands inside NOTIFICATION_ONLY handlers', () => {
      const source = `
        on hostileDetected {
          warp 5
        }
      `;
      const program = Parser.parseSource(source);
      const val = ScriptValidator.validate(program);

      expect(val.valid).toBe(false);
      expect(val.error).toContain('is notification only');
    });

    it('rejects invalid property access on event object', () => {
      const source = `
        on cargoChanged {
          print event.invalidProperty
        }
      `;
      const program = Parser.parseSource(source);
      const val = ScriptValidator.validate(program);

      expect(val.valid).toBe(false);
      expect(val.error).toContain('Property "invalidProperty" is not available on event cargoChanged');
    });

    it('enforces minimum cooldown requirements per event', () => {
      const source = `
        on cargoChanged cooldown 100ms {
          notify info "cargo"
        }
      `;
      const program = Parser.parseSource(source);
      const val = ScriptValidator.validate(program);

      expect(val.valid).toBe(false);
      expect(val.error).toContain('is below minimum');
    });

    it('strictly forbids combat PvP commands in event handlers', () => {
      const source = `
        on hostileDetected {
          attack
        }
      `;
      const program = Parser.parseSource(source);
      const val = ScriptValidator.validate(program);

      expect(val.valid).toBe(false);
      expect(val.error).toContain('is not permitted in scripts');
    });
  });
});
