import { BadgeCheck, Building2, Check, Copy, KeyRound, LockKeyhole, Mail, ShieldCheck, UserRound } from 'lucide-react';
import { type FormEvent, useEffect, useState } from 'react';
import { Button } from '../../components/common/Button';
import { LoadingSpinner } from '../../components/common/LoadingSpinner';
import { PageHeader } from '../../components/common/PageHeader';
import { PasswordInput } from '../../components/forms/PasswordInput';
import { TextInput } from '../../components/forms/TextInput';
import { useAuth } from '../../context/AuthContext';
import { useLocalization } from '../../context/LocalizationContext';
import { profileService } from '../../features/auth/services/profileService';
import type { UserProfile } from '../../features/auth/types/auth';
import { getApiErrorMessage } from '../../services/apiClient';

const copy = {
  en: { eyebrow: 'Account & security', title: 'My profile', subtitle: 'Manage your login email and password securely. Your permanent login code cannot be changed.', identity: 'Account identity', code: 'Permanent login code', username: 'Username', department: 'Department', roles: 'Access roles', copy: 'Copy code', copied: 'Copied', email: 'Login email', emailHelp: 'You can use this email, username, or permanent code to sign in.', currentPassword: 'Current password', newEmail: 'New email address', saveEmail: 'Update email', security: 'Password & security', newPassword: 'New password', confirmPassword: 'Confirm new password', passwordHelp: 'At least 10 characters with uppercase, lowercase, number, and special character.', savePassword: 'Change password', savedEmail: 'Login email updated successfully.', savedPassword: 'Password changed successfully.', loadError: 'Could not load your profile.', saveError: 'The change could not be completed.', immutable: 'Protected · cannot be changed', lastLogin: 'Last sign-in' },
  ar: { eyebrow: 'الحساب والأمان', title: 'ملفي الشخصي', subtitle: 'إدارة بريد تسجيل الدخول وكلمة المرور بأمان. كود الدخول الدائم لا يمكن تغييره.', identity: 'هوية الحساب', code: 'كود الدخول الدائم', username: 'اسم المستخدم', department: 'الإدارة', roles: 'صلاحيات الوصول', copy: 'نسخ الكود', copied: 'تم النسخ', email: 'بريد تسجيل الدخول', emailHelp: 'يمكنك الدخول بالبريد أو اسم المستخدم أو الكود الدائم.', currentPassword: 'كلمة المرور الحالية', newEmail: 'البريد الإلكتروني الجديد', saveEmail: 'تحديث البريد', security: 'كلمة المرور والأمان', newPassword: 'كلمة المرور الجديدة', confirmPassword: 'تأكيد كلمة المرور الجديدة', passwordHelp: '10 أحرف على الأقل وتشمل حرفًا كبيرًا وصغيرًا ورقمًا ورمزًا خاصًا.', savePassword: 'تغيير كلمة المرور', savedEmail: 'تم تحديث بريد تسجيل الدخول بنجاح.', savedPassword: 'تم تغيير كلمة المرور بنجاح.', loadError: 'تعذر تحميل الملف الشخصي.', saveError: 'تعذر إتمام التغيير.', immutable: 'محمي · غير قابل للتغيير', lastLogin: 'آخر تسجيل دخول' },
} as const;

