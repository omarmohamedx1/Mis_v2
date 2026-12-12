import { PageActions } from '../../components/common/PageActions';
import { AccountingExportButton } from '../../features/accounting/bookUi';
import { cairoDate, validReportingDate } from '../../features/accounting/workspaceDates';
import { DateControl } from '../../components/forms/DateControl';
import { FileSpreadsheet } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { LoadingSpinner } from '../../components/common/LoadingSpinner';
import { useFinanceText } from '../../features/finance/financeUi';
import { financeService } from '../../features/finance/services/financeService';
import type { TrialBalance } from '../../features/finance/types/finance';
import { getApiErrorMessage } from '../../services/apiClient';

export function FinanceReportsPage() {
  const f = useFinanceText(); const [asOf, setAsOf] = useState(cairoDate); const [data, setData] = useState<TrialBalance>(); const [error, setError] = useState(''); const validDate = validReportingDate(asOf); const requestId = useRef(0);
  const load = () => {
    if (!validDate) return;
    const id = ++requestId.current;
    setData(undefined);
    setError('');
    financeService.trialBalance(asOf)
      .then(result => { if (id === requestId.current) setData(result); })
      .catch(e => { if (id === requestId.current) setError(getApiErrorMessage(e, 'Could not load report')); });
  };
  useEffect(() => {
    load();
    return () => { requestId.current++; };
  }, []);
  return <div><header className="flex flex-col justify-between gap-4 sm:flex-row sm:items-end"><div><p className="text-xs font-bold uppercase tracking-[.18em] text-mis-primary">FINANCIAL REPORTING</p><h1 className="mt-2 text-3xl font-bold text-mis-navy">{f.text('ميزان المراجعة', 'Trial Balance')}</h1><p className="mt-2 text-sm text-slate-500">{f.text('مبني حصريًا على سطور القيود المُرحّلة حتى تاريخ التقرير.', 'Built exclusively from posted journal lines through the report date.')}</p></div><PageActions><div className="flex max-w-full flex-wrap gap-2"><DateControl className="w-56 max-w-full" aria-label={f.text('تاريخ التقرير', 'Report date')} value={asOf} onChange={e => setAsOf(e.target.value)} /><button disabled={!validDate} onClick={load} className="rounded-xl bg-mis-primary px-5 py-3 text-sm font-bold text-white disabled:opacity-50">{f.text('تشغيل التقرير', 'Run report')}</button></div><AccountingExportButton report="trial-balance" disabled={!validDate || data?.asOf !== asOf} filter={{ asOf: data?.asOf ?? asOf, to: data?.asOf ?? asOf }} /></PageActions></header>{!validDate && <p role="status" className="mt-5 text-sm text-slate-600">{f.text('حدد تاريخًا صالحًا لتشغيل التقرير.', 'Select a valid date to run the report.')}</p>}{error && <p className="mt-5 rounded-xl bg-red-50 p-4 text-sm text-red-700">{error}</p>}{!data && !error ? <div className="grid min-h-[380px] place-items-center"><LoadingSpinner /></div> : data && <div className="mt-6 overflow-hidden rounded-2xl border border-mis-border bg-white shadow-sm"><div className="flex items-center justify-between border-b border-mis-border px-5 py-4"><div><p className="font-bold text-mis-navy">{f.text('ميزان المراجعة حتى', 'Trial balance as of')} {f.date(data.asOf)}</p><p className="mt-1 text-xs text-mis-muted">{data.currencyCode} · {f.text('تم الإنشاء الآن', 'Generated now')}</p></div><FileSpreadsheet className="h-5 w-5 text-mis-primary" /></div><div className="overflow-x-auto"><table className="w-full min-w-[850px] text-sm"><thead className="bg-slate-50 text-xs uppercase text-slate-500"><tr><th className="px-5 py-4 text-start">{f.text('الحساب', 'Account')}</th><th className="px-5 py-4 text-start">{f.text('النوع', 'Type')}</th><th className="px-5 py-4 text-end">{f.text('حركة مدين', 'Debit movement')}</th><th className="px-5 py-4 text-end">{f.text('حركة دائن', 'Credit movement')}</th><th className="px-5 py-4 text-end">{f.text('الرصيد', 'Balance')}</th></tr></thead><tbody className="divide-y divide-mis-border">{data.rows.map(row => <tr key={row.accountId}><td className="px-5 py-4"><span className="me-3 font-mono font-bold text-mis-primary">{row.accountCode}</span><span className="font-semibold text-mis-navy">{f.ar ? row.accountNameArabic : row.accountNameEnglish}</span></td><td className="px-5 py-4 text-slate-500">{row.accountType}</td><td className="px-5 py-4 text-end" data-bidi="ltr">{f.money(row.debitMovement)}</td><td className="px-5 py-4 text-end" data-bidi="ltr">{f.money(row.creditMovement)}</td><td className={`px-5 py-4 text-end font-bold ${row.balance < 0 ? 'text-rose-700' : 'text-mis-navy'}`} data-bidi="ltr">{f.money(row.balance)}</td></tr>)}</tbody><tfoot className="bg-slate-50 font-bold"><tr><td colSpan={2} className="px-5 py-4 text-end">{f.text('الإجمالي', 'Total')}</td><td className="px-5 py-4 text-end" data-bidi="ltr">{f.money(data.totalDebit)}</td><td className="px-5 py-4 text-end" data-bidi="ltr">{f.money(data.totalCredit)}</td><td className="px-5 py-4 text-end text-emerald-700">{data.totalDebit === data.totalCredit ? f.text('متوازن', 'Balanced') : f.text('فرق', 'Difference')}</td></tr></tfoot></table></div></div>}</div>;
}
