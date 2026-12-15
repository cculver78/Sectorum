export type DiagnosticSeverity = 'error' | 'warning' | 'info';

export interface ScriptDiagnostic {
  severity: DiagnosticSeverity;
  code: string;
  message: string;
  source?: string;
  line: number;
  column: number;
  endLine?: number;
  endColumn?: number;
  hint?: string;
}

export function levenshteinDistance(a: string, b: string): number {
  const an = a.length;
  const bn = b.length;
  if (an === 0) return bn;
  if (bn === 0) return an;

  const matrix = Array.from({ length: bn + 1 }, (_, i) => [i]);
  for (let j = 0; j <= an; j++) {
    matrix[0][j] = j;
  }

  for (let i = 1; i <= bn; i++) {
    for (let j = 1; j <= an; j++) {
      if (b.charAt(i - 1).toLowerCase() === a.charAt(j - 1).toLowerCase()) {
        matrix[i][j] = matrix[i - 1][j - 1];
      } else {
        matrix[i][j] = Math.min(
          matrix[i - 1][j - 1] + 1, // substitution
          matrix[i][j - 1] + 1,     // insertion
          matrix[i - 1][j] + 1,     // deletion
        );
      }
    }
  }

  return matrix[bn][an];
}

export function didYouMean(target: string, candidates: string[], maxDistance = 2): string | null {
  const targetLower = target.toLowerCase();
  let closest: string | null = null;
  let minDistance = maxDistance + 1;

  for (const candidate of candidates) {
    const dist = levenshteinDistance(targetLower, candidate.toLowerCase());
    if (dist < minDistance) {
      minDistance = dist;
      closest = candidate;
    }
  }

  return closest;
}

export function formatDiagnostic(diagnostic: ScriptDiagnostic): string {
  const location = `Line ${diagnostic.line}, Column ${diagnostic.column}`;
  const prefix = diagnostic.severity.toUpperCase();
  let text = `[${prefix}] ${diagnostic.code} (${location}): ${diagnostic.message}`;
  if (diagnostic.hint) {
    text += `\nHint: ${diagnostic.hint}`;
  }
  return text;
}
