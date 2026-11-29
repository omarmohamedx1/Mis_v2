import { createContext, useContext, type MutableRefObject } from 'react';
import type { BookSummary } from './types/book';
import type { WorkspaceRange } from './workspaceDates';

export interface CompanyExpensesState {
  revision: number;
  range: WorkspaceRange;
  setRange: (range: WorkspaceRange) => void;
  valid: boolean;
  summary?: BookSummary;
  refresh: () => void;
  // In-memory, per-workspace drafts; no transaction is written until the existing form confirms.
  drafts: MutableRefObject<Map<string, unknown>>;
}
export const CompanyExpensesContext = createContext<CompanyExpensesState | undefined>(undefined);
export const useCompanyExpenses = () => useContext(CompanyExpensesContext);
