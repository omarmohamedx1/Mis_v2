import { useCallback, useEffect, useState } from 'react';
import { Navigate, useNavigate, useParams } from 'react-router-dom';
import { ErrorState } from '../../components/common/ErrorState';
import { LoadingSpinner } from '../../components/common/LoadingSpinner';
import { useCollectionsLocalization } from '../../features/collections/localization/collectionsTranslations';
import { isUuid, normalizePrimary, normalizeSecondary } from '../../features/collections/organizationClassification';
import { collectionsService } from '../../features/collections/services/collectionsService';

export function CollectionsScoreSubdivisionPage() {
  const { organizationId = '', portfolioType = '', subClassification = '' } = useParams();
  const primary = normalizePrimary(portfolioType);
  const subdivision = primary ? normalizeSecondary(primary, subClassification) : null;
  const { ct } = useCollectionsLocalization();
  const navigate = useNavigate();
  const [failed, setFailed] = useState(false);

  const initialize = useCallback(async () => {
    if (!isUuid(organizationId) || !primary || !subdivision) return;
    setFailed(false);
    try {
      const portfolio = await collectionsService.ensureScoreSubdivision(organizationId, primary, subdivision);
      navigate(`/collections/score/${organizationId}/${primary.toLowerCase()}/portfolios/${portfolio.id}`, { replace: true });
    } catch {
      setFailed(true);
    }
  }, [navigate, organizationId, primary, subdivision]);

  useEffect(() => {
    void initialize();
  }, [initialize]);

  if (!isUuid(organizationId) || !primary || !subdivision) {
    return <Navigate to="/collections/score" replace />;
  }
  if (failed) {
    return <ErrorState
      description={ct('scoreLoadError')}
      onRetry={() => void initialize()}
      retryLabel={ct('scoreRetry')}
      title={ct('score')}
    />;
  }
  return <div className="flex min-h-72 items-center justify-center"><LoadingSpinner /></div>;
}
