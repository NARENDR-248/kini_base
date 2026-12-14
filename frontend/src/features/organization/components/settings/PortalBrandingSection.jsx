import { useEffect, useMemo, useState } from 'react'
import { Loader2, RotateCcw, Save } from 'lucide-react'
import BrandingThemeFields from '@features/super-admin/components/BrandingThemeFields'
import { organizationBrandingService } from '@shared/services/organizationBrandingService'
import { announceOrganizationBranding } from '@shared/theme/organizationBranding'
import { isHex } from '@shared/theme/platformTheme'
import { getApiErrorMessage } from '@shared/services/apiServices'
import { resolvePhotoUrl } from '@shared/services/profilePhotoService'
import { SectionHeader } from './settingsUi'

const input = 'h-11 w-full rounded-xl border border-slate-300 bg-white px-3 text-sm outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 disabled:bg-slate-50 disabled:text-slate-500 dark:border-slate-700 dark:bg-slate-950 dark:disabled:bg-slate-900'
const label = 'mb-1.5 block text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400'
const TAGLINE_MAX = 120

const EMPTY_FORM = { primaryColor: '', secondaryColor: '', accentColor: '', backgroundColor: '', tagline: '', applyToPortals: true }

/** The institute's portals (not the Super Admin layout) are what these colours brand. */
const PORTAL_TARGET = {
  applyKey: 'applyToPortals',
  applyTitle: 'Apply these colours to your portals',
  applyHint: 'Organization, Mentor and Student portals: sidebar, header, buttons, tabs and links. Turn off to keep the default theme while you experiment.',
  preview: {
    section: 'Workspace',
    items: ['Dashboard', 'Courses', 'Batches', 'Live Classes', 'Settings'],
    active: 'Courses',
    crumb: 'Courses › My Courses',
    tabs: ['Overview', 'Students', 'Resources'],
    activeTab: 'Students',
    avatar: 'ST',
    body: 'What your mentors and students see.',
  },
}

const toForm = (branding) => ({
  primaryColor: branding?.primaryColor ?? '',
  secondaryColor: branding?.secondaryColor ?? '',
  accentColor: branding?.accentColor ?? '',
  backgroundColor: branding?.backgroundColor ?? '',
  tagline: branding?.tagline ?? '',
  applyToPortals: branding?.applyToPortals ?? true,
})

const optional = (value) => (String(value ?? '').trim() === '' ? null : String(value).trim().toUpperCase())

/**
 * Portal branding of the signed-in institute: colours and tagline used by its Organization, Mentor and
 * Student portals (the logo comes from the logo uploader above). Saved through
 * PUT /api/v1/organization/branding; the server takes the organization from the token.
 */
