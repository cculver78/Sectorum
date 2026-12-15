import { describe, expect, it } from 'vitest';
import { funDecrypt, hashPassword } from '../api/crypto';

describe('Flutter-compatible authentication crypto', () => {
  it('decrypts a fixed FunEncryption fixture', () => {
    expect(funDecrypt('3%2510752108')).toBe('hi');
    expect(funDecrypt('malformed')).toBe('malformed');
  });

  it('hashes password plus decrypted seed with SHA-1', async () => {
    await expect(hashPassword('password', 'abc')).resolves.toBe('963c8b37b3615f3c7f88cbb0f6becff1ffe726f4');
  });
});
