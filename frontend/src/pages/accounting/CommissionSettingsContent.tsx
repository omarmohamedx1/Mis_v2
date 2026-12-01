import type { ReactNode } from 'react';
import { ProfessionalSelect } from '../../components/forms/ProfessionalSelect';
import { useLocalization } from '../../context/LocalizationContext';
import { useAccountingText } from '../../features/accounting/accountingUi';
import { commissionButton as button, commissionControl as control } from '../../features/accounting/commissionUi';
import type { CommissionAdvance, CommissionBankDistribution, CommissionLookups, CommissionRecipient, CommissionRule } from '../../features/accounting/types/commissions';

type Column = { key: string; label: string; width: number };
export function SettingsTable({ columns, children, label }: { columns: Column[]; children: ReactNode; label: string }) {
  return <div className="commission-settings-table-scroll" role="region" aria-label={label} tabIndex={0}>
    <table className="commission-settings-table"><thead><tr>{columns.map(column => <th key={column.key} scope="col" style={{ minWidth: column.width }}>{column.label}</th>)}</tr></thead><tbody>{children}</tbody></table>
  </div>;
}
export function SettingsStatus({ active }: { active: boolean }) {
  const { t } = useLocalization();
  return <span className="commission-settings-status" data-active={active}><span aria-hidden="true">●</span>{t(active ? 'commissionActive' : 'commissionInactive')}</span>;
}
export function SettingsNumber({ value, percent = false }: { value: number | null | undefined; percent?: boolean }) {
  // No display rounding: the server's five-decimal percentage precision is retained.
  return <bdi className="commission-settings-number">{value == null ? '—' : `${value}${percent ? '%' : ''}`}</bdi>;
}

