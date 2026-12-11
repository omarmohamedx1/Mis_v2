import { normalizePrimary, type PrimaryClassification } from './organizationClassification';

// GENERAL addresses an existing unclassified portfolio; it does not assign a classification.
export type ScoreClassification = PrimaryClassification | 'GENERAL';
export function normalizeScoreClassification(value: string): ScoreClassification | null {
  return value.toUpperCase() === 'GENERAL' ? 'GENERAL' : normalizePrimary(value);
}
