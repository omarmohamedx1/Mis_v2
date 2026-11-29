import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, Outlet, useLocation } from 'react-router-dom';
import { ArrowDownLeft, ArrowLeft, ArrowUpRight, Banknote, CalendarRange, ChevronLeft, FileClock, Landmark, LayoutGrid, ReceiptText, Scale, Sparkles, Wallet } from 'lucide-react';
import { useAuth } from '../../context/AuthContext';
import { useLocalization } from '../../context/LocalizationContext';
import { AdvancedDateRangePicker } from '../../components/forms/AdvancedDateRangePicker';
import { CompanyExpensesContext } from '../../features/accounting/CompanyExpensesContext';
import { validWorkspaceRange, workspacePreset, type WorkspaceRange } from '../../features/accounting/workspaceDates';
import { accountingBookService } from '../../features/accounting/services/accountingBookService';
import { useAccountingText } from '../../features/accounting/accountingUi';
import type { BookSummary } from '../../features/accounting/types/book';
import { getApiErrorMessage } from '../../services/apiClient';

export const workspaceModules = [
  { path: '/finance/petty-expenses', title: 'workspacePetty', help: 'workspacePettyHelp', group: 'workspaceExpenses', icon: ReceiptText },
  { path: '/finance/fixed-expenses', title: 'workspaceFixed', help: 'workspaceFixedHelp', group: 'workspaceExpenses', icon: CalendarRange },
  { path: '/finance/bonuses', title: 'workspaceBonuses', help: 'workspaceBonusesHelp', group: 'workspaceExpenses', icon: Sparkles },
  { path: '/finance/judicial-expenses', title: 'workspaceJudicial', help: 'workspaceJudicialHelp', group: 'workspaceExpenses', icon: Scale },
  { path: '/finance/revenue', title: 'workspaceRevenue', help: 'workspaceRevenueHelp', group: 'workspaceIncome', icon: Banknote },
  { path: '/finance/income', title: 'workspaceCompanyIncome', help: 'workspaceCompanyIncomeHelp', group: 'workspaceIncome', icon: Landmark },
  { path: '/finance/expenses/ledger', title: 'workspaceLedger', help: 'workspaceLedgerHelp', group: 'workspaceManagement', icon: FileClock },
  { path: '/finance/recurring', title: 'workspaceRecurring', help: 'workspaceRecurringHelp', group: 'workspaceManagement', icon: CalendarRange },
] as const;

