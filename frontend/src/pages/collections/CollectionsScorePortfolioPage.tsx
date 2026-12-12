import { normalizeScoreClassification } from '../../features/collections/scoreScope';
import { ArrowLeft, ArrowRight, BriefcaseBusiness, Building2, Car, CreditCard, Landmark, Layers3, WalletCards } from 'lucide-react';
import { useCallback, useEffect, useState, type ComponentType } from 'react';
import { Link, Navigate, useParams } from 'react-router-dom';
import { EmptyState } from '../../components/common/EmptyState';
import { ErrorState } from '../../components/common/ErrorState';
import { LoadingSpinner } from '../../components/common/LoadingSpinner';
import { PageHeader } from '../../components/common/PageHeader';
import { BankLogo } from '../../features/collections/components/BankLogo';
import { useCollectionsLocalization } from '../../features/collections/localization/collectionsTranslations';
import {
  deskHintKey,
  deskLabelKey,
  displayPrimary,
  isUuid,
  normalizePrimary,
  secondaryOptions,
  type PrimaryClassification,
  type SubClassification,
} from '../../features/collections/organizationClassification';
import { collectionsService } from '../../features/collections/services/collectionsService';
import type { CollectionScoreOrganization } from '../../features/collections/types/score';
import type { CollectionScorePortfolio } from '../../features/collections/types/score';

const primaryIcons: Record<PrimaryClassification, ComponentType<{ className?: string }>> = {
  ACT: WalletCards,
  WO: Layers3,
  CORP: Building2,
};

const secondaryIcons: Record<SubClassification, ComponentType<{ className?: string }>> = {
  LOAN: Landmark,
  VISA: CreditCard,
  AUTO: Car,
  ACT: WalletCards,
  WO: Layers3,
};

interface PageData {
  organization?: CollectionScoreOrganization;
  portfolios: CollectionScorePortfolio[];
  loading: boolean;
  error: boolean;
}

export function CollectionsScorePortfolioPage() {
  const { organizationId = '', portfolioType = '' } = useParams();
  return <ScorePortfolios key={`${organizationId}/${portfolioType}`} />;
}

