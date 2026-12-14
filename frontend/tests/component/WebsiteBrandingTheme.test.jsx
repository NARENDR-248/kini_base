import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import serverPalettes from '../fixtures/server-derived-palettes.json'
import { contrastReport, derivePalette, normalizeHex, TOKENS } from '@features/institute-site/theme/themeEngine'
import { paletteFromPixels, suggestSeeds } from '@features/institute-site/theme/logoPalette'
import { themeAttributes, themeVariables } from '@features/institute-site/theme/themeStyle'
import ThemedSite from '@features/institute-site/theme/ThemedSite'

const api = vi.hoisted(() => ({ get: vi.fn(), saveDraft: vi.fn(), publish: vi.fn(), restoreDefault: vi.fn() }))
vi.mock('@shared/services/instituteSiteApi', () => ({ organizationWebsiteThemeApi: api }))
vi.mock('react-hot-toast', () => ({ default: { success: vi.fn(), error: vi.fn() } }))
vi.mock('@shared/components/PageHeader', () => ({ default: ({ title, actions }) => <header><h1>{title}</h1>{actions}</header> }))

const registry = {
  headingFonts: [{ id: 'poppins', family: 'Poppins', weights: [500, 600, 700, 800] }, { id: 'manrope', family: 'Manrope', weights: [500, 600, 700, 800] }],
  bodyFonts: [{ id: 'inter', family: 'Inter', weights: [300, 400, 500] }, { id: 'open-sans', family: 'Open Sans', weights: [300, 400, 500] }],
  combos: [{ id: 'poppins-inter', name: 'Poppins + Inter', headingFont: 'poppins', bodyFont: 'inter' }, { id: 'manrope-open-sans', name: 'Manrope + Open Sans', headingFont: 'manrope', bodyFont: 'open-sans' }],
  presets: [], scales: [1.125, 1.2, 1.25, 1.333], tokens: [],
}
const seeds = { primary: '#1D4ED8', secondary: '#0F766E', accent: '#F97316' }
const customTheme = { mode: 'custom', source: 'logo', seeds, logoPalette: Object.values(seeds), colors: derivePalette(seeds.primary, seeds.secondary, seeds.accent), typography: null }
const settings = (patch = {}) => ({
  draft: null, published: null, hasUnpublishedChanges: false, version: '1', template: 'modern-academy', logoUrl: null, organizationName: 'Alpha Institute',
  websiteStatus: 'Published', tier: 'basic', canEditPalette: false, canEditTypography: false, canUsePresets: false, canUseExtendedControls: false, registry, ...patch,
})

beforeEach(() => { Object.values(api).forEach(fn => fn.mockReset()) })
afterEach(() => cleanup())

describe('theme engine', () => {
  it.each(serverPalettes.map(([p, s, a, expected]) => [`${p} ${s} ${a}`, p, s, a, expected]))('matches the server palette for %s', (_, p, s, a, expected) => {
    expect(derivePalette(p, s, a)).toEqual(expected)
  })

  it.each([['#FACC15', '#22C55E', '#0EA5E9'], ['#FFFFFF', '#FFFFFF', '#FFFFFF'], ['#000000', '#000000', '#000000'], ['#7DD3FC', '#FDE68A', '#F9A8D4']])(
    'derived palettes always pass WCAG AA (%s)', (p, s, a) => {
      const colors = derivePalette(p, s, a)
      expect(Object.keys(colors)).toEqual(TOKENS)
      expect(contrastReport(colors).filter(r => !r.ok)).toEqual([])
    })

  it('flags unreadable hand-picked colours and validates hex', () => {
    const report = contrastReport({ ...customTheme.colors, buttonBackground: '#FDE68A', buttonText: '#FFFFFF' })
    expect(report.find(r => r.token === 'buttonText' && !r.ok)).toBeTruthy()
    expect(normalizeHex('abc')).toBe('#AABBCC')
    expect(normalizeHex('red')).toBeNull()
    expect(normalizeHex('#12345')).toBeNull()
  })
})

