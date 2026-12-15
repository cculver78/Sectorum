/**
 * Decodes the Sectorum server's character-encoding format.
 *
 * The server encodes special characters as:
 *   - `__QT__`           → `"`
 *   - `S__<charCode>__E` → `String.fromCharCode(<charCode>)`
 *
 * Common examples:
 *   - `S__44__E`   → `,`  (comma)
 *   - `S__46__E`   → `.`  (period)
 *   - `S__10__E`   → `\n` (newline)
 *   - `S__45__E`   → `-`  (hyphen)
 *   - `S__8217__E` → `'`  (right single quote)
 */
export function strongUnescape(value: string): string {
  return value
    .replace(/__QT__/g, '"')
    .replace(/S__(\d+)__E/g, (_match, code: string) => {
      const characterCode = Number(code);
      return Number.isFinite(characterCode) ? String.fromCharCode(characterCode) : _match;
    });
}
