import { useEffect, useState } from 'react';
import { useLocalization } from '../../context/LocalizationContext';
import { ProfessionalDateInput } from './ProfessionalDateInput';
import { cairoDate, validWorkspaceRange, workspacePreset, type RangePreset, type WorkspaceRange } from '../../features/accounting/workspaceDates';

export function AdvancedDateRangePicker({ value, onChange }: { value: WorkspaceRange; onChange: (range: WorkspaceRange) => void }) {
  const { t } = useLocalization();
  const [reset, setReset] = useState(0);
  const [draft, setDraft] = useState(value);
  const [startValid, setStartValid] = useState(true), [endValid, setEndValid] = useState(true);
  useEffect(() => { setDraft(value); setStartValid(true); setEndValid(true); }, [value]);
  const valid = startValid && endValid && validWorkspaceRange(draft);
  const presets = [['today', 'workspaceToday'], ['month', 'workspaceThisMonth'], ['previousMonth', 'workspacePreviousMonth'], ['year', 'workspaceThisYear'], ['previousYear', 'workspacePreviousYear']] as const;
  const applyPreset = (preset: RangePreset) => { const next = workspacePreset(preset); setDraft(next); setStartValid(true); setEndValid(true); setReset(x => x + 1); onChange(next); };
  return <section aria-label={t('workspacePeriod')} className="min-w-0 rounded-2xl border border-blue-100 bg-white p-4 shadow-sm">
    <div className="grid min-w-0 gap-3 sm:grid-cols-[1fr_1fr_auto] sm:items-end">
      <label className="min-w-0 space-y-2 text-xs font-semibold text-slate-600"><span>{t('workspaceStart')}</span><ProfessionalDateInput key={`from-${reset}`} value={draft.from} onChange={from => setDraft(current => ({ ...current, from }))} onValidityChange={setStartValid} openOnInputClick todayValue={cairoDate()} min="2000-01-01" max="2100-12-31" ariaLabel={t('workspaceStart')} /></label>
      <label className="min-w-0 space-y-2 text-xs font-semibold text-slate-600"><span>{t('workspaceEnd')}</span><ProfessionalDateInput key={`to-${reset}`} value={draft.to} onChange={to => setDraft(current => ({ ...current, to }))} onValidityChange={setEndValid} openOnInputClick todayValue={cairoDate()} min="2000-01-01" max="2100-12-31" ariaLabel={t('workspaceEnd')} /></label>
      <button type="button" disabled={!valid} onClick={() => onChange(draft)} className="rounded-xl bg-mis-primary px-5 py-3 text-sm font-semibold text-white transition hover:bg-mis-navy disabled:cursor-not-allowed disabled:opacity-40">{t('workspaceApply')}</button>
    </div>
    <div className="mt-3 flex flex-wrap gap-1.5">{presets.map(([preset, label]) => <button key={preset} type="button" onClick={() => applyPreset(preset)} className="rounded-lg bg-slate-50 px-2.5 py-2 text-xs font-medium text-slate-600 hover:bg-blue-50 hover:text-mis-primary">{t(label)}</button>)}<button type="button" onClick={() => { const empty = { from: '', to: '' }; setDraft(empty); setStartValid(true); setEndValid(true); setReset(x => x + 1); onChange(empty); }} className="rounded-lg px-2.5 py-2 text-xs text-slate-500 hover:bg-slate-100">{t('workspaceClear')}</button></div>
    {!valid && <p role="alert" className="mt-3 text-xs text-rose-700">{t(!draft.from || !draft.to ? 'workspaceRangeRequired' : 'workspaceRangeInvalid')}</p>}
  </section>;
}