export function AccountProfilePage() {
  const { language } = useLocalization(); const text = copy[language]; const { user, updateUser } = useAuth();
  const [profile, setProfile] = useState<UserProfile>(); const [loading, setLoading] = useState(true); const [busy, setBusy] = useState<'email' | 'password'>(); const [message, setMessage] = useState<{ tone: 'success' | 'error'; value: string }>(); const [copied, setCopied] = useState(false);
  useEffect(() => { profileService.get().then(setProfile).catch(() => setMessage({ tone: 'error', value: text.loadError })).finally(() => setLoading(false)); }, [text.loadError]);
  const changeEmail = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (busy) return;
    const formElement = event.currentTarget;
    const form = new FormData(formElement);
    setBusy('email');
    setMessage(undefined);
    try {
      const updated = await profileService.changeEmail({ newEmail: String(form.get('newEmail')), currentPassword: String(form.get('currentPassword')) });
      formElement.reset();
      setProfile(updated);
      if (user) updateUser({ ...user, email: updated.email, loginCode: updated.loginCode });
      setMessage({ tone: 'success', value: text.savedEmail });
    } catch (error) {
      setMessage({ tone: 'error', value: getApiErrorMessage(error, text.saveError) });
    } finally {
      setBusy(undefined);
    }
  };
  const changePassword = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (busy) return;
    const formElement = event.currentTarget;
    const form = new FormData(formElement);
    setBusy('password');
    setMessage(undefined);
    try {
      await profileService.changePassword({ currentPassword: String(form.get('currentPassword')), newPassword: String(form.get('newPassword')), confirmPassword: String(form.get('confirmPassword')) });
      formElement.reset();
      setMessage({ tone: 'success', value: text.savedPassword });
    } catch (error) {
      setMessage({ tone: 'error', value: getApiErrorMessage(error, text.saveError) });
    } finally {
      setBusy(undefined);
    }
  };
  const copyCode = async () => {
    if (!profile) return;
    try {
      await navigator.clipboard.writeText(profile.loginCode);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 1500);
    } catch {
      setCopied(false);
      setMessage({
        tone: 'error',
        value: language === 'ar' ? 'تعذر نسخ الكود. حدده وانسخه يدويًا.' : 'Could not copy the code. Select and copy it manually.',
      });
    }
  };
  if (loading) return <div className="flex min-h-72 items-center justify-center"><LoadingSpinner /></div>;
  return <div className="mx-auto max-w-6xl"><PageHeader eyebrow={text.eyebrow} title={text.title} description={text.subtitle} />{message && <div className={`mb-5 flex items-center gap-2 rounded-xl border p-4 text-sm font-semibold ${message.tone === 'success' ? 'border-emerald-200 bg-emerald-50 text-emerald-800' : 'border-rose-200 bg-rose-50 text-rose-800'}`}>{message.tone === 'success' ? <Check className="h-5 w-5" /> : <ShieldCheck className="h-5 w-5" />}{message.value}</div>}{profile && <div className="grid gap-6 xl:grid-cols-[.9fr_1.1fr]"><section className="overflow-hidden rounded-3xl border border-mis-border bg-white shadow-sm"><div className="bg-gradient-to-br from-mis-deep via-mis-primary to-mis-sky p-7 text-white"><div className="flex items-center gap-4"><div className="grid h-16 w-16 place-items-center rounded-2xl bg-white/15 ring-1 ring-white/25"><UserRound className="h-8 w-8" /></div><div><h2 className="text-xl font-bold">{profile.fullName}</h2><p className="mt-1 text-sm text-white/75">{profile.email}</p></div></div></div><div className="space-y-5 p-6"><Info icon={<KeyRound />} label={text.code}><div className="flex items-center gap-2"><strong className="text-lg tracking-wider" data-bidi="ltr">{profile.loginCode}</strong><button aria-label={copied ? text.copied : text.copy} type="button" onClick={copyCode} className="rounded-lg p-2 text-mis-primary hover:bg-mis-pale" data-tooltip={text.copy}>{copied ? <Check className="h-4 w-4" /> : <Copy className="h-4 w-4" />}</button></div><span className="mt-1 inline-flex items-center gap-1 text-xs font-semibold text-emerald-700"><BadgeCheck className="h-3.5 w-3.5" />{text.immutable}</span></Info><Info icon={<UserRound />} label={text.username}><span data-bidi="ltr">{profile.username}</span></Info><Info icon={<Building2 />} label={text.department}>{profile.department}</Info><Info icon={<ShieldCheck />} label={text.roles}><div className="flex flex-wrap gap-2">{profile.roles.map(role => <span key={role} className="rounded-full bg-mis-pale px-2.5 py-1 text-xs font-bold text-mis-deep">{role}</span>)}</div></Info>{profile.lastLoginAt && <Info icon={<LockKeyhole />} label={text.lastLogin}>{new Intl.DateTimeFormat(language === 'ar' ? 'ar-EG-u-nu-latn' : 'en-GB', { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(profile.lastLoginAt))}</Info>}</div></section><div className="space-y-6"><form onSubmit={changeEmail} className="rounded-3xl border border-mis-border bg-white p-6 shadow-sm"><SectionTitle icon={<Mail />} title={text.email} subtitle={text.emailHelp} /><div className="mt-6 grid gap-5"><TextInput autoComplete="email" label={text.newEmail} name="newEmail" type="email" defaultValue={profile.email} required /><PasswordInput autoComplete="current-password" label={text.currentPassword} name="currentPassword" required /><Button isLoading={busy === 'email'}>{text.saveEmail}</Button></div></form><form onSubmit={changePassword} className="rounded-3xl border border-mis-border bg-white p-6 shadow-sm"><SectionTitle icon={<LockKeyhole />} title={text.security} subtitle={text.passwordHelp} /><div className="mt-6 grid gap-5"><PasswordInput autoComplete="current-password" label={text.currentPassword} name="currentPassword" required /><PasswordInput autoComplete="new-password" label={text.newPassword} name="newPassword" minLength={10} required /><PasswordInput autoComplete="new-password" label={text.confirmPassword} name="confirmPassword" minLength={10} required /><Button isLoading={busy === 'password'}>{text.savePassword}</Button></div></form></div></div>}</div>;
}

function Info({ icon, label, children }: { icon: React.ReactNode; label: string; children: React.ReactNode }) { return <div className="flex gap-3"><span className="mt-0.5 text-mis-primary">{icon}</span><div className="min-w-0 flex-1"><p className="text-xs font-semibold text-slate-500">{label}</p><div className="mt-1 font-semibold text-mis-navy">{children}</div></div></div>; }
function SectionTitle({ icon, title, subtitle }: { icon: React.ReactNode; title: string; subtitle: string }) { return <div className="flex gap-3"><span className="grid h-11 w-11 shrink-0 place-items-center rounded-xl bg-mis-pale text-mis-primary">{icon}</span><div><h2 className="font-bold text-mis-navy">{title}</h2><p className="mt-1 text-sm leading-6 text-slate-500">{subtitle}</p></div></div>; }
