import { useEffect, useMemo, useState } from 'react';
import { BarChart3, Building2, Download, Landmark, Search, Target } from 'lucide-react';
import { Button } from '../../components/common/Button';
import { PageHeader } from '../../components/common/PageHeader';
import { LoadingSpinner } from '../../components/common/LoadingSpinner';
import { useActionDialog } from '../../components/common/useActionDialog';
import { useCollectionsLocalization } from '../../features/collections/localization/collectionsTranslations';
import { bankTargetsService } from '../../features/collections/services/bankTargetsService';
import type { FinancialTargetDetail, FinancialTargetPortfolio } from '../../features/collections/types/financialTargets';
import { getApiErrorMessage, getApiErrorStatus, getApiErrorTraceId, isNetworkApiError } from '../../services/apiClient';

interface TargetRequestError {
  message: string;
  endpoint: string;
  status: number | null;
  traceId: string | null;
  networkError: boolean;
}

const currentMonth = () => {
  const parts = new Intl.DateTimeFormat('en-CA', { timeZone: 'Africa/Cairo', year: 'numeric', month: '2-digit' }).formatToParts(new Date());
  return `${parts.find(x => x.type === 'year')!.value}-${parts.find(x => x.type === 'month')!.value}`;
};
const input = 'min-h-10 rounded-xl border border-mis-control bg-white px-3 py-2 text-sm text-mis-navy outline-none focus:border-mis-primary focus:ring-2 focus:ring-mis-primary/15';

