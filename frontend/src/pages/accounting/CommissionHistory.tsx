import { useLocalization } from '../../context/LocalizationContext';
import './commissionSettings.css';
import { Modal } from '../../components/common/Modal';
import { useAccountingText } from '../../features/accounting/accountingUi';
import type { commissionService } from '../../features/accounting/services/commissionManagementService';
const labels = { company: 'commissionCompany', collector: 'commissionCOLLECTOR', supervisor: 'commissionSUPERVISOR', owner: 'commissionOWNER', manager: 'commissionMANAGER', flatTarget: 'commissionFlat', tax: 'commissionTax', gross: 'commissionGross', bonus: 'commissionBonus', advances: 'commissionAdvances', deduction: 'commissionDeduction', net: 'commissionNet', from: 'commissionFrom', to: 'commissionTo', version: 'commissionVersion', active: 'commissionActive', bucket: 'commissionBucket', status: 'commissionStatus', date: 'commissionDate', employeeName: 'commissionName', bankName: 'commissionBank', category: 'commissionCategory', advanceClassification: 'commissionClassification', paidOn: 'commissionDate', reason: 'commissionReason' } as const;
export function CommissionHistory({ rows, onClose }: { rows: Awaited<ReturnType<typeof commissionService.history>>; onClose: () => void }) {
 const { t, language } = useLocalization(); const a = useAccountingText();
 const parse = (text: string): Record<string, unknown> => { try { let x = JSON.parse(text || 'null'); if (typeof x === 'string') x = JSON.parse(x); return x && typeof x === 'object' ? x : {}; } catch { return {}; } };
 const format = (value: unknown) => value == null ? '—' : typeof value === 'boolean' ? t(value ? 'commissionActive' : 'commissionInactive') : value === 'SALARY' ? t('commissionSalaryAdvance') : value === 'COMMISSION' ? t('commissionCommissionAdvance') : String(value);
 return <Modal open size="lg" className="commission-settings-dialog" bodyClassName="commission-settings-dialog-body" title={t('commissionHistory')} onClose={onClose}>
  {rows.length === 0 ? <p className="py-8 text-center text-slate-500">{t('commissionNoHistory')}</p> : rows.map((row, i) => {
   const before = parse(row.beforeJson), after = parse(row.afterJson);
   return <article key={i} className="mb-4 overflow-hidden rounded-xl border border-slate-200">
    <div className="border-b border-slate-100 bg-slate-50 p-4"><p className="font-semibold text-mis-navy"><bdi>{new Date(row.createdAt).toLocaleString(language)}</bdi> · {row.actorName}</p>{row.reason && <p className="mt-2 text-sm leading-relaxed text-slate-600">{row.reason}</p>}</div>
    <div className="commission-settings-table-scroll max-h-[45dvh] !rounded-none !border-0" tabIndex={0} role="region" aria-label={t('commissionHistory')}>
     <table className="commission-settings-table commission-settings-history-table"><thead><tr><th scope="col">{t('commissionDetails')}</th><th scope="col">{a.text('قبل', 'Before')}</th><th scope="col">{a.text('بعد', 'After')}</th></tr></thead>
      <tbody>{Object.entries(labels).filter(([key]) => key in before || key in after).map(([key, label]) => <tr key={key}><td>{t(label)}</td><td><bdi>{format(before[key])}</bdi></td><td><bdi>{format(after[key])}</bdi></td></tr>)}</tbody>
     </table>
    </div>
   </article>;
  })}
 </Modal>;
}
