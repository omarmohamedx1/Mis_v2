import { normalizeScoreClassification, type ScoreClassification } from '../../features/collections/scoreScope';
import { ProfessionalSelect } from '../../components/forms/ProfessionalSelect';
import { ArrowLeft, ChevronDown, ChevronUp, Pencil, Save, X } from 'lucide-react';
import { Fragment, useCallback, useEffect, useState, type ChangeEvent, type MouseEvent } from 'react';
import { Link, Navigate, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { useActionDialog } from '../../components/common/useActionDialog';
import { ErrorState } from '../../components/common/ErrorState';
import { LoadingSpinner } from '../../components/common/LoadingSpinner';
import { PageHeader } from '../../components/common/PageHeader';
import { BankLogo } from '../../features/collections/components/BankLogo';
import { CollectionScoreSourceEditor } from '../../features/collections/components/CollectionScoreSourceEditor';
import { useCollectionsLocalization } from '../../features/collections/localization/collectionsTranslations';
import { displayPrimary, isUuid } from '../../features/collections/organizationClassification';
import { collectionsService } from '../../features/collections/services/collectionsService';
import type { CollectionScoreBucket, CollectionScoreCell, CollectionScoreDashboard, CollectionScoreField, CollectionScorePeriods, SaveCollectionScoreBucket } from '../../features/collections/types/score';
import { scoreCalculationText } from '../../features/collections/scoreCalculationText';
import { validTargetPeriod } from '../../features/collections/bankTargetDraft';

type DraftCell = Record<CollectionScoreField, string> & { category: string };
type BucketDrafts = Record<string, DraftCell[]>;

const columns: { field: CollectionScoreField | null; labelKey: string }[] = [
  { field: null, labelKey: 'scoreColumnBKT' },
  { field: 'caseCount', labelKey: 'scoreColumnCases' },
  { field: 'actualBalance', labelKey: 'scoreColumnActualBalance' },
  { field: 'targetPercent', labelKey: 'scoreColumnTargetPercent' },
  { field: 'targetBalance', labelKey: 'scoreColumnTargetBalance' },
  { field: 'missing', labelKey: 'scoreColumnMissing' },
  { field: 'percent', labelKey: 'scoreColumnPercent' },
  { field: 'weight', labelKey: 'scoreColumnWeight' },
  { field: 'actualVsTarget', labelKey: 'scoreColumnActualVsTarget' },
  { field: 'score', labelKey: 'scoreColumnScore' },
];

const numericFields: CollectionScoreField[] = [
  'caseCount', 'actualBalance', 'targetPercent', 'targetBalance', 'missing', 'percent', 'weight', 'actualVsTarget', 'score',
];

function toDraft(cell: CollectionScoreCell): DraftCell {
  return {
    category: cell.category,
    caseCount: cell.caseCount?.toString() ?? '',
    actualBalance: cell.actualBalance?.toString() ?? '',
    targetPercent: cell.targetPercent?.toString() ?? '',
    targetBalance: cell.targetBalance?.toString() ?? '',
    missing: cell.missing?.toString() ?? '',
    percent: cell.percent?.toString() ?? '',
    weight: cell.weight?.toString() ?? '',
    actualVsTarget: cell.actualVsTarget?.toString() ?? '',
    score: cell.score?.toString() ?? '',
  };
}

function toSaveCell(draft: DraftCell): CollectionScoreCell {
  const parsed = (field: CollectionScoreField) => {
    const raw = draft[field].trim();
    return raw === '' ? null : Number(raw);
  };
  const count = parsed('caseCount');
  return {
    category: draft.category,
    caseCount: count === null ? null : Number.parseInt(draft.caseCount, 10),
    actualBalance: parsed('actualBalance'),
    targetPercent: parsed('targetPercent'),
    targetBalance: parsed('targetBalance'),
    missing: parsed('missing'),
    percent: parsed('percent'),
    weight: parsed('weight'),
    actualVsTarget: parsed('actualVsTarget'),
    score: parsed('score'),
  };
}

function validateDraft(drafts: DraftCell[], ct: (key: string) => string) {
  const errors: string[] = [];
  for (const draft of drafts) {
    for (const field of numericFields) {
      if (!isEditable(draft.category, field)) continue;
      const raw = draft[field].trim();
      if (!raw) continue;
      const value = Number(raw);
      if (!Number.isFinite(value)) {
        errors.push(ct('scoreValidationNumber'));
        continue;
      }
      if (field === 'caseCount' && (!/^\d+$/.test(raw) || !Number.isSafeInteger(value) || value > 2147483647)) errors.push(ct('scoreValidationCases'));
      if (['actualBalance', 'targetBalance', 'missing', 'weight', 'score'].includes(field) && value < 0) errors.push(ct('scoreValidationNonNegative'));
      if (['targetPercent', 'percent'].includes(field) && (value < 0 || value > 100)) errors.push(ct('scoreValidationPercent'));
      const maxDecimals = ['actualBalance', 'targetBalance', 'missing'].includes(field) ? 2
        : ['targetPercent', 'percent'].includes(field) ? 4 : 6;
      const decimals = raw.includes('.') ? raw.length - raw.indexOf('.') - 1 : 0;
      if (decimals > maxDecimals) errors.push(ct('scoreValidationPrecision').replace('{digits}', String(maxDecimals)));
    }
  }
  return [...new Set(errors)];
}

function formatCell(value: number | null, field: CollectionScoreField, locale: string) {
  if (value === null || value === undefined) return '—';
  const formatted = new Intl.NumberFormat(locale, {
    minimumFractionDigits: ['targetPercent', 'percent', 'actualVsTarget', 'score', 'weight'].includes(field) ? 2 : 0,
    maximumFractionDigits: field === 'caseCount' ? 0
      : ['actualBalance', 'targetBalance', 'missing'].includes(field) ? 2
        : 2,
  }).format(Math.abs(value));
  const percentage = ['targetPercent', 'percent', 'actualVsTarget'].includes(field);
  return `${value < 0 ? percentage ? `-${formatted}` : `(${formatted})` : formatted}${percentage ? '%' : ''}`;
}

function isEditable(category: string, field: CollectionScoreField) {
  return category !== 'STAB' && (field === 'targetPercent' || field === 'weight');
}

function useScoreDashboard(organizationId: string, portfolio: ScoreClassification, portfolioId: string) {
  const [periods, setPeriods] = useState<CollectionScorePeriods>();
  const [searchParams] = useSearchParams();
  const [reportingPeriod, setReportingPeriod] = useState(() => searchParams.get('reportingPeriod') ?? '');
  const [dashboard, setDashboard] = useState<CollectionScoreDashboard>();
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(false);
  const [retryToken, setRetryToken] = useState(0);

  const retry = useCallback(() => setRetryToken(value => value + 1), []);

  useEffect(() => {
    let active = true;
    setLoading(true);
    setError(false);
    setDashboard(undefined);

    void (async () => {
      try {
        const availablePeriods = await collectionsService.scorePeriods(organizationId, portfolio, portfolioId);
        const selectedPeriod = validTargetPeriod(reportingPeriod)
          ? reportingPeriod
          : availablePeriods.currentPeriod;
        const scoreDashboard = await collectionsService.scoreDashboard(organizationId, portfolio, portfolioId, selectedPeriod);
        if (!active) return;
        setPeriods({ ...availablePeriods, periods: [...new Set([selectedPeriod, ...availablePeriods.periods])].sort().reverse() });
        setReportingPeriod(selectedPeriod);
        setDashboard(scoreDashboard);
      } catch {
        if (active) setError(true);
      } finally {
        if (active) setLoading(false);
      }
    })();

    return () => { active = false; };
  }, [organizationId, portfolio, portfolioId, reportingPeriod, retryToken]);

  const changePeriod = useCallback((period: string) => setReportingPeriod(period), []);
  const reload = useCallback(() => setRetryToken(value => value + 1), []);
  return { periods, reportingPeriod, dashboard, loading, error, retry, changePeriod, reload };
}

export function CollectionsScoreDashboardPage() {
  const { organizationId = '', portfolioType = '', portfolioId = '' } = useParams();
  return <ScoreDashboard key={`${organizationId}/${portfolioType}/${portfolioId}`} />;
}

function ScoreDashboard() {
  const navigate = useNavigate();
  const actionDialog = useActionDialog();
  const { ct, language, isRtl } = useCollectionsLocalization();
  const { organizationId = '', portfolioType = '', portfolioId = '' } = useParams();
  const portfolio = normalizeScoreClassification(portfolioType);
  const { periods, reportingPeriod, dashboard, loading, error, retry, changePeriod, reload } =
    useScoreDashboard(organizationId, portfolio ?? 'ACT', portfolioId);
  const [expanded, setExpanded] = useState<Set<string>>(() => new Set());
  const [editing, setEditing] = useState<BucketDrafts>({});
  const [bucketErrors, setBucketErrors] = useState<Record<string, string[]>>({});
  const [saveError, setSaveError] = useState('');
  const [saveSuccess, setSaveSuccess] = useState('');
  const [savingBucket, setSavingBucket] = useState('');
  const [newMonth, setNewMonth] = useState('');
  const locale = language === 'ar' ? 'ar-EG-u-nu-latn' : 'en';
  const dirty = Object.keys(editing).length > 0;

  useEffect(() => {
    if (!dirty) return;
    const warn = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = '';
    };
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [dirty]);

  const confirmNavigation = useCallback((event: MouseEvent<HTMLAnchorElement>) => {
    if (!dirty || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    const destination = event.currentTarget.getAttribute('href');
    void actionDialog.confirm(ct('scoreUnsavedConfirm')).then(confirmed => {
      if (confirmed && destination) navigate(destination);
    });
  }, [ct, dirty, actionDialog.confirm, navigate]);

  const toggleBucket = (code: string) => setExpanded(current => {
    const next = new Set(current);
    if (next.has(code)) next.delete(code);
    else next.add(code);
    return next;
  });

  const startEditing = (bucket: CollectionScoreBucket) => {
    setEditing(current => ({ ...current, [bucket.code]: bucket.categories.map(toDraft) }));
    setExpanded(current => new Set(current).add(bucket.code));
    setBucketErrors(current => ({ ...current, [bucket.code]: [] }));
    setSaveError('');
    setSaveSuccess('');
  };

  const cancelEditing = (bucket: string) => {
    setEditing(current => {
      const next = { ...current };
      delete next[bucket];
      return next;
    });
    setBucketErrors(current => ({ ...current, [bucket]: [] }));
  };

  const changeDraft = (bucket: string, rowIndex: number, field: CollectionScoreField, event: ChangeEvent<HTMLInputElement>) => {
    setEditing(current => ({
      ...current,
      [bucket]: current[bucket].map((row, index) => index === rowIndex ? { ...row, [field]: event.target.value } : row),
    }));
    setBucketErrors(current => ({ ...current, [bucket]: [] }));
    setSaveError('');
    setSaveSuccess('');
  };

  const save = async (bucket: CollectionScoreBucket) => {
    const drafts = editing[bucket.code];
    if (!drafts || !dashboard) return;
    const errors = validateDraft(drafts, ct);
    if (errors.length) {
      setBucketErrors(current => ({ ...current, [bucket.code]: errors }));
      return;
    }

    const request: SaveCollectionScoreBucket = {
      reportingPeriod,
      expectedVersion: bucket.version,
      categories: drafts.map(toSaveCell),
    };
    setSavingBucket(bucket.code);
    setSaveError('');
    setSaveSuccess('');
    try {
      await collectionsService.saveScoreBucket(organizationId, dashboard.portfolioType, portfolioId, bucket.code, request);
      cancelEditing(bucket.code);
      setSaveSuccess(ct('scoreSaveSuccess'));
      reload();
    } catch {
      setSaveError(ct('scoreSaveError'));
    } finally {
      setSavingBucket('');
    }
  };

  if (!isUuid(organizationId)) return <Navigate to="/collections/score" replace />;
  if (!portfolio || !isUuid(portfolioId)) return <Navigate to={`/collections/score/${organizationId}/${portfolioType}`} replace />;
  if (loading) return <div className="flex min-h-72 items-center justify-center"><LoadingSpinner /></div>;
  if (error || !dashboard || !periods) {
    return <ErrorState description={ct('scoreLoadError')} onRetry={retry} retryLabel={ct('scoreRetry')} title={ct('score')} />;
  }

  const organizationName = language === 'ar'
    ? dashboard.organization.nameArabic || dashboard.organization.nameEnglish
    : dashboard.organization.nameEnglish || dashboard.organization.nameArabic;
  const portfolioLabel = ct(`scorePortfolio${portfolio}`);
  const numberFormat = new Intl.NumberFormat(locale, { maximumFractionDigits: 2 });
  const periodAvailable = !dashboard.buckets.some(bucket => bucket.issues?.includes('MISSING_PERIOD_SOURCE'));
  const summary = [
    { label: ct('scoreTotalOutstanding'), value: dashboard.summary.totalOutstanding },
    { label: ct('scoreTotalDue'), value: dashboard.summary.totalDueAmount },
    { label: ct('scorePaid'), value: dashboard.summary.paid },
    { label: ct('scoreUpperTable'), value: dashboard.summary.upperTableScore },
    { label: ct('scoreAll'), value: dashboard.summary.scoreAll },
  ];
  const analysis = dashboard.workbookAnalysis;
  const formulaSummary: { label: string; value: number | null }[] = [
    { label: ct('scoreBalanceScore'), value: analysis?.balanceScore ?? null },
    { label: ct('scoreDueScore'), value: analysis?.dueScore ?? null },
    { label: ct('scoreDetailedScore'), value: analysis?.detailedFinalScore ?? null },
    { label: ct('scoreAll'), value: analysis?.scoreAll ?? null },
  ];
  const amount = (value: number | null) => formatCell(value, 'actualBalance', locale);
  const percent = (value: number | null) => formatCell(value, 'percent', locale);
  const fractionPercent = (value: number | null) => formatCell(value === null ? null : value * 100, 'percent', locale);
  const score = (value: number | null) => formatCell(value, 'score', locale);
  const formulaReconciliation: { label: string; value: string | null }[] = analysis ? [
    { label: ct('scoreBkt1To5Cases'), value: analysis.bkt1To5CaseCount === null ? null : numberFormat.format(analysis.bkt1To5CaseCount) },
    { label: ct('scoreNonForwardCases'), value: analysis.nonForwardCaseCount === null ? null : numberFormat.format(analysis.nonForwardCaseCount) },
    { label: ct('scoreNonForwardShareBkt1To5'), value: fractionPercent(analysis.nonForwardShareWithinBkt1To5) },
    { label: ct('scoreTotalCases'), value: analysis.totalCaseCount === null ? null : numberFormat.format(analysis.totalCaseCount) },
    { label: ct('scoreNonForwardShareTotal'), value: fractionPercent(analysis.nonForwardShareOfTotalCases) },
  ] : [];

  return (
    <div className="mx-auto max-w-[1480px]" dir={isRtl ? 'rtl' : 'ltr'}>
      {actionDialog.dialog}
      <Link
        className="mb-5 inline-flex items-center gap-2 text-sm font-semibold text-mis-primary hover:text-mis-deep"
        onClick={confirmNavigation}
        to={`/collections/score/${organizationId}`}
      >
        <ArrowLeft className="h-4 w-4 rtl:rotate-180" />
        {ct('scoreBackToOrganization')}
      </Link>

      <PageHeader
        eyebrow={ct('scoreDashboard')}
        title={(
          <span className="flex min-w-0 flex-wrap items-center gap-4">
            <BankLogo
              className="h-16 w-16 shrink-0 rounded-2xl"
              code={dashboard.organization.code}
              logoUrl={dashboard.organization.logoUrl ?? undefined}
              name={organizationName}
            />
            <span className="min-w-0">
              <span className="block truncate">{organizationName}</span>
              <span className="mt-1 block text-base font-semibold text-mis-primary">{portfolioLabel}</span>
              <span className="mt-1 block text-sm font-medium text-slate-500">{language === 'ar' ? dashboard.portfolio.nameArabic : dashboard.portfolio.nameEnglish} · {dashboard.portfolio.code}</span>
            </span>
          </span>
        )}
        actions={(
          <label className="flex min-h-11 items-center gap-2 text-sm text-slate-600">
            <span className="shrink-0">{ct('scoreReportingPeriod')}</span>
            <ProfessionalSelect
              aria-label={ct('scoreReportingPeriod')}
              className="w-40 font-semibold"
              onChange={async event => {
                const nextPeriod = event.target.value;
                if (!dirty) {
                  changePeriod(nextPeriod);
                } else if (await actionDialog.confirm(ct('scoreUnsavedConfirm'))) {
                  setEditing({});
                  setBucketErrors({});
                  changePeriod(nextPeriod);
                }
              }}
              value={reportingPeriod}
            >
              {periods.periods.map(period => <option key={period} value={period}>{period}</option>)}
            </ProfessionalSelect>
          </label>
        )}
      />

      {dashboard.canEdit ? <form className="mb-5 flex flex-wrap items-center gap-3" onSubmit={async event => {
        event.preventDefault();
        if (!validTargetPeriod(newMonth) || (dirty && !await actionDialog.confirm(ct('scoreUnsavedConfirm')))) return;
        setEditing({}); setBucketErrors({}); setSaveError(''); setSaveSuccess(''); changePeriod(newMonth);
      }}>
        <label className="text-sm text-slate-600">{language === 'ar' ? 'فتح شهر آخر (YYYY-MM)' : 'Open another month (YYYY-MM)'}
          <input aria-label={language === 'ar' ? 'شهر جديد' : 'New reporting month'} className="ms-2 w-32 rounded-xl border border-mis-control px-3 py-2" dir="ltr" placeholder="YYYY-MM" value={newMonth} onChange={event => setNewMonth(event.target.value)} />
        </label>
        <button className="rounded-xl border border-mis-control px-4 py-2 text-sm font-semibold disabled:opacity-50" disabled={!validTargetPeriod(newMonth)}>{language === 'ar' ? 'فتح الشهر' : 'Open month'}</button>
      </form> : null}

      <section aria-label={ct('scoreSummary')} className="mb-7 grid gap-4 sm:grid-cols-3 lg:grid-cols-5">
        {summary.map(item => (
          <article className="rounded-2xl border border-mis-border bg-white p-5 shadow-sm" key={item.label}>
            <p className="text-sm font-semibold text-slate-500">{item.label}</p>
            <p className="mt-3 text-2xl font-bold text-mis-navy" dir="ltr">
              {item.value === null ? (language === 'ar' ? 'غير متاح' : 'Unavailable') : numberFormat.format(item.value)}
            </p>
          </article>
        ))}
      </section>

      {dashboard.financialTarget && <section aria-label={language === 'ar' ? 'المستهدفات المالية المعتمدة' : 'Approved financial targets'}
        className="mb-7 rounded-2xl border border-mis-border bg-white p-5 shadow-sm">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
          <h2 className="font-bold text-mis-navy">{language === 'ar' ? 'المستهدفات المالية المعتمدة' : 'Approved financial targets'}</h2>
          <Link className="text-sm font-semibold text-mis-primary" to="/collections/score/targets">
            {language === 'ar' ? 'لوحة المستهدفات' : 'Target Dashboard'}
          </Link>
        </div>
        <p className="mb-3 text-xs text-slate-500">
          {language === 'ar'
            ? 'مقاييس مستقلة عن معادلات التقييم. لا تغيّر مدخلات Score أو أوزانه.'
            : 'Separate financial metrics; Score formulas, inputs, and weights are unchanged.'}
        </p>
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
          {[
            [language === 'ar' ? 'المتأخرات' : 'Arrears', dashboard.financialTarget.arrears],
            [language === 'ar' ? 'المستهدف' : 'Target Amount', dashboard.financialTarget.targetAmount],
            [language === 'ar' ? 'المحقق' : 'Achieved', dashboard.financialTarget.achieved],
            [language === 'ar' ? 'المتبقي' : 'Remaining', dashboard.financialTarget.remaining],
            [language === 'ar' ? 'نسبة التحقيق' : 'Achievement', dashboard.financialTarget.achievementPercent],
          ].map(([label, value]) => <article key={String(label)} className="rounded-xl bg-slate-50 p-3">
            <p className="text-xs font-semibold text-slate-500">{label}</p>
            <p className="mt-2 text-lg font-bold text-mis-navy" dir="ltr">
              {value == null ? (language === 'ar' ? 'غير متاح' : 'Unavailable') : `${numberFormat.format(Number(value))}${label === (language === 'ar' ? 'نسبة التحقيق' : 'Achievement') ? '%' : ''}`}
            </p>
          </article>)}
        </div>
      </section>}

      {analysis ? (
        <details className="mb-6 rounded-2xl border border-mis-border bg-white p-4 shadow-sm">
          <summary className="cursor-pointer font-semibold text-mis-navy">{ct('scoreFormulaDetails')}</summary>
          <div className="mt-4 space-y-4">
            <p className="rounded-xl border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900" role="status">
              {ct('scoreIssueMISSING_RECONCILIATION_BENCHMARKS')}
            </p>
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
              {formulaSummary.map(item => (
                <article className="rounded-xl bg-slate-50 p-3" key={item.label}>
                  <p className="text-xs font-semibold text-slate-500">{item.label}</p>
                  <p className="mt-2 text-lg font-bold text-mis-navy" dir="ltr">{score(item.value)}</p>
                </article>
              ))}
            </div>
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
              {formulaReconciliation.map(({ label, value }) => (
                <article className="rounded-xl bg-slate-50 p-3" key={label}>
                  <p className="text-xs font-semibold text-slate-500">{label}</p>
                  <p className="mt-2 text-lg font-bold text-mis-navy" dir="ltr">{value ?? (language === 'ar' ? 'غير متاح' : 'Unavailable')}</p>
                </article>
              ))}
            </div>
            <div className="overflow-x-auto rounded-xl border border-slate-200">
              <table className="min-w-[1080px] w-full border-collapse text-sm">
                <thead className="bg-slate-100 text-xs font-bold text-slate-600">
                  <tr>
                    {[ct('scoreColumnBKT'), ct('scoreCategories'), ct('scoreColumnActualBalance'), ct('scoreBalanceShare'),
                      ct('scoreColumnTargetPercent'), ct('scoreActualPercent'), ct('scoreAchievement'), ct('scoreColumnWeight'),
                      ct('scoreColumnScore'), ct('scoreReferenceScore'), ct('scoreReferenceDifference')].map(label => (
                      <th className="whitespace-nowrap border-b border-slate-200 px-3 py-3 text-end first:text-start" key={label}>{label}</th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {analysis.detailedBuckets.map(bucket => (
                    <Fragment key={bucket.code}>
                      {bucket.categories.map((cell, index) => (
                        <tr className="border-b border-slate-100 last:border-b-0" key={`${bucket.code}-${cell.category}`}>
                          <th className="whitespace-nowrap px-3 py-2 text-start font-semibold text-mis-navy" scope="row">
                            {index === 0 ? bucket.code.replace('BKT', 'BKT ') : ''}
                          </th>
                          <td className="whitespace-nowrap px-3 py-2 text-end">{ct(`scoreCategory${cell.category}`)}</td>
                          <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{index === 0 ? amount(bucket.balance) : '—'}</td>
                          <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{index === 0 ? fractionPercent(bucket.balanceShare) : '—'}</td>
                          <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{percent(cell.targetPercent)}</td>
                          <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{percent(cell.actualPercent)}</td>
                          <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{fractionPercent(cell.achievementRatio)}</td>
                          <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{formatCell(cell.weight, 'weight', locale)}</td>
                          <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{score(cell.score)}</td>
                          <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{score(bucket.referenceScore)}</td>
                          <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{score(bucket.referenceDifference)}</td>
                        </tr>
                      ))}
                      <tr className="border-b border-slate-200 bg-slate-50 font-semibold">
                        <td className="px-3 py-2 text-start" colSpan={8}>{ct('scoreDetailedSubtotal')} · {bucket.code}</td>
                        <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{score(bucket.score)}</td>
                        <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{score(bucket.referenceScore)}</td>
                        <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{score(bucket.referenceDifference)}</td>
                      </tr>
                    </Fragment>
                  ))}
                </tbody>
              </table>
            </div>
            <div className="overflow-x-auto rounded-xl border border-slate-200">
              <table className="min-w-[850px] w-full border-collapse text-sm">
                <thead className="bg-slate-100 text-xs font-bold text-slate-600">
                  <tr>
                    {[ct('scoreTotalDue'), ct('scoreSystemCases'), ct('scoreColumnTargetPercent'), ct('scoreColumnTargetBalance'),
                      ct('scorePaid'), ct('scoreActualPercent'), ct('scoreAchievement'), ct('scoreColumnScore'), ct('scoreColumnWeight')].map(label => (
                      <th className="whitespace-nowrap border-b border-slate-200 px-3 py-3 text-end first:text-start" key={label}>{label}</th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  <tr>
                    <td className="px-3 py-2 text-start">{amount(analysis.due.totalDues)}</td>
                    <td className="px-3 py-2 text-end tabular-nums">{analysis.due.caseCount ?? '—'}</td>
                    <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{percent(analysis.due.targetPercent)}</td>
                    <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{amount(analysis.due.targetBalance)}</td>
                    <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{amount(analysis.due.paid)}</td>
                    <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{percent(analysis.due.actualPercent)}</td>
                    <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{fractionPercent(analysis.due.achievementRatio)}</td>
                    <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{score(analysis.due.score)}</td>
                    <td className="px-3 py-2 text-end tabular-nums" dir="ltr">{formatCell(analysis.due.weight, 'weight', locale)}</td>
                  </tr>
                </tbody>
              </table>
            </div>
            <p className="text-sm text-slate-600">
              {ct('scoreBalanceWeight')}: <bdi dir="ltr">{percent(analysis.balanceWeight)}</bdi>
              {' · '}{ct('scoreDueWeight')}: <bdi dir="ltr">{percent(analysis.dueWeight)}</bdi>
              {' · '}{ct('scoreReferenceDifference')}: <bdi dir="ltr">{score(analysis.referenceDifference)}</bdi>
            </p>
          </div>
        </details>
      ) : null}

      <div className="mb-5 flex flex-wrap gap-4 text-sm text-slate-600">
        <span>{ct('scoreSystemCases')}: <b>{numberFormat.format(dashboard.summary.systemCaseCount)}</b></span>
        <span>{ct('scorePeriodCases')}: <b>{periodAvailable ? numberFormat.format(dashboard.summary.periodCaseCount) : '—'}</b></span>
        {dashboard.summary.unclassifiedCaseCount > 0 ? <span className="text-amber-800">{ct('scoreUnclassified')}: <b>{numberFormat.format(dashboard.summary.unclassifiedCaseCount)}</b></span> : null}
        {dashboard.summary.unmappedSystemCaseCount > 0 ? <span className="text-amber-800">{ct('scoreUnmappedSystemCases')}: <b>{numberFormat.format(dashboard.summary.unmappedSystemCaseCount)}</b></span> : null}
      </div>
      {!periodAvailable ? <p className="mb-5 rounded-xl border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900" role="status">{ct('scoreIssueMISSING_PERIOD_SOURCE')}</p> : null}
      {dashboard.canEditTargets && !dirty ? <CollectionScoreSourceEditor key={reportingPeriod} organizationId={organizationId} portfolioType={portfolio} portfolioId={portfolioId} reportingPeriod={reportingPeriod} onSaved={reload} /> : null}

      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 className="text-xl font-bold text-mis-navy">{ct('scoreDashboard')}</h2>
          <p className="mt-1 max-w-5xl text-sm leading-6 text-slate-600" role="status">{scoreCalculationText(dashboard, language === 'ar')}</p>
          <p className="mt-1 text-sm text-slate-500">{ct('scoreCalculatedHelp')}</p>
          <p className="mt-1 text-sm text-slate-500">{dashboard.usesReferenceDefaults ? ct('scoreDefaultsHelp') : language === 'ar'
            ? 'حدد مستهدفات وأوزان الجهة المعتمدة لهذا الشهر. الخانات الفارغة غير مهيأة، ولا يتم نسخ قيم بنك آخر.'
            : 'Enter this entity’s approved targets and weights for this month. Blank fields are unconfigured; another bank’s values are not copied.'}</p>
        </div>
        {saveSuccess ? <p className="text-sm font-semibold text-emerald-700" role="status">{saveSuccess}</p> : null}
        {saveError ? <p className="text-sm font-semibold text-red-700" role="alert">{saveError}</p> : null}
      </div>

      <section aria-label={ct('scoreBktGroups')} className="space-y-4">
        {dashboard.buckets.map(bucket => {
          const isExpanded = expanded.has(bucket.code);
          const drafts = editing[bucket.code];
          const validationErrors = bucketErrors[bucket.code] ?? [];
          return (
            <article className="overflow-hidden rounded-2xl border border-mis-border bg-white shadow-sm" key={bucket.code}>
              <div className="flex flex-wrap items-center justify-between gap-3 bg-slate-50 p-4 sm:px-5">
                <button
                  aria-controls={`${bucket.code}-table`}
                  aria-expanded={isExpanded}
                  className="flex min-w-0 flex-1 items-center gap-3 text-start"
                  onClick={() => toggleBucket(bucket.code)}
                  type="button"
                >
                  {isExpanded ? <ChevronUp className="h-5 w-5 shrink-0 text-mis-primary" /> : <ChevronDown className="h-5 w-5 shrink-0 text-mis-primary" />}
                  <span className="text-lg font-bold text-mis-navy" dir="ltr">{bucket.code.replace('BKT', 'BKT ')}</span>
                  <span className="rounded-full bg-mis-pale px-2.5 py-1 text-xs font-semibold text-mis-primary">
                    {ct('scoreSystemCases')}: {numberFormat.format(bucket.systemCaseCount)}
                  </span>
                  <span className="text-sm font-semibold text-mis-navy">{ct('scoreBucketScore')}: {formatCell(bucket.score, 'score', locale)}</span>
                </button>
                {dashboard.canEdit && !drafts ? (
                  <button
                    className="inline-flex min-h-10 items-center gap-2 rounded-xl border border-mis-control bg-white px-3 py-2 text-sm font-semibold text-mis-navy hover:border-mis-primary hover:text-mis-primary disabled:cursor-not-allowed disabled:opacity-50"
                    disabled={!dashboard.canEditTargets}
                    data-tooltip={!dashboard.canEditTargets ? (language === 'ar' ? 'النتائج المحسوبة للقراءة؛ يلزم تجهيز واعتماد مدخلات الفترة.' : 'Calculated results are read-only; prepare and approve period inputs.') : undefined}
                    onClick={() => startEditing(bucket)}
                    type="button"
                  >
                    <Pencil className="h-4 w-4" />
                    {ct('scoreEditNumbers')}
                  </button>
                ) : null}
              </div>

              {isExpanded ? (
                <div className="p-3 sm:p-5" id={`${bucket.code}-table`}>
                  {bucket.issues?.length ? <ul className="mb-3 space-y-1 rounded-xl bg-amber-50 p-3 text-sm text-amber-900">{bucket.issues.map(issue => <li key={issue}>{ct(`scoreIssue${issue}`)}</li>)}</ul> : null}
                  <div className="overflow-x-auto rounded-xl border border-slate-200">
                    <table className="min-w-[1180px] w-full border-collapse text-sm">
                      <thead className="bg-slate-100 text-start text-xs font-bold uppercase text-slate-600">
                        <tr>
                          {columns.map(column => (
                            <th className={`whitespace-nowrap border-b border-slate-200 px-3 py-3 ${column.field ? 'text-end' : 'text-start'}`} key={column.labelKey}>
                              {ct(column.labelKey)}
                            </th>
                          ))}
                        </tr>
                      </thead>
                      <tbody>
                        <tr className="bg-slate-900 font-bold text-white">
                          <th className="px-3 py-3 text-start" scope="row">{ct('scoreBucketTotal')}</th>
                          {numericFields.map(field => {
                            const value = field === 'caseCount' ? bucket.caseCount : field === 'actualBalance' ? bucket.actualBalance
                              : field === 'targetPercent' ? 100 : field === 'targetBalance' ? bucket.targetBalance
                                : field === 'weight' ? bucket.weight : field === 'score' ? bucket.score : null;
                            return <td className="whitespace-nowrap px-3 py-3 text-end tabular-nums" key={field}><bdi dir="ltr">{formatCell(value, field, locale)}</bdi></td>;
                          })}
                        </tr>
                        {bucket.categories.map((cell, rowIndex) => {
                          const draft = drafts?.[rowIndex];
                          return (
                            <tr className={`border-b border-slate-200 last:border-b-0 ${cell.category === 'STAB' ? 'bg-lime-100' : cell.category === 'BWD' ? 'bg-sky-100' : cell.category === 'FWD' ? 'bg-red-100' : 'bg-white'}`} key={cell.category}>
                              <th className="whitespace-nowrap px-3 py-3 text-start font-semibold text-mis-navy" scope="row">
                                {ct(`scoreCategory${cell.category}`)}
                              </th>
                              {numericFields.map(field => (
                                <td className="min-w-28 px-3 py-2 text-end tabular-nums text-slate-700" key={field}>
                                  {draft && isEditable(cell.category, field) ? (
                                    <input
                                      aria-label={`${ct(`scoreCategory${cell.category}`)} · ${ct(columns.find(column => column.field === field)?.labelKey ?? field)}`}
                                      className="h-10 w-28 rounded-lg border border-mis-control bg-white px-2 text-end text-sm outline-none focus:border-mis-primary focus:ring-2 focus:ring-mis-primary/10"
                                      inputMode={field === 'caseCount' ? 'numeric' : 'decimal'}
                                      onChange={event => changeDraft(bucket.code, rowIndex, field, event)}
                                      placeholder="—"
                                      type="text"
                                      value={draft[field]}
                                    />
                                  ) : <bdi dir="ltr">{formatCell(cell[field], field, locale)}</bdi>}
                                </td>
                              ))}
                            </tr>
                          );
                        })}
                      </tbody>
                    </table>
                  </div>

                  {validationErrors.length ? (
                    <ul className="mt-3 space-y-1 text-sm text-red-700" role="alert">
                      {validationErrors.map((message, index) => <li key={`${message}-${index}`}>{message}</li>)}
                    </ul>
                  ) : null}

                  {drafts ? (
                    <div className="mt-4 flex flex-wrap items-center gap-2">
                      <button
                        className="inline-flex min-h-10 items-center gap-2 rounded-xl bg-mis-primary px-4 py-2 text-sm font-semibold text-white hover:bg-mis-deep disabled:opacity-60"
                        disabled={savingBucket === bucket.code}
                        onClick={() => void save(bucket)}
                        type="button"
                      >
                        {savingBucket === bucket.code ? <LoadingSpinner /> : <Save className="h-4 w-4" />}
                        {ct('scoreSave')}
                      </button>
                      <button
                        className="inline-flex min-h-10 items-center gap-2 rounded-xl border border-mis-control bg-white px-4 py-2 text-sm font-semibold text-slate-700 hover:bg-slate-50"
                        onClick={async () => {
                          if (await actionDialog.confirm(ct('scoreCancelConfirm'))) cancelEditing(bucket.code);
                        }}
                        type="button"
                      >
                        <X className="h-4 w-4" />
                        {ct('scoreCancel')}
                      </button>
                    </div>
                  ) : null}
                </div>
              ) : null}
            </article>
          );
        })}
      </section>
    </div>
  );
}