export default function PortalBrandingSection({ logoUrl, editable = true, notify }) {
  const [form, setForm] = useState(EMPTY_FORM)
  const [baseline, setBaseline] = useState(EMPTY_FORM)
  const [configured, setConfigured] = useState(false)
  const [status, setStatus] = useState('loading') // loading | ready | error
  const [busy, setBusy] = useState('') // '' | 'save' | 'reset'
  const [errors, setErrors] = useState({})
  const [reloadKey, setReloadKey] = useState(0)

  useEffect(() => {
    let alive = true
    const controller = new AbortController()
    organizationBrandingService.get({ signal: controller.signal }).then(
      (branding) => {
        if (!alive) return
        const next = toForm(branding)
        setForm(next)
        setBaseline(next)
        setConfigured(Boolean(branding?.configured))
        setStatus('ready')
      },
      () => { if (alive) setStatus('error') },
    )
    return () => { alive = false; controller.abort() }
  }, [reloadKey])

  const dirty = useMemo(() => Object.keys(EMPTY_FORM).some((k) => String(form[k] ?? '') !== String(baseline[k] ?? '')), [form, baseline])
  const err = (key) => (errors[key] ? <span className="mt-1 block text-xs text-rose-600">{errors[key]}</span> : null)

  const localErrors = () => {
    const next = {}
    if (!isHex(form.primaryColor)) next.primaryColor = 'Primary colour is required (a colour like #1A2B3C).'
    if (!isHex(form.secondaryColor)) next.secondaryColor = 'Secondary colour is required (a colour like #1A2B3C).'
    ;['accentColor', 'backgroundColor'].forEach((k) => { if (form[k] && !isHex(form[k])) next[k] = 'Use a 6-digit hex colour like #1F96B5.' })
    if ((form.tagline ?? '').trim().length > TAGLINE_MAX) next.tagline = `Tagline can be at most ${TAGLINE_MAX} characters.`
    return next
  }

  const apply = (branding, message) => {
    const next = toForm(branding)
    setForm(next)
    setBaseline(next)
    setConfigured(Boolean(branding?.configured))
    announceOrganizationBranding(branding)
    notify?.(message)
  }

  const save = async () => {
    const found = localErrors()
    setErrors(found)
    if (Object.keys(found).length) {
      notify?.('Please fix the highlighted branding fields.', 'error')
      return
    }
    setBusy('save')
    try {
      const saved = await organizationBrandingService.save({
        primaryColor: form.primaryColor.toUpperCase(),
        secondaryColor: form.secondaryColor.toUpperCase(),
        accentColor: optional(form.accentColor),
        backgroundColor: optional(form.backgroundColor),
        tagline: (form.tagline ?? '').trim() || null,
        applyToPortals: Boolean(form.applyToPortals),
      })
      apply(saved, 'Portal branding saved.')
    } catch (error) {
      setErrors(error?.response?.data?.errors ?? {})
      notify?.(getApiErrorMessage(error, 'Unable to save portal branding.'), 'error')
    } finally {
      setBusy('')
    }
  }

  const reset = async () => {
    if (!window.confirm('Reset your portals to the default theme? Your saved colours and tagline will be removed. The logo is kept.')) return
    setBusy('reset')
    setErrors({})
    try {
      apply(await organizationBrandingService.reset(), 'Portal branding reset to the default theme.')
    } catch (error) {
      notify?.(getApiErrorMessage(error, 'Unable to reset portal branding.'), 'error')
    } finally {
      setBusy('')
    }
  }

  return (
    <section aria-labelledby="portal-branding-title" className="mt-4 rounded-xl border border-slate-100 p-4 dark:border-slate-700/50">
      <div id="portal-branding-title">
        <SectionHeader
          title="Portal colours"
          description="Your institute's colours for the Organization, Mentor and Student portals. Platform pages keep the platform's own branding."
        />
      </div>

      {status === 'loading' && <p className="flex items-center gap-2 text-sm text-slate-500"><Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> Loading portal branding…</p>}
      {status === 'error' && (
        <p role="alert" className="flex flex-wrap items-center gap-3 text-sm text-amber-800 dark:text-amber-200">
          Portal branding couldn't be loaded.
          <button type="button" onClick={() => { setStatus('loading'); setReloadKey((k) => k + 1) }} className="rounded-lg border border-amber-300 px-3 py-1 text-xs font-bold">Retry</button>
        </p>
      )}

      {status === 'ready' && (
        <div className="space-y-5">
          <BrandingThemeFields form={form} setForm={setForm} canManage={editable && !busy} err={err} classes={{ label, input }}
            logoSrc={logoUrl ? resolvePhotoUrl(logoUrl) : ''} isNewLogo={false} target={PORTAL_TARGET} />

          <label className="block text-sm">
            <span className={label}>Tagline (optional)</span>
            <input value={form.tagline} maxLength={TAGLINE_MAX} disabled={!editable || Boolean(busy)} onChange={(e) => setForm((f) => ({ ...f, tagline: e.target.value }))}
              className={input} placeholder="e.g. Learn. Build. Lead." aria-invalid={Boolean(errors.tagline)} />
            <span className="mt-1 block text-xs text-slate-500">Shown under your institute's name in the portal sidebar when there is no logo. {form.tagline.length}/{TAGLINE_MAX}</span>
            {err('tagline')}
          </label>

          <div className="flex flex-wrap items-center justify-end gap-2">
            {configured && (
              <button type="button" onClick={reset} disabled={!editable || Boolean(busy)}
                className="inline-flex items-center gap-2 rounded-xl border border-slate-200 px-4 py-2.5 text-sm font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-60 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800">
                {busy === 'reset' ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <RotateCcw className="h-4 w-4" aria-hidden="true" />} Reset to default
              </button>
            )}
            <button type="button" onClick={save} disabled={!editable || Boolean(busy) || (configured && !dirty)} aria-busy={busy === 'save'}
              className="inline-flex items-center gap-2 rounded-xl bg-[#0f55f7] px-5 py-2.5 text-sm font-semibold text-white shadow-sm hover:brightness-110 disabled:opacity-60">
              {busy === 'save' ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <Save className="h-4 w-4" aria-hidden="true" />}
              {busy === 'save' ? 'Saving…' : 'Save portal colours'}
            </button>
          </div>
        </div>
      )}
    </section>
  )
}
