import type { ReactNode } from 'react';
import { useLocalization } from '../../context/LocalizationContext';
import { useAccountingText } from './accountingUi';
import type { CommissionPreview } from './types/commissions';
export const commissionControl = 'w-full min-w-0 rounded-xl border border-slate-200 bg-white px-3 py-2.5 text-sm';
export const commissionButton = 'rounded-xl border border-slate-200 bg-white px-4 py-2 text-sm font-semibold text-mis-navy hover:bg-blue-50 disabled:opacity-40';
export function CommissionField({ label, children }: { label: string; children: ReactNode }) { return <label className="min-w-0 space-y-1.5 text-xs font-semibold text-slate-600"><span>{label}</span>{children}</label>; }
export function CommissionAmounts({ value, legacy = false }: { value: CommissionPreview; legacy?: boolean }) {
  const { t } = useLocalization(); const a = useAccountingText();
  return <dl className="grid grid-cols-2 gap-3 rounded-2xl bg-blue-50 p-4 sm:grid-cols-3">{(['gross', 'bonus', 'advances', 'deduction', 'tax', 'net'] as const).map((key, i) => <div key={key}><dt className="text-xs text-slate-600">{t((['commissionGross', 'commissionBonus', 'commissionAdvances', 'commissionDeduction', 'commissionTax', 'commissionNet'] as const)[i])}{key === 'tax' && !legacy ? ` (${value.taxRate}%)` : ''}</dt><dd className="mt-1 font-bold text-mis-navy">{legacy && (key === 'advances' || key === 'tax') ? t('commissionUnknown') : a.money(value[key])}</dd></div>)}</dl>;
}
