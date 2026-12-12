// GENERAL addresses an existing unclassified portfolio; other values are persisted classifications.
export type ScoreClassification = string;
export function normalizeScoreClassification(value: string): ScoreClassification | null {
  const normalized = value.trim().replace(/[^a-z0-9]/gi, '').toUpperCase();
  return normalized || null;
}
