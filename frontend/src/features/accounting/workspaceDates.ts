export interface WorkspaceRange { from: string; to: string }
export type RangePreset = 'today' | 'month' | 'previousMonth' | 'year' | 'previousYear';
export function validReportingDate(value: string) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return false;
  const [year, month, day] = value.split('-').map(Number);
  return year >= 2000 && year <= 2100 && month >= 1 && month <= 12 && day >= 1 && day <= new Date(year, month, 0).getDate();
}
export const validWorkspaceRange = ({ from, to }: WorkspaceRange) => validReportingDate(from) && validReportingDate(to) && from <= to;
export const cairoDate = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'Africa/Cairo', year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date());
const iso = (year: number, month: number, day: number) => `${year}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
export function workspacePreset(preset: RangePreset, today = cairoDate()): WorkspaceRange {
  const [year, month] = today.split('-').map(Number);
  if (preset === 'today') return { from: today, to: today };
  if (preset === 'year' || preset === 'previousYear') {
    const y = year - (preset === 'previousYear' ? 1 : 0);
    return { from: iso(y, 1, 1), to: iso(y, 12, 31) };
  }
  const first = new Date(year, month - 1 - (preset === 'previousMonth' ? 1 : 0), 1);
  const y = first.getFullYear(), m = first.getMonth() + 1;
  return { from: iso(y, m, 1), to: iso(y, m, new Date(y, m, 0).getDate()) };
}