export function CompanyExpensesWorkspace() {
  const { t, isRtl } = useLocalization(); const a = useAccountingText(); const { user } = useAuth();
  const { pathname } = useLocation(); const overview = pathname.replace(/\/$/, '') === '/finance/expenses';
  const storageKey = `mis.companyExpenses.range.${user?.id ?? ''}`;
  const [range, updateRange] = useState<WorkspaceRange>(() => {
    try { const stored = JSON.parse(sessionStorage.getItem(storageKey) ?? 'null'); if (stored && (validWorkspaceRange(stored) || stored.from === '' && stored.to === '')) return stored; } catch { /* Use the current month for a missing or corrupt preference. */ }
    return workspacePreset('month');
  });
  const setRange = useCallback((next: WorkspaceRange) => updateRange(current => current.from === next.from && current.to === next.to ? current : next), []);
  useEffect(() => { try { sessionStorage.setItem(storageKey, JSON.stringify(range)); } catch { /* Keep the in-memory period when storage is unavailable. */ } }, [range, storageKey]);
  const [summary, setSummary] = useState<BookSummary>(); const [error, setError] = useState(''); const [loading, setLoading] = useState(false);
  const [revision, setRevision] = useState(0); const refresh = useCallback(() => setRevision(value => value + 1), []);
  const drafts = useRef(new Map<string, unknown>()); const valid = validWorkspaceRange(range);
  useEffect(() => { window.addEventListener('focus', refresh); return () => window.removeEventListener('focus', refresh); }, [refresh]);
  useEffect(() => {
    let active = true; setSummary(undefined); setError('');
    if (!valid) { setLoading(false); return; }
    setLoading(true);
    accountingBookService.summary(range.from, range.to).then(result => { if (active) setSummary(result); })
      .catch(reason => { if (active) setError(getApiErrorMessage(reason, t('workspaceLoadError'))); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [range, revision, valid, t]);
  const context = useMemo(() => ({ range, setRange, valid, summary, refresh, drafts, revision }), [range, setRange, valid, summary, refresh, revision]);
  const metrics = [
    { label: 'workspaceTotalIncome', value: summary?.totalCompanyIncome, icon: ArrowDownLeft, color: 'text-blue-700 bg-blue-50' },
    { label: 'workspaceTotalExpenses', value: summary?.expenses, icon: ArrowUpRight, color: 'text-amber-700 bg-amber-50' },
    { label: 'workspaceRemaining', value: summary?.companyIncome, icon: Wallet, color: 'text-emerald-700 bg-emerald-50' },
    { label: 'workspaceCashFlow', value: summary?.netCashFlow, icon: Banknote, color: 'text-slate-700 bg-slate-100' },
  ] as const;
  return <CompanyExpensesContext.Provider value={context}><div dir={isRtl ? 'rtl' : 'ltr'} className="min-w-0 space-y-7">
    <header className="grid min-w-0 gap-5 xl:grid-cols-[minmax(0,1fr)_minmax(0,1.25fr)] xl:items-center">
      <div><div className="mb-3 inline-flex rounded-xl border border-blue-100 bg-blue-50 p-2.5 text-mis-primary"><LayoutGrid className="h-6 w-6" /></div><h1 className="text-2xl font-bold tracking-tight text-mis-navy sm:text-3xl">{t('companyWorkspace')}</h1><p className="mt-2 max-w-lg text-sm leading-7 text-slate-500">{t('companyWorkspaceSubtitle')}</p></div>
      <AdvancedDateRangePicker value={range} onChange={setRange} />
    </header>
    {error && <p role="alert" className="rounded-xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-800">{error}</p>}
    <section aria-label={t('workspaceOverview')} aria-busy={loading} className="grid min-w-0 gap-3 sm:grid-cols-2 xl:grid-cols-4">{metrics.map(({ label, value, icon: Icon, color }) => <article key={label} className="min-w-0 rounded-2xl border border-slate-200 bg-white p-5 shadow-sm"><div className="flex items-center justify-between gap-3"><p className="text-sm font-semibold text-slate-500">{t(label)}</p><span className={`rounded-xl p-2 ${color}`}><Icon className="h-5 w-5" /></span></div><p className={`mt-5 break-words text-2xl font-bold tabular-nums ${value !== undefined && value < 0 ? 'text-rose-700' : 'text-mis-navy'}`} data-bidi="ltr">{loading ? '…' : value === undefined ? '—' : a.money(value)}</p><p className="mt-2 text-xs leading-5 text-slate-400">{t('workspacePostedOnly')}</p></article>)}</section>
    {overview ? <div className="space-y-7">{(['workspaceExpenses', 'workspaceIncome', 'workspaceManagement'] as const).map(group => <section key={group}><h2 className="mb-3 text-base font-bold text-mis-navy">{t(group)}</h2><div className={`grid gap-3 sm:grid-cols-2 ${group === 'workspaceExpenses' ? 'xl:grid-cols-4' : ''}`}>{workspaceModules.filter(module => module.group === group).map(({ path, title, help, icon: Icon }) => <Link key={path} to={path} className={`group flex min-w-0 items-start gap-3 rounded-2xl border p-5 shadow-sm transition hover:-translate-y-0.5 hover:border-blue-300 hover:shadow-md focus-visible:outline focus-visible:outline-2 focus-visible:outline-mis-primary ${group === 'workspaceIncome' ? 'border-blue-100 bg-blue-50/40' : 'border-slate-200 bg-white'}`}><span className="rounded-xl bg-white p-2.5 text-mis-primary ring-1 ring-slate-100"><Icon className="h-5 w-5" /></span><div className="min-w-0 flex-1"><h3 className="text-sm font-bold text-mis-navy">{t(title)}</h3><p className="mt-2 text-xs leading-6 text-slate-500">{t(help)}</p></div><ChevronLeft className="mt-2 h-4 w-4 shrink-0 text-slate-300 transition group-hover:text-mis-primary ltr:rotate-180" /></Link>)}</div></section>)}</div> : <>
      <nav aria-label={t('workspaceModules')} className="flex flex-wrap gap-2 border-b border-slate-200 pb-4"><Link to="/finance/expenses" className="inline-flex items-center gap-2 rounded-xl bg-mis-navy px-3 py-2.5 text-xs font-semibold text-white"><ArrowLeft className="h-4 w-4 rtl:rotate-180" />{t('workspaceBack')}</Link>{workspaceModules.map(module => <Link key={module.path} to={module.path} aria-current={pathname === module.path ? 'page' : undefined} className={`rounded-xl px-3 py-2.5 text-xs font-semibold transition ${pathname === module.path ? 'bg-blue-100 text-blue-800 ring-1 ring-blue-200' : 'bg-white text-slate-600 hover:bg-slate-100'}`}>{t(module.title)}</Link>)}</nav>
      <Outlet />
    </>}
  </div></CompanyExpensesContext.Provider>;
}