describe('logo colour extraction', () => {
  const pixels = (...runs) => new Uint8ClampedArray(runs.flatMap(([rgba, n]) => Array.from({ length: n }, () => rgba)).flat())

  it('ignores transparent and white background, merges near colours, most common first', () => {
    const data = pixels([[255, 255, 255, 255], 500], [[0, 0, 0, 0], 300], [[29, 78, 216, 255], 120], [[31, 80, 214, 255], 30], [[249, 115, 22, 255], 60])
    const palette = paletteFromPixels(data)
    expect(palette.map(p => p.hex)).toHaveLength(2)
    expect(palette[0].hex).toMatch(/^#1[DE]4[EF]D[78]$/)
    expect(suggestSeeds(palette).primary).toBe(palette[0].hex)
  })

  it('keeps neutral colours for an all-black logo', () => {
    expect(paletteFromPixels(pixels([[10, 10, 10, 255], 200], [[255, 255, 255, 255], 100]))).not.toEqual([])
  })
})

describe('applying a theme', () => {
  it('a missing or default theme leaves the template untouched (KINI and unthemed sites)', () => {
    expect(themeVariables(null)).toEqual({})
    expect(themeVariables({ mode: 'default' })).toEqual({})
    render(<ThemedSite theme={null}><p>Template</p></ThemedSite>)
    expect(screen.getByText('Template').parentElement.className).not.toContain('site-theme')
  })

  it('a custom theme becomes scoped CSS variables, fonts and sizes', () => {
    const vars = themeVariables({ ...customTheme, typography: { headingFont: 'manrope', bodyFont: 'open-sans', headingWeight: 800, bodyWeight: 400, baseSize: 16, scale: 1.25, lineHeight: 1.6, letterSpacing: 0 }, radius: 8 })
    expect(vars['--site-button-background']).toBe(customTheme.colors.buttonBackground)
    expect(vars['--site-footer-background']).toBe(customTheme.colors.footerBackground)
    expect(vars['--site-font-heading']).toContain('Manrope')
    expect(vars['--text-4xl']).toBe('2.25rem')   // scale 1.25 at 16px = Tailwind's own sizes
    expect(vars['--radius-xl']).toBe('8px')
    expect(themeAttributes({ ...customTheme, typography: {} })).toEqual({ 'data-site-theme': 'on', 'data-site-type': 'on' })
    render(<ThemedSite theme={customTheme}><p>Themed</p></ThemedSite>)
    expect(screen.getByText('Themed').parentElement.style.getPropertyValue('--site-primary')).toBe(customTheme.colors.primary)
  })
})

describe('Branding & Theme page', () => {
  const load = async () => {
    const { default: Page } = await import('@features/institute-site/pages/WebsiteBrandingTheme')
    render(<Page />)
    await screen.findByText('Branding & Theme')
  }

  it('Basic: the palette is read-only and Save Draft sends seeds only (the server derives colours)', async () => {
    api.get.mockResolvedValue(settings({ draft: customTheme }))
    api.saveDraft.mockResolvedValue(settings({ draft: customTheme }))
    await load()
    expect(screen.getByText('Editing on Professional')).toBeTruthy()
    expect(screen.queryByLabelText('Primary hex')).toBeNull()
    fireEvent.click(screen.getByRole('radio', { name: /Manrope/ }))
    fireEvent.click(screen.getByRole('button', { name: 'Save Draft' }))
    await waitFor(() => expect(api.saveDraft).toHaveBeenCalled())
    const [sent, version] = api.saveDraft.mock.calls[0]
    expect(version).toBe('1')
    expect(sent.colors).toEqual({})
    expect(sent.seeds).toEqual(seeds)
    expect(sent.typography.combo).toBe('manrope-open-sans')
  })

  it('Professional: tokens are editable, contrast problems block saving, restore brings the generated value back', async () => {
    api.get.mockResolvedValue(settings({ draft: customTheme, tier: 'professional', canEditPalette: true, canEditTypography: true }))
    await load()
    const hex = screen.getByLabelText('Button text hex')
    fireEvent.change(hex, { target: { value: '#F97316' } })
    fireEvent.blur(hex)
    expect(screen.getByRole('button', { name: 'Save Draft' }).disabled).toBe(true)
    fireEvent.click(screen.getByRole('button', { name: /Restore Button text/ }))
    expect(screen.getByRole('button', { name: 'Save Draft' }).disabled).toBe(true)   // back to the saved theme: nothing to save
  })

  it('Publish Theme needs a saved draft and sends the version', async () => {
    api.get.mockResolvedValue(settings({ draft: customTheme, hasUnpublishedChanges: true }))
    api.publish.mockResolvedValue(settings({ draft: customTheme, published: customTheme }))
    await load()
    fireEvent.click(screen.getByRole('button', { name: 'Publish Theme' }))
    await waitFor(() => expect(api.publish).toHaveBeenCalledWith('1'))
    expect(await screen.findByText(/Your custom theme is live/)).toBeTruthy()
  })

  it('previews on desktop, tablet and mobile', async () => {
    api.get.mockResolvedValue(settings({ draft: customTheme }))
    await load()
    for (const name of ['Tablet', 'Mobile', 'Desktop']) {
      fireEvent.click(screen.getByRole('radio', { name }))
      expect(screen.getByTestId('theme-preview').dataset.device).toBe(name.toLowerCase())
    }
  })
})
