import { ActionMenu } from '../../components/common/ActionMenu';
import { AccountingDeleteButton } from '../../features/accounting/AccountingDeleteButton';
import { useEffect, useState } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { Button } from '../../components/common/Button';
import { ConfirmDialog } from '../../components/common/ConfirmDialog';
import { LoadingSpinner } from '../../components/common/LoadingSpinner';
import { ProfessionalSelect } from '../../components/forms/ProfessionalSelect';
import { AccountingKpi, AccountingStatus, useAccountingText } from '../../features/accounting/accountingUi';
import { AccountingExportButton, AddButton, BookEmpty, BookError, BookHeader, DateRange, categories, categoryPaths, cell, monthRange, panel, table, useDebounced } from '../../features/accounting/bookUi';
import { BookEntryForm } from '../../features/accounting/BookEntryForm';
import { accountingBookService as service } from '../../features/accounting/services/accountingBookService';
import type { BookEntry, BookPage, BookSummary } from '../../features/accounting/types/book';
import { getApiErrorMessage } from '../../services/apiClient';
import { useCompanyExpenses } from '../../features/accounting/CompanyExpensesContext';
import { useLocalization } from '../../context/LocalizationContext';
import type { TranslationKey } from '../../localization/translations';
import { validWorkspaceRange } from '../../features/accounting/workspaceDates';

const workspaceTitles: Record<string, TranslationKey> = { PETTY: 'workspacePetty', FIXED: 'workspaceFixed', BONUS: 'workspaceBonuses', LEGAL: 'workspaceJudicial', REVENUE: 'workspaceRevenue', INCOME: 'workspaceCompanyIncome' };

