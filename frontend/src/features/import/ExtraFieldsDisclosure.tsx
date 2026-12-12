export function ExtraFieldsDisclosure({ arabic, fields }: { arabic: boolean; fields?: Record<string, string> | null }) {
  const entries = Object.entries(fields ?? {});
  if (entries.length === 0) return null;
  return (
    <details className="mt-2 min-w-32 text-xs">
      <summary className="cursor-pointer font-semibold text-mis-primary">
        {arabic ? 'الأعمدة الإضافية' : 'Extra columns'} ({entries.length})
      </summary>
      <dl className="mt-2 space-y-2">
        {entries.map(([label, value]) => (
          <div key={label}>
            <dt className="font-semibold text-slate-500">{label}</dt>
            <dd className="max-w-64 break-words text-slate-900">{value}</dd>
          </div>
        ))}
      </dl>
    </details>
  );
}