interface Props {
  tab: string; lookups: CommissionLookups; rules: CommissionRule[]; distributions: CommissionBankDistribution[];
  advances: CommissionAdvance[]; recipients: CommissionRecipient[]; busy: boolean;
  bankName: (id: string | null) => string;
  editRule: (rule: CommissionRule) => void; addRule: () => void; exportRules: () => void;
  editRecipient: (recipient: CommissionRecipient) => void; addRecipient: () => void;
  classify: (id: string, value: string) => void; history: (id: string) => void;
}
export function CommissionSettingsContent(p: Props) {
  const { t } = useLocalization(); const a = useAccountingText();
  const col = (key: string, label: string, width = 140): Column => ({ key, label, width });
  const common = [col('from', t('commissionFrom'), 140), col('to', t('commissionTo'), 140), col('active', t('commissionStatus'), 110), col('version', t('commissionVersion'), 85), col('actions', t('commissionActions'), 220)];
  const roles = [col('collector', t('commissionCOLLECTOR')), col('supervisor', t('commissionSUPERVISOR'), 165), col('owner', t('commissionOWNER')), col('manager', t('commissionMANAGER'), 180)];
  const company = col('company', a.text('نسبة عمولة الشركة %', 'Company Commission %'), 190);
  const scope = col('bankId', a.text('النطاق المطبق', 'Applicable scope'), 220);
  const current = p.rules.filter(x => x.kind === p.tab);
  const columns = p.tab === 'DISTRIBUTION' ? [company, ...roles, scope, ...common]
    : p.tab === 'BANK' ? [col('bankId', t('commissionBank'), 220), col('bucket', t('commissionBucket'), 120), company, col('flatTarget', t('commissionFlat')), ...roles, col('source', a.text('مصدر نسب التوزيع', 'Distribution source'), 260), ...common]
    : [col('tax', a.text('نسبة الضريبة %', 'Tax %'), 150), scope, ...common];
  const actions = (rule: CommissionRule) => <div className="commission-settings-actions">
    {p.lookups.canManage && <button className={button} onClick={() => p.editRule({ ...rule })}>{t('commissionOpen')}</button>}
    <button className={button} onClick={() => p.history(rule.familyId ?? rule.id!)}>{t('commissionHistory')}</button>
  </div>;
  const renderRuleCell = (rule: CommissionRule, key: string): ReactNode => {
    if (key === 'actions') return actions(rule);
    if (key === 'bankId') return p.bankName(rule.bankId);
    if (key === 'active') return <SettingsStatus active={rule.active} />;
    if (key === 'from' || key === 'to') return <bdi>{rule[key] || a.text('مفتوحة', 'Open-ended')}</bdi>;
    if (key === 'bucket') return <bdi>{rule.bucket}</bdi>;
    if (key === 'version') return <SettingsNumber value={rule.version} />;
    const inherited = p.distributions.find(x => x.bankRuleId === rule.id);
    if (key === 'source') return <div className="commission-settings-note-column">
      <span className={inherited?.status === 'INHERITED' ? 'font-semibold text-blue-700' : 'font-semibold text-amber-700'}>
        {inherited?.status === 'INHERITED' ? a.text('موروثة من جدول النسب', 'Inherited from percentage table')
          : inherited?.status === 'UNCONFIGURED' ? a.text('غير مهيأة', 'Not configured')
          : inherited?.status === 'CONFLICT' ? a.text('قواعد متعارضة', 'Conflicting rules') : t('commissionUnknown')}
      </span>
      {inherited?.status === 'INHERITED' && <p className="commission-settings-note">{p.bankName(inherited.distributionBankId)} · {t('commissionVersion')} {inherited.version}</p>}
      {inherited && <p className="commission-settings-note">{a.text('النسب السارية في', 'Rates effective on')} <bdi>{inherited.asOf}</bdi></p>}
    </div>;
    if (['collector', 'supervisor', 'owner', 'manager'].includes(key) && rule.kind === 'BANK') {
      return inherited?.status === 'INHERITED' ? <SettingsNumber value={inherited[key as 'collector']} percent /> : <span className="text-slate-400">—</span>;
    }
    return <SettingsNumber value={rule[key as 'company']} percent />;
  };
  const empty = (count: number) => <tr><td colSpan={count} className="!py-12 text-center text-slate-500">{a.text('لا توجد إعدادات مسجلة في هذا التبويب.', 'No settings have been recorded in this tab.')}</td></tr>;

  if (['DISTRIBUTION', 'BANK', 'TAX'].includes(p.tab)) return <section className="commission-settings-panel">
    <div className="commission-settings-toolbar"><div className="min-w-0 flex-1">
      <h3 className="font-bold text-mis-navy">{t(p.tab === 'BANK' ? 'commissionBankRules' : p.tab === 'TAX' ? 'commissionTaxRules' : 'commissionDistribution')} <span className="ms-2 text-sm font-normal text-slate-500">({current.length})</span></h3>
      <p className="commission-settings-note mt-1">{p.tab === 'BANK'
        ? a.text('نسب الأدوار موروثة حسب نسبة الشركة والنطاق وتاريخ اليوم، وليست قيمًا مستقلة في قاعدة البنك. قد يكون للبنك توزيع خاص يتجاوز القاعدة الافتراضية.', 'Role rates are inherited by company percentage, scope and today’s date; they are not independent bank-rule values. Individual bank overrides may replace default distributions.')
        : p.tab === 'TAX' ? a.text('الضريبة حسب النطاق وتاريخ السريان. التعديل يحفظ نسخة جديدة ولا يغيّر الحسابات التاريخية.', 'Tax is scoped and effective-dated. Editing saves a new version without changing historical calculations.') : t('commissionRuleNote')}</p>
    </div><div className="flex flex-wrap gap-2">{p.lookups.canManage && <button className={button} onClick={p.addRule}>{t('commissionAddRule')}</button>}<button className={button} disabled={p.busy} onClick={p.exportRules}>{t('commissionExport')}</button></div></div>
    {p.tab === 'TAX' ? <div className="commission-tax-list"><div className="grid items-start gap-4 xl:grid-cols-2">
      {current.map(rule => <article key={rule.id} className="commission-tax-card">
        <div className="mb-5 flex flex-wrap items-start justify-between gap-3"><div className="min-w-0"><p className="commission-settings-note">{a.text('النطاق المطبق', 'Applicable scope')}</p><h4 className="mt-1 font-bold text-mis-navy">{p.bankName(rule.bankId)}</h4></div><SettingsStatus active={rule.active} /></div>
        <dl className="grid grid-cols-2 gap-x-4 gap-y-5 sm:grid-cols-4">
          <div><dt>{a.text('نسبة الضريبة %', 'Tax %')}</dt><dd className="text-xl"><SettingsNumber value={rule.tax} percent /></dd></div>
          <div><dt>{t('commissionFrom')}</dt><dd><bdi>{rule.from}</bdi></dd></div>
          <div><dt>{t('commissionTo')}</dt><dd><bdi>{rule.to || a.text('مفتوحة', 'Open-ended')}</bdi></dd></div>
          <div><dt>{t('commissionVersion')}</dt><dd><SettingsNumber value={rule.version} /></dd></div>
        </dl><div className="mt-5 border-t border-slate-100 pt-4">{actions(rule)}</div>
      </article>)}
      {!current.length && <p className="commission-settings-note py-8">{a.text('لا توجد إعدادات ضريبة مسجلة.', 'No tax settings have been recorded.')}</p>}
    </div></div> : <SettingsTable key={p.tab} columns={columns} label={t(p.tab === 'BANK' ? 'commissionBankRules' : 'commissionDistribution')}>
      {current.length ? current.map(rule => <tr key={rule.id}>{columns.map(column => <td key={column.key}>{renderRuleCell(rule, column.key)}</td>)}</tr>) : empty(columns.length)}
    </SettingsTable>}
  </section>;
  if (p.tab === 'RECIPIENTS') {
    const headers = [col('bank', t('commissionBank'), 220), col('collector', t('commissionCollectorUser'), 230), col('employee', t('commissionRecipient'), 240), col('category', t('commissionCategory'), 180), ...common.filter(x => x.key !== 'version')];
    return <section className="commission-settings-panel"><div className="commission-settings-toolbar"><h3 className="font-bold text-mis-navy">{t('commissionRecipients')} <span className="ms-2 text-sm font-normal text-slate-500">({p.recipients.length})</span></h3>{p.lookups.canManage && <button className={button} onClick={p.addRecipient}>{t('commissionAddRecipient')}</button>}</div>
      <SettingsTable key="RECIPIENTS" columns={headers} label={t('commissionRecipients')}>{p.recipients.length ? p.recipients.map(row => <tr key={row.id}>
        <td>{p.bankName(row.bankId)}</td><td>{p.lookups.collectors.find(x => x.id === row.collectorUserId)?.name || t('commissionUnknown')}</td>
        <td>{p.lookups.employees.find(x => x.id === row.employeeId)?.name || t('commissionUnknown')}</td><td>{t(`commission${row.category}`)}</td><td><bdi>{row.from}</bdi></td><td><bdi>{row.to || a.text('مفتوحة', 'Open-ended')}</bdi></td><td><SettingsStatus active={row.active} /></td>
        <td><div className="commission-settings-actions">{p.lookups.canManage && <button className={button} onClick={() => p.editRecipient({ ...row })}>{t('commissionOpen')}</button>}<button className={button} onClick={() => p.history(row.id)}>{t('commissionHistory')}</button></div></td>
      </tr>) : empty(headers.length)}</SettingsTable>
    </section>;
  }
  const headers = [col('employee', t('commissionName'), 240), col('document', a.text('رقم السلفة', 'Advance reference'), 170), col('remaining', t('commissionRemaining'), 160), col('reserved', t('commissionReserved'), 150), col('classification', t('commissionClassification'), 260), col('actions', t('commissionActions'), 160)];
  return <section className="commission-settings-panel"><div className="commission-settings-toolbar"><div><h3 className="font-bold text-mis-navy">{t('commissionAdvanceSettings')} <span className="ms-2 text-sm font-normal text-slate-500">({p.advances.length})</span></h3><p className="commission-settings-note mt-1">{t('commissionAdvanceHint')}</p></div></div>
    <SettingsTable key="ADVANCES" columns={headers} label={t('commissionAdvanceSettings')}>{p.advances.length ? p.advances.map(row => <tr key={row.id}><td><div className="font-semibold">{row.employee}</div><bdi className="text-xs text-slate-500">{row.code}</bdi></td><td><bdi>{row.document}</bdi></td><td><SettingsNumber value={row.remaining} /></td><td><SettingsNumber value={row.reserved} /></td><td>
      <ProfessionalSelect aria-label={`${t('commissionClassification')} · ${row.document}`} disabled={!p.lookups.canManage || row.remaining <= 0 || row.reserved > 0 || p.busy} className={control} value={row.classification ?? ''} onChange={e => p.classify(row.id, e.target.value)}><option value="" disabled>{t('commissionUnclassified')}</option><option value="SALARY">{t('commissionSalaryAdvance')}</option><option value="COMMISSION">{t('commissionCommissionAdvance')}</option></ProfessionalSelect>
    </td><td><div className="commission-settings-actions"><button className={button} onClick={() => p.history(row.id)}>{t('commissionHistory')}</button></div></td></tr>) : empty(headers.length)}</SettingsTable>
  </section>;
}