export function AccountingBookPage({ workspaceCategory }: { workspaceCategory?: string }) {
  const workspace = useCompanyExpenses(); const { t } = useLocalization();
  const a = useAccountingText(); const { pathname } = useLocation(); const defaultCategory = workspaceCategory ?? (Object.keys(categoryPaths).find(x => '/finance/' + categoryPaths[x] === pathname) ?? '');
  const [localRange, setRange] = useState(monthRange); const range = workspace?.range ?? localRange;
  const savedFilters = workspace?.drafts.current.get(`filters:${pathname}`) as { category: string; status: string; search: string; pagination: { key: string; page: number } } | undefined;
  const [category, setCategory] = useState(savedFilters?.category ?? (defaultCategory === 'OTHER' ? '' : defaultCategory)); const [status, setStatus] = useState(savedFilters?.status ?? ''); const [search, setSearch] = useState(savedFilters?.search ?? ''); const query = useDebounced(search);
  const filterKey = JSON.stringify([range.from, range.to, category, status, query]);
  const [pagination, setPagination] = useState(savedFilters?.pagination ?? { key: filterKey, page: 1 });
  const page = pagination.key === filterKey ? pagination.page : 1;
  const setPage = (next: number | ((value: number) => number)) => setPagination({ key: filterKey, page: typeof next === 'function' ? next(page) : next });
  useEffect(() => { workspace?.drafts.current.set(`filters:${pathname}`, { category, status, search, pagination }); }, [category, status, search, pagination, pathname, workspace?.drafts]);
  const [data, setData] = useState<BookPage>(); const [error, setError] = useState(''); const [refresh, updateRefresh] = useState(0); const [loading, setLoading] = useState(false); const [create, setCreate] = useState(() => !!workspace?.drafts.current.has(pathname));
  const setRefresh = (updater: (value: number) => number) => { updateRefresh(updater); workspace?.refresh(); };
  const [localIncomeSummary, setIncomeSummary] = useState<BookSummary>(); const incomeSummary = workspace ? workspace.summary : localIncomeSummary;
  const isIncome = defaultCategory === 'INCOME';
  useEffect(() => {
    if (workspace || !isIncome) return;
    const reload = () => setRefresh(value => value + 1);
    window.addEventListener('focus', reload);
    return () => window.removeEventListener('focus', reload);
  }, [isIncome]);
  const [pending, setPending] = useState<{ row: BookEntry; action: string }>(); const [busy, setBusy] = useState(false);
  useEffect(() => { if (!workspace) { setCategory(defaultCategory === 'OTHER' ? '' : defaultCategory); setPage(1); } }, [defaultCategory]);
  const filter = { ...range, category: category || undefined, status: status || undefined, search: query || undefined };
  useEffect(() => {
    let active = true; setLoading(true); setError(''); setIncomeSummary(undefined);
    if (!validWorkspaceRange(range)) { setLoading(false); setData(undefined); return; }
    Promise.all([service.entries({ ...range, category: category || undefined, status: status || undefined, search: query || undefined, page }),
      isIncome && !workspace ? service.summary(range.from, range.to) : Promise.resolve(undefined)])
      .then(([entries, summary]) => { if (active) { setData(entries); setIncomeSummary(summary); } })
      .catch(e => { if (active) { setData(undefined); setIncomeSummary(undefined); setError(getApiErrorMessage(e, a.text('تعذر تحميل الحركات', 'Could not load entries'))); } }).finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [range, category, status, query, page, refresh, isIncome, workspace?.revision]);
  const actionLabel = (_action: string) => a.text('تأكيد التسجيل', 'Confirm recording');
  const act = async () => { if (!pending || busy) return; setBusy(true); setError(''); try { await service.action(pending.row.id, pending.action); setPending(undefined); setRefresh(x => x + 1); } catch (e) { setError(getApiErrorMessage(e, a.text('تعذر تنفيذ الإجراء', 'Action failed'))); } finally { setBusy(false); } };
  return <div className="space-y-6">
    <BookHeader title={workspace ? t(workspaceTitles[defaultCategory] ?? 'workspaceLedger') : defaultCategory && defaultCategory !== 'OTHER' ? categories[defaultCategory][a.ar ? 0 : 1] : t('workspaceLedger')} description={a.text('راجع المبلغ والبيانات وأكّد مرة واحدة؛ تُسجل الحركة وتتحدث الأرصدة فورًا.', 'Confirm the amount and details once to record the entry and update totals.')}><AccountingExportButton report={isIncome ? "company-income" : "cashbook"} filter={filter} disabled={!validWorkspaceRange(range)} /><AddButton onClick={() => setCreate(true)}>{a.text('حركة جديدة', 'New entry')}</AddButton></BookHeader>
    <BookError error={error} />
    <div className="grid gap-3 sm:grid-cols-3"><AccountingKpi label={isIncome ? a.text('إجمالي وارد الشركة', 'Total Company Income') : a.text('عدد الحركات المطابقة', 'Matching entries')} value={isIncome ? incomeSummary ? a.money(incomeSummary.totalCompanyIncome) : '—' : data ? a.number(data.totalCount) : '—'} /><AccountingKpi label={isIncome ? a.text('إجمالي المصروفات', 'Total Expenses') : a.text('مجموع المبالغ حسب التصفية', 'Filtered amounts')} value={isIncome ? incomeSummary ? a.money(incomeSummary.expenses) : '—' : data ? a.money(data.totalAmount) : '—'} hint={isIncome ? a.text('إجمالي المصروفات المرحلة والمصروفة خلال الفترة المحددة.', 'Posted and paid expenses for the selected period.') : a.text('يشمل الحالات المختارة؛ الإجماليات المالية في لوحة الملخص.', 'Includes selected statuses. Financial totals are on the overview.')} /><div className={panel}><p className="text-sm text-slate-500">{isIncome ? a.text('المتبقي من وارد الشركة', 'Remaining Company Income') : a.text('الرقابة والمراجعة', 'Review controls')}</p><p className="mt-3 text-sm leading-6">{isIncome ? incomeSummary ? a.money(incomeSummary.companyIncome) : '—' : a.text('تأكيد واحد للتسجيل. لو دخلت حركة بالخطأ، راجع تفاصيلها وأكّد حذفها لتتحدث الأرصدة تلقائيًا.', 'Confirm to record. Delete an incorrect entry after reviewing its amount and details.')}</p></div></div>
    <div className={`${panel} space-y-4`}>{!workspace && <DateRange {...range} onChange={(from, to) => setRange({ from, to })} />}<div className="flex flex-wrap gap-3"><input className="field min-w-48 flex-1" aria-label={a.text('بحث', 'Search')} placeholder={a.text('بحث بالمستند أو البيان أو الموظف', 'Search document, description or employee')} value={search} onChange={e => setSearch(e.target.value)} /><ProfessionalSelect className="field sm:w-56" value={category} onChange={e => setCategory(e.target.value)}><option value="">{a.text('كل البنود', 'All categories')}</option>{Object.entries(categories).map(([key, labels]) => <option key={key} value={key}>{labels[a.ar ? 0 : 1]}</option>)}</ProfessionalSelect><ProfessionalSelect className="field sm:w-48" value={status} onChange={e => setStatus(e.target.value)}><option value="">{a.text('كل الحالات', 'All statuses')}</option>{['POSTED', 'UNRECORDED', 'REVERSED', 'CANCELLED'].map(x => <option key={x} value={x}>{a.status(x)}</option>)}</ProfessionalSelect></div></div>
    <div className="overflow-hidden rounded-2xl border border-mis-border bg-white"><div className="overflow-x-auto" aria-busy={loading}><table className={table}><thead><tr>{['المستند', 'التاريخ', 'البند / البيان', 'المبلغ', 'الحساب', 'الحالة', 'الإجراءات'].map((x, i) => <th className={cell} key={x}>{a.text(x, ['Document', 'Date', 'Category / description', 'Amount', 'Account', 'Status', 'Actions'][i])}</th>)}</tr></thead><tbody>{!loading && data?.items.map(row => {
      const system = row.sourceKey && !row.sourceKey.startsWith('MANUAL:') && !row.sourceKey.startsWith('RECURRING:');
      const actions = !system && ['DRAFT', 'PENDING_APPROVAL', 'APPROVED'].includes(row.status) ? ['record'] : [];
      return <tr key={row.id}><td className={cell}><Link className="font-mono text-xs font-bold text-mis-primary hover:underline" to={`/finance/journals/${row.journalEntryId}`}>{row.documentNumber}</Link><p className="mt-1 text-xs text-mis-muted">{row.journalNumber}</p></td><td className={cell}>{a.date(row.transactionDate)}</td><td className={`${cell} max-w-72`}><p className="font-semibold text-mis-navy">{categories[row.category]?.[a.ar ? 0 : 1]}</p><p className="mt-1 break-words text-xs text-slate-500">{row.description}</p>{row.employeeName && <p className="mt-1 text-xs text-mis-primary">{row.employeeName}</p>}</td><td className={`${cell} whitespace-nowrap font-bold`} data-bidi="ltr">{a.money(row.amount)}</td><td className={cell}><p>{row.accountName}</p><p className="mt-1 text-xs text-mis-muted">{row.counterAccountName}</p></td><td className={cell}><AccountingStatus value={row.status} /></td><td className={cell}><ActionMenu>{actions.map(action => <Button key={action} fullWidth={false} size="sm" variant={action === 'reverse' || action === 'cancel' ? 'ghost' : 'outline'} onClick={() => { setPending({ row, action }); }}>{actionLabel(action)}</Button>)}<AccountingDeleteButton menuItem entryId={row.id} amount={row.amount} description={`${row.documentNumber} / ${row.transactionDate}\n${row.description}\n${row.employeeName ?? ''}`} onDeleted={() => { setPage(1); setRefresh(x => x + 1); }} />{system && <Link className="text-xs text-mis-primary hover:underline" to={`/finance/${categoryPaths[row.category]}`}>{a.text('السجل الأصلي', 'Source record')}</Link>}</ActionMenu></td></tr>;
    })}</tbody></table></div>{loading ? <div className="grid place-items-center p-12"><LoadingSpinner /></div> : data && !data.items.length ? <BookEmpty /> : null}<div className="flex items-center justify-between border-t p-4 text-sm"><Button fullWidth={false} variant="outline" disabled={page === 1 || loading} onClick={() => setPage(p => p - 1)}>{a.text('السابق', 'Previous')}</Button><span>{a.number(page)} / {a.number(Math.max(1, Math.ceil((data?.totalCount ?? 0) / 30)))}</span><Button fullWidth={false} variant="outline" disabled={!data || page * 30 >= data.totalCount || loading} onClick={() => setPage(p => p + 1)}>{a.text('التالي', 'Next')}</Button></div></div>
    <BookEntryForm open={create} category={category || 'PETTY'} onClose={() => setCreate(false)} onSaved={() => setRefresh(x => x + 1)} />
    <ConfirmDialog open={!!pending} title={pending ? actionLabel(pending.action) : ''} confirmVariant="primary" isConfirming={busy} onCancel={() => setPending(undefined)} onConfirm={() => void act()} message={<div className="space-y-3"><BookError error={error} /><p className="text-2xl font-bold">{a.money(pending?.row.amount ?? 0)}</p><p>{pending?.row.description}</p><p>{pending?.row.documentNumber} · {pending?.row.transactionDate}</p><p>{pending?.row.accountName} · {pending?.row.counterAccountName}</p></div>} />
  </div>;
}