function ScorePortfolios() {
  const { ct, language, isRtl } = useCollectionsLocalization();
  const { organizationId = '', portfolioType = '' } = useParams();
  const classification = normalizeScoreClassification(portfolioType);
  const [data, setData] = useState<PageData>({ portfolios: [], loading: true, error: false });

  const load = useCallback(async () => {
    if (!classification || !isUuid(organizationId)) return;
    setData(current => ({ ...current, loading: true, error: false }));
    try {
      const [organizations, portfolios] = await Promise.all([
        collectionsService.scoreOrganizations(),
        collectionsService.scorePortfolios(organizationId, classification),
      ]);
      const organization = organizations.find(item => item.id === organizationId);
      setData({ organization, portfolios, loading: false, error: false });
    } catch {
      setData(current => ({ ...current, loading: false, error: true }));
    }
  }, [classification, organizationId]);

  useEffect(() => {
    void load();
  }, [load]);

  if (!isUuid(organizationId) || !classification) return <Navigate to="/collections/score" replace />;
  if (data.loading) return <div className="flex min-h-72 items-center justify-center"><LoadingSpinner /></div>;
  if (data.error) {
    return <ErrorState description={ct('scoreLoadError')} onRetry={() => void load()} retryLabel={ct('scoreRetry')} title={ct('score')} />;
  }
  if (!data.organization) {
    return (
      <EmptyState
        className="rounded-3xl border border-mis-border bg-white"
        title={ct('scoreOrganizationNotFound')}
        description={ct('scoreOrganizationNotFoundDescription')}
        action={<Link className="rounded-xl bg-mis-primary px-4 py-2.5 text-sm font-bold text-white" to="/collections/score">{ct('scoreBack')}</Link>}
      />
    );
  }

  const organizationName = language === 'ar'
    ? data.organization.nameArabic || data.organization.nameEnglish
    : data.organization.nameEnglish || data.organization.nameArabic;
  const primary = normalizePrimary(classification);
  const subdivisions = primary ? secondaryOptions(primary) : [];
  const supplementalPortfolios = data.portfolios.filter(portfolio =>
    !primary || !subdivisions.includes(portfolio.subClassification as SubClassification));

  return (
    <div className="mx-auto max-w-[1100px]" dir={isRtl ? 'rtl' : 'ltr'}>
      <Link
        className="mb-5 inline-flex items-center gap-2 text-sm font-semibold text-mis-primary hover:text-mis-deep"
        to={`/collections/score/${organizationId}`}
      >
        <ArrowLeft className="h-4 w-4 rtl:rotate-180" />
        {ct('scoreBackToOrganization')}
      </Link>
      <PageHeader
        eyebrow={`${ct('score')} · ${displayPrimary(classification)}`}
        title={(
          <span className="flex min-w-0 items-center gap-4">
            <BankLogo
              className="h-16 w-16 shrink-0 rounded-2xl"
              code={data.organization.code}
              logoUrl={data.organization.logoUrl ?? undefined}
              name={organizationName}
            />
            <span className="truncate">{organizationName}</span>
          </span>
        )}
      />
      <p className="mb-6 text-sm leading-6 text-slate-500">
        {primary
          ? ct(primary === 'CORP' ? 'chooseCorporateClassification' : 'chooseProductClassification')
          : ct('scoreChooseSpecificPortfolio')}
      </p>
      {primary ? (
        <section aria-label={ct('scoreChooseSpecificPortfolio')} className="grid gap-5 sm:grid-cols-2 lg:grid-cols-3">
          {subdivisions.map(subdivision => {
            const existing = data.portfolios.find(portfolio => portfolio.subClassification?.toUpperCase() === subdivision);
            const Icon = secondaryIcons[subdivision];
            const href = existing
              ? `/collections/score/${organizationId}/${primary.toLowerCase()}/portfolios/${existing.id}`
              : `/collections/score/${organizationId}/${primary.toLowerCase()}/${subdivision.toLowerCase()}`;
            return (
              <Link
                className="group flex min-h-44 min-w-0 flex-col justify-between rounded-[1.75rem] border border-mis-border bg-white p-6 shadow-sm transition duration-200 hover:-translate-y-0.5 hover:border-mis-sky hover:shadow-panel focus-visible:border-mis-blue sm:p-7"
                key={subdivision}
                data-score-subclassification={subdivision}
                to={href}
              >
                <span className="inline-flex h-12 w-12 items-center justify-center rounded-2xl bg-mis-pale text-mis-primary">
                  <Icon className="h-6 w-6" aria-hidden="true" />
                </span>
                <span className="mt-6 min-w-0">
                  <span className="text-xs font-bold uppercase tracking-[0.16em] text-mis-primary" data-bidi="ltr">{displayPrimary(subdivision)}</span>
                  <strong className="mt-1 block text-2xl font-bold text-mis-navy">{ct(deskLabelKey(subdivision))}</strong>
                  <span className="mt-2 block text-sm leading-6 text-slate-500 [overflow-wrap:anywhere]">{ct(deskHintKey(primary, subdivision))}</span>
                </span>
              </Link>
            );
          })}
        </section>
      ) : null}
      {supplementalPortfolios.length > 0 ? (
        <section aria-label={ct('scoreChooseSpecificPortfolio')} className="mt-5 grid gap-5 sm:grid-cols-2 lg:grid-cols-3">
          {supplementalPortfolios.map(portfolio => {
            const name = language === 'ar'
              ? portfolio.nameArabic || portfolio.nameEnglish
              : portfolio.nameEnglish || portfolio.nameArabic;
            return (
              <Link
                className="group flex min-h-44 min-w-0 flex-col justify-between rounded-[1.75rem] border border-mis-border bg-white p-6 shadow-sm transition duration-200 hover:-translate-y-0.5 hover:border-mis-sky hover:shadow-panel focus-visible:border-mis-blue sm:p-7"
                key={portfolio.id}
                to={`/collections/score/${organizationId}/${classification.toLowerCase()}/portfolios/${portfolio.id}`}
              >
                <span className="inline-flex h-12 w-12 items-center justify-center rounded-2xl bg-mis-pale text-mis-primary">
                  <BriefcaseBusiness className="h-6 w-6" aria-hidden="true" />
                </span>
                <span className="mt-6 min-w-0">
                  <strong className="block break-words text-xl font-bold text-mis-navy">{name}</strong>
                  <span className="mt-1 block text-sm font-semibold text-mis-primary">{portfolio.subClassification || (language === 'ar' ? 'بدون تقسيم فرعي' : 'No subdivision')}</span>
                  <span className="mt-2 flex items-center justify-between gap-3 text-sm text-slate-500">
                    <span data-bidi="ltr">{portfolio.code}</span>
                    <span className="inline-flex items-center gap-1 font-semibold text-mis-primary">
                      {ct('scoreOpenPortfolio')}
                      <ArrowRight className="h-4 w-4 rtl:rotate-180" aria-hidden="true" />
                    </span>
                  </span>
                </span>
              </Link>
            );
          })}
        </section>
      ) : null}
      {!primary && supplementalPortfolios.length === 0 ? (
        <EmptyState
          className="rounded-3xl border border-mis-border bg-white"
          title={ct('scoreNoPortfolios')}
          description={ct('scoreNoPortfoliosDescription')}
        />
      ) : null}
    </div>
  );
}