export function FinancialTargetDashboardPage() {
  const { language, isRtl, ct } = useCollectionsLocalization();
  const ar = language === 'ar';
  const [period, setPeriod] = useState(currentMonth);
  const [category, setCategory] = useState<'BANK' | 'COMPANY'>('BANK');
  const [search, setSearch] = useState('');
  const [organizationId, setOrganizationId] = useState('');
  const [portfolio, setPortfolio] = useState<FinancialTargetPortfolio | null>(null);
  const [detail, setDetail] = useState<FinancialTargetDetail | null>(null);
  const [detailLoading, setDetailLoading] = useState(false);
  const [rates, setRates] = useState<Record<string, string>>({});
  const [reason, setReason] = useState('');
  const [editing, setEditing] = useState(false);
  const [dashboard, setDashboard] = useState<Awaited<ReturnType<typeof bankTargetsService.financialDashboard>> | null>(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<TargetRequestError | null>(null);
  const [retry, setRetry] = useState(0);
  const { confirm, dialog } = useActionDialog();

  const text = (key: string) => {
    const values: Record<string, [string, string]> = {
      title: ['Target Dashboard', 'لوحة المستهدفات'],
      subtitle: ['Collection Target Management & Performance', 'إدارة ومتابعة مستهدفات التحصيل والأداء'],
      banks: ['Banks', 'البنوك'], companies: ['Installment Companies', 'شركات التقسيط'],
      period: ['Financial period', 'الفترة المالية'], orgCount: ['Organizations', 'الجهات'],
      portfolioCount: ['Configured portfolios / divisions', 'المحافظ / الأقسام المُعدة'],
      noPortfolio: ['No configured portfolios or divisions are available.', 'لا توجد محافظ أو أقسام مُعدة متاحة.'],
      arrears: ['Arrears', 'المتأخرات'], targetAmount: ['Total Target Amount', 'إجمالي المستهدف'],
      achieved: ['Total Achieved Amount', 'إجمالي المحقق'], remaining: ['Remaining Amount', 'المتبقي'],
      achievement: ['Achievement', 'نسبة التحقيق'], search: ['Search organizations', 'ابحث عن جهة'],
      divisions: ['Divisions & portfolios', 'الأقسام والمحافظ'], segments: ['Target performance by segment', 'أداء المستهدفات حسب الشريحة'],
      segment: ['Segment', 'الشريحة'], target: ['Target %', 'نسبة المستهدف'], edit: ['Edit targets', 'تعديل المستهدفات'],
      save: ['Save draft', 'حفظ المسودة'], cancel: ['Cancel', 'إلغاء'], review: ['Submit for review', 'إرسال للمراجعة'],
      approve: ['Approve targets', 'اعتماد المستهدفات'], close: ['Close period', 'إغلاق الفترة'],
      reason: ['Reason for change / action', 'سبب التغيير / الإجراء'], history: ['Change history', 'سجل التغييرات'],
      status: ['Status', 'الحالة'], noSource: ['Financial source unavailable for this period', 'المصدر المالي غير متاح لهذه الفترة'],
      select: ['Select an organization and division to view targets.', 'اختر جهة وقسمًا لعرض المستهدفات.'],
      noRows: ['No organizations match this search.', 'لا توجد جهات تطابق البحث.'],
      loading: ['Loading target data…', 'جارٍ تحميل بيانات المستهدفات…'], retry: ['Retry', 'إعادة المحاولة'],
      loadError: ['Could not load target data. Retry or share the request details with support.', 'تعذر تحميل بيانات المستهدفات. أعد المحاولة أو أرسل تفاصيل الطلب للدعم.'],
      networkError: ['No HTTP response was received. Check API availability and browser network access.', 'لم يصل رد HTTP. تحقق من توفر واجهة API واتصال المتصفح.'],
      request: ['Request', 'الطلب'], reference: ['Reference', 'المرجع'],
      export: ['Export CSV', 'تصدير CSV'], sourceMissing: ['No complete approved monthly ACT-style source is available. Amounts are not treated as zero.', 'لا يوجد مصدر شهري مكتمل ومعتمد بنمط ACT. لا تُعامل القيم غير المتاحة كصفر.'],
      scoreLink: ['Open Score', 'فتح التقييم'], scoreRules: ['Existing Score benchmark settings', 'إعدادات معايير التقييم الحالية'],
      MISSING: ['Not configured', 'غير مُعدّ'], DRAFT: ['Draft', 'مسودة'], REVIEWED: ['In review', 'قيد المراجعة'],
      APPROVED: ['Approved', 'معتمد'], CLOSED: ['Closed', 'مغلق'], SOURCE_MISSING: ['Monthly source missing', 'المصدر الشهري غير موجود'],
      SOURCE_INCOMPLETE: ['Source data incomplete', 'بيانات المصدر غير مكتملة'],
      CREATE: ['Created', 'إنشاء'], EDIT: ['Edited', 'تعديل'], REVIEW: ['Reviewed', 'مراجعة'],
      APPROVE: ['Approved', 'اعتماد'], CLOSE: ['Closed', 'إغلاق'],
      STAB: ['Stable', 'مستقر'], BWD: ['Backward movement', 'الرجوع لفئة أقل'],
      NORM: ['Normalization', 'انتظام'], FWD: ['Forward movement', 'الانتقال لفئة أعلى'],
      MORE: ['MORE dues', 'مستحقات'],
    };
    return values[key]?.[ar ? 1 : 0] ?? key;
  };
  const format = (value: number | null | undefined, currency = 'EGP') => value == null ? '—' :
    new Intl.NumberFormat(ar ? 'ar-EG' : 'en-GB', { style: 'currency', currency, maximumFractionDigits: 2 }).format(value);
  const targetRequestError = (cause: unknown, endpoint: string): TargetRequestError => {
    const fallback = text('loadError');
    return {
      message: getApiErrorMessage(cause, fallback),
      endpoint,
      status: getApiErrorStatus(cause),
      traceId: getApiErrorTraceId(cause),
      networkError: isNetworkApiError(cause),
    };
  };
  useEffect(() => {
    let active = true;
    setLoading(true); setError(null);
    bankTargetsService.financialDashboard(period).then(result => {
      if (active) setDashboard(result);
    }).catch(cause => {
      if (active) setError(targetRequestError(cause, `GET /api/collections/score/targets/financial?period=${encodeURIComponent(period)}`));
    }).finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [period, retry]);

  useEffect(() => {
    let active = true;
    if (!portfolio) { setDetail(null); setDetailLoading(false); return; }
    setDetail(null); setDetailLoading(true);
    bankTargetsService.financialGet({
      organizationId: portfolio.organizationId, portfolioId: portfolio.portfolioId,
      portfolioType: portfolio.portfolioType, period,
    }).then(result => {
      if (active) {
        setDetail(result);
        setRates(Object.fromEntries(result.portfolio.segments.map(x => [x.code, x.targetPercent?.toString() ?? ''])));
        setEditing(false);
      }
    }).catch(cause => {
      if (active) setError(targetRequestError(cause, `GET /api/collections/score/targets/financial/${portfolio.organizationId}/${portfolio.portfolioType}/${portfolio.portfolioId}/${encodeURIComponent(period)}`));
    }).finally(() => { if (active) setDetailLoading(false); });
    return () => { active = false; };
  }, [portfolio?.portfolioId, period, retry]);

  const filtered = useMemo(() => {
    const orgs = dashboard?.organizations.filter(x => category === 'BANK'
      ? x.organizationType === 'BANK' : x.organizationType !== 'BANK') ?? [];
    return orgs.map(organization => ({
      id: organization.id, organization,
      items: dashboard?.portfolios.filter(x => x.organizationId === organization.id) ?? [],
    })).filter(group => {
        return `${group.organization.nameEnglish} ${group.organization.nameArabic}`.toLocaleLowerCase().includes(search.toLocaleLowerCase());
      });
  }, [dashboard, category, search]);

  const orgTotals = (items: FinancialTargetPortfolio[]) => {
    const approved = items.filter(x => x.status === 'APPROVED' || x.status === 'CLOSED');
    const sameCurrency = new Set(approved.map(x => x.currencyCode)).size <= 1;
    const sum = (pick: (row: FinancialTargetPortfolio) => number | null) => {
      const values = approved.map(pick);
      return sameCurrency && values.length && values.every(x => x != null) ? values.reduce<number>((a, x) => a + (x ?? 0), 0) : null;
    };
    const target = sum(x => x.targetAmount), achieved = sum(x => x.achieved);
    return { target, achieved, percentage: target && achieved != null ? achieved / target * 100 : null };
  };

  async function save() {
    if (!portfolio || !detail || !reason.trim()) return;
    const parsed = detail.portfolio.segments.map(segment => {
      const value = rates[segment.code]?.trim() ?? '';
      return { segment: segment.code, targetPercent: value === '' ? null : Number(value) };
    });
    if (parsed.some(x => x.targetPercent != null && (!Number.isFinite(x.targetPercent) || x.targetPercent < 0 || x.targetPercent > 100))) return;
    setBusy(true); setError(null);
    try {
      const result = await bankTargetsService.financialSave({
        organizationId: portfolio.organizationId, portfolioId: portfolio.portfolioId,
        portfolioType: portfolio.portfolioType, period,
      }, { expectedVersion: detail.portfolio.version, rates: parsed, reason });
      setDetail(result); setPortfolio(result.portfolio); setEditing(false); setReason('');
      setDashboard(await bankTargetsService.financialDashboard(period));
    } catch (cause) {
      setError(targetRequestError(cause, `PUT /api/collections/score/targets/financial/${portfolio.organizationId}/${portfolio.portfolioType}/${portfolio.portfolioId}/${encodeURIComponent(period)}`));
    } finally { setBusy(false); }
  }

  async function action(kind: 'review' | 'approve' | 'close') {
    if (!portfolio || !detail?.portfolio.version || !reason.trim()) return;
    if (!await confirm(`${text(kind)}?`)) return;
    setBusy(true); setError(null);
    try {
      const result = await bankTargetsService.financialAction({
        organizationId: portfolio.organizationId, portfolioId: portfolio.portfolioId,
        portfolioType: portfolio.portfolioType, period,
      }, kind, detail.portfolio.version, reason);
      setDetail(result); setPortfolio(result.portfolio); setReason('');
      setDashboard(await bankTargetsService.financialDashboard(period));
    } catch (cause) {
      setError(targetRequestError(cause, `POST /api/collections/score/targets/financial/${portfolio.organizationId}/${portfolio.portfolioType}/${portfolio.portfolioId}/${encodeURIComponent(period)}/${kind}`));
    } finally { setBusy(false); }
  }

  const tableRows = detail?.portfolio.segments ?? [];
  return <main dir={isRtl ? 'rtl' : 'ltr'} className="min-w-0 space-y-5">
    {dialog}
    <PageHeader title={text('title')} eyebrow={ct('score')} description={text('subtitle')}
      actions={<a className="inline-flex items-center gap-2 rounded-xl border border-mis-control bg-white px-4 py-3 text-sm font-semibold text-mis-primary" href="/collections/score"><BarChart3 className="h-4 w-4" />{text('scoreLink')}</a>} />
    <section className="flex flex-wrap items-end justify-between gap-3 rounded-2xl border border-mis-border bg-white p-4 shadow-sm">
      <label className="space-y-1 text-sm font-semibold text-mis-navy"><span>{text('period')}</span>
        <input aria-label={text('period')} className={input} type="text" inputMode="numeric" dir="ltr"
          placeholder="YYYY-MM" maxLength={7} value={period} onChange={event => {
          const value = event.target.value.replace(/[^\d-]/g, '');
          setPeriod(value); setPortfolio(null); setOrganizationId('');
        }} /></label>
      <div className="flex flex-wrap gap-2">
        <Button fullWidth={false} variant="outline" leftIcon={<Download />} disabled={!dashboard} onClick={() => dashboard && void bankTargetsService.exportFinancialTargets(dashboard.portfolios, period)}>{text('export')}</Button>
        <a className="inline-flex min-h-11 items-center rounded-xl px-3 text-sm font-semibold text-mis-primary hover:bg-mis-pale" href="/collections/score/targets/rules">{text('scoreRules')}</a>
      </div>
    </section>
    {dashboard && <section className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
      {[
        [text('banks'), String(dashboard.bankCount)],
        [text('companies'), String(dashboard.installmentCompanyCount)],
        [text('arrears'), format(dashboard.arrears)],
        [text('targetAmount'), format(dashboard.targetAmount)],
        [text('achieved'), format(dashboard.achieved)],
        [text('remaining'), format(dashboard.remaining)],
        [text('achievement'), dashboard.achievementPercent == null ? '—' : `${dashboard.achievementPercent.toFixed(2)}%`],
      ].map(([label, value]) => <article key={label} className="rounded-2xl border border-mis-border bg-white p-4 shadow-sm">
        <p className="text-sm text-slate-500">{label}</p><p className="mt-2 text-xl font-bold tabular-nums text-mis-navy">{value}</p>
      </article>)}
    </section>}
    <div className="flex flex-wrap items-center gap-2">
      {(['BANK', 'COMPANY'] as const).map(item => <button key={item} type="button" onClick={() => {
        setCategory(item); setOrganizationId(''); setPortfolio(null);
      }} className={`inline-flex items-center gap-2 rounded-xl px-4 py-2.5 text-sm font-semibold ${category === item ? 'bg-mis-navy text-white' : 'border border-mis-border bg-white text-slate-700'}`}>
        {item === 'BANK' ? <Landmark className="h-4 w-4" /> : <Building2 className="h-4 w-4" />}{text(item === 'BANK' ? 'banks' : 'companies')}
      </button>)}
      <label className="ms-auto flex min-w-56 items-center gap-2 rounded-xl border border-mis-control bg-white px-3">
        <Search className="h-4 w-4 text-slate-400" /><input className="min-h-10 w-full border-0 bg-transparent text-sm outline-none" value={search} onChange={e => setSearch(e.target.value)} placeholder={text('search')} />
      </label>
    </div>
    {loading && <div role="status" className="flex items-center justify-center gap-2 p-12 text-slate-500"><LoadingSpinner className="h-5 w-5" />{text('loading')}</div>}
    {error && <div role="alert" className="rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-800">
      <p>{error.networkError ? text('networkError') : error.message}</p>
      <dl className="mt-2 space-y-1 text-xs">
        <div><dt className="inline font-semibold">{text('request')}: </dt><dd className="inline break-all" dir="ltr">{error.endpoint}</dd></div>
        {error.status != null && <div><dt className="inline font-semibold">HTTP: </dt><dd className="inline">{error.status}</dd></div>}
        {error.traceId && <div><dt className="inline font-semibold">{text('reference')}: </dt><dd className="inline" dir="ltr">{error.traceId}</dd></div>}
      </dl>
      <Button fullWidth={false} variant="outline" className="mt-3" onClick={() => setRetry(x => x + 1)}>{text('retry')}</Button>
    </div>}
    {!loading && !error && !filtered.length && <p className="rounded-xl border border-dashed border-mis-control p-8 text-center text-sm text-slate-500">{text('noRows')}</p>}
    <section className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
      {filtered.map(group => {
        const organization = group.organization, totals = orgTotals(group.items);
        const currency = group.items.length && new Set(group.items.map(x => x.currencyCode)).size === 1 ? group.items[0].currencyCode : 'EGP';
        return <button key={group.id} type="button" onClick={() => {
          setOrganizationId(group.id); setPortfolio(null);
        }} className={`rounded-2xl border bg-white p-4 text-start shadow-sm transition hover:border-mis-primary ${organizationId === group.id ? 'border-mis-primary ring-2 ring-mis-primary/10' : 'border-mis-border'}`}>
          <div className="flex items-center gap-3">
            {organization.logoUrl ? <img src={organization.logoUrl} alt="" className="h-11 w-11 rounded-xl object-contain" /> :
              <span className="flex h-11 w-11 items-center justify-center rounded-xl bg-mis-pale text-mis-primary"><Building2 className="h-5 w-5" /></span>}
            <span className="min-w-0 flex-1"><b className="block truncate text-mis-navy">{ar ? organization.nameArabic || organization.nameEnglish : organization.nameEnglish || organization.nameArabic}</b>
              <small className="text-slate-500">{organization.portfolioCount} {text('portfolioCount')}</small></span>
            <Target className="h-5 w-5 text-mis-primary" />
          </div>
          <div className="mt-4 grid grid-cols-3 gap-2 text-xs">
            <span><small className="block text-slate-500">{text('targetAmount')}</small><b>{format(totals.target, currency)}</b></span>
            <span><small className="block text-slate-500">{text('achieved')}</small><b>{format(totals.achieved, currency)}</b></span>
            <span><small className="block text-slate-500">{text('remaining')}</small><b>{format(totals.target != null && totals.achieved != null ? Math.max(0, totals.target - totals.achieved) : null, currency)}</b></span>
          </div>
          <div className="mt-3 flex items-center justify-between text-xs text-slate-500"><span>{text('achievement')}</span><b>{totals.percentage == null ? '—' : `${totals.percentage.toFixed(1)}%`}</b></div>
          <div className="mt-2 h-2 overflow-hidden rounded-full bg-slate-100"><div className="h-full rounded-full bg-emerald-500" style={{ width: `${Math.min(100, Math.max(0, totals.percentage ?? 0))}%` }} /></div>
        </button>;
      })}
    </section>
    {!!organizationId && <section className="space-y-3">
      <h2 className="text-lg font-bold text-mis-navy">{text('divisions')}</h2>
      {!(dashboard?.portfolios ?? []).some(x => x.organizationId === organizationId) && <p className="rounded-xl border border-dashed border-mis-control p-5 text-sm text-slate-500">{text('noPortfolio')}</p>}
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">{(dashboard?.portfolios ?? []).filter(x => x.organizationId === organizationId).map(row =>
        <button key={row.portfolioId} type="button" onClick={() => setPortfolio(row)}
          className={`rounded-xl border bg-white p-4 text-start ${portfolio?.portfolioId === row.portfolioId ? 'border-mis-primary ring-2 ring-mis-primary/10' : 'border-mis-border'}`}>
          <b className="text-mis-navy">{ar ? row.portfolioNameArabic || row.portfolioNameEnglish : row.portfolioNameEnglish || row.portfolioNameArabic}</b>
          <p className="mt-1 text-xs text-slate-500">{row.division ?? row.portfolioCode} · {text(row.status)}</p>
        </button>)}</div>
    </section>}
    {detailLoading && <div role="status" className="flex items-center justify-center gap-2 p-8 text-slate-500"><LoadingSpinner className="h-5 w-5" />{text('loading')}</div>}
    {portfolio && detail && <section className="space-y-4 rounded-2xl border border-mis-border bg-white p-4 shadow-sm">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div><h2 className="text-lg font-bold text-mis-navy">{text('segments')}</h2><p className="text-sm text-slate-500">{text(detail.portfolio.status)}</p></div>
        <div className="flex flex-wrap gap-2">
          {detail.canEdit && detail.portfolio.status !== 'APPROVED' && detail.portfolio.status !== 'CLOSED' &&
            <Button fullWidth={false} variant="outline" disabled={busy} onClick={() => setEditing(true)}>{text('edit')}</Button>}
          {detail.canApprove && detail.portfolio.status === 'DRAFT' && <Button fullWidth={false} variant="outline" disabled={busy || !reason.trim()} onClick={() => void action('review')}>{text('review')}</Button>}
          {detail.canApprove && detail.portfolio.status === 'REVIEWED' && <Button fullWidth={false} disabled={busy || !reason.trim()} onClick={() => void action('approve')}>{text('approve')}</Button>}
          {detail.canClose && detail.portfolio.status === 'APPROVED' && <Button fullWidth={false} variant="secondary" disabled={busy || !reason.trim()} onClick={() => void action('close')}>{text('close')}</Button>}
        </div>
      </div>
      {!detail.portfolio.sourceAvailable && <p role="status" className="rounded-xl border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900">{text('sourceMissing')} {detail.portfolio.issues.map(text).join(', ')}</p>}
      <div className="overflow-x-auto"><table className="w-full min-w-[760px] text-sm">
        <thead className="bg-slate-50 text-xs text-slate-600"><tr>{[text('segment'), text('arrears'), text('target'), text('targetAmount'), text('achieved'), text('remaining'), text('achievement')].map(x => <th key={x} className="px-3 py-3 text-start">{x}</th>)}</tr></thead>
        <tbody className="divide-y divide-slate-100">{tableRows.map(row => <tr key={row.code}>
          <th className="px-3 py-3 text-start font-semibold text-mis-navy"><span dir="ltr">{row.code}</span> · {ar ? row.nameArabic : text(row.nameEnglish)}</th>
          <td className="px-3 py-3 tabular-nums">{format(row.arrears, detail.portfolio.currencyCode)}</td>
          <td className="px-3 py-3">{editing ? <input aria-label={`${row.code} ${text('target')}`} className={`${input} w-24 text-end`} type="number" min="0" max="100" step="0.0001" value={rates[row.code] ?? ''} onChange={e => setRates(old => ({ ...old, [row.code]: e.target.value }))} /> : `${row.targetPercent == null ? '—' : row.targetPercent}%`}</td>
          <td className="px-3 py-3 tabular-nums">{format(row.targetAmount, detail.portfolio.currencyCode)}</td>
          <td className="px-3 py-3 tabular-nums">{format(row.achieved, detail.portfolio.currencyCode)}</td>
          <td className="px-3 py-3 tabular-nums">{format(row.remaining, detail.portfolio.currencyCode)}
            {row.targetAmount != null && row.achieved != null && row.achieved > row.targetAmount &&
              <small className="block text-emerald-700">{ar ? 'زيادة: ' : 'Excess: '}{format(row.achieved - row.targetAmount, detail.portfolio.currencyCode)}</small>}
          </td>
          <td className="px-3 py-3 tabular-nums">{row.achievementPercent == null ? '—' : `${row.achievementPercent.toFixed(2)}%`}</td>
        </tr>)}</tbody>
        <tfoot className="border-t-2 border-mis-border bg-slate-50 font-bold"><tr>
          <th className="px-3 py-3 text-start">{ar ? 'الإجمالي' : 'Total'}</th>
          <td className="px-3 py-3 tabular-nums">{format(detail.portfolio.arrears, detail.portfolio.currencyCode)}</td><td className="px-3 py-3">—</td>
          <td className="px-3 py-3 tabular-nums">{format(detail.portfolio.targetAmount, detail.portfolio.currencyCode)}</td>
          <td className="px-3 py-3 tabular-nums">{format(detail.portfolio.achieved, detail.portfolio.currencyCode)}</td>
          <td className="px-3 py-3 tabular-nums">{format(detail.portfolio.remaining, detail.portfolio.currencyCode)}
            {detail.portfolio.targetAmount != null && detail.portfolio.achieved != null && detail.portfolio.achieved > detail.portfolio.targetAmount &&
              <small className="block text-emerald-700">{ar ? 'زيادة: ' : 'Excess: '}{format(detail.portfolio.achieved - detail.portfolio.targetAmount, detail.portfolio.currencyCode)}</small>}
          </td>
          <td className="px-3 py-3 tabular-nums">{detail.portfolio.achievementPercent == null ? '—' : `${detail.portfolio.achievementPercent.toFixed(2)}%`}</td>
        </tr></tfoot>
      </table></div>
      {(editing || detail.canApprove) && <div className="flex flex-wrap items-end gap-3">
        <label className="min-w-64 flex-1 space-y-1 text-sm"><span>{text('reason')}</span><input className={`${input} w-full`} maxLength={500} value={reason} onChange={e => setReason(e.target.value)} /></label>
        {editing && <><Button fullWidth={false} disabled={busy || !reason.trim()} onClick={() => void save()}>{text('save')}</Button>
          <Button fullWidth={false} variant="ghost" disabled={busy} onClick={() => { setEditing(false); setRates(Object.fromEntries(tableRows.map(x => [x.code, x.targetPercent?.toString() ?? '']))); }}>{text('cancel')}</Button></>}
      </div>}
      {detail.history.length > 0 && <details className="rounded-xl border border-mis-border p-3"><summary className="cursor-pointer font-semibold text-mis-navy">{text('history')}</summary>
        <div className="mt-3 space-y-2">{detail.history.map(item => <details key={item.id} className="rounded-lg border border-slate-100 p-2 text-xs text-slate-600">
          <summary className="cursor-pointer">{new Intl.DateTimeFormat(ar ? 'ar-EG' : 'en-GB', { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(item.occurredAt))} · {text(item.action)} · {text(item.status)} · {item.reason}</summary>
          <div className="mt-2 grid gap-2 sm:grid-cols-2"><pre className="overflow-auto rounded bg-slate-50 p-2">{item.beforeJson ?? '—'}</pre><pre className="overflow-auto rounded bg-slate-50 p-2">{item.afterJson}</pre></div>
        </details>)}</div>
      </details>}
    </section>}
  </main>;
}
