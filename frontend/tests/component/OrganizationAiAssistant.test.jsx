import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import OrganizationAiAssistant from '@features/public-assistant/pages/OrganizationAiAssistant'
import { organizationAssistantApi } from '@shared/services/publicAssistantApi'

vi.mock('@shared/services/publicAssistantApi', async (original) => {
  const actual = await original()
  return { ...actual, organizationAssistantApi: Object.fromEntries(Object.keys(actual.organizationAssistantApi).map((key) => [key, vi.fn()])) }
})
vi.mock('sonner', () => ({ toast: { success: vi.fn(), error: vi.fn() } }))

const defaults = {
  enabled: true, slug: 'alpha', instituteName: 'Alpha Academy', assistantName: 'Alpha Academy Assistant', subtitle: 'Admissions help',
  welcomeMessage: 'Default welcome.', placeholder: 'Ask a question…', primaryColor: '#1D4ED8', accentColor: '#F59E0B', logoUrl: null,
  suggestedQuestions: [], quickActions: [{ id: 'explore_courses', label: 'Explore courses' }], leadCapture: true, maxInputChars: 600, courses: [],
}
const stored = { isEnabled: true, assistantName: 'Alpha Guide', subtitle: '', welcomeMessage: '', placeholder: '', primaryColor: '#0F766E', accentColor: '', suggestedQuestions: ['Do you offer placements?'], admissionInfo: '', leadCaptureEnabled: true, showSyllabus: true }
const settings = (over = {}) => ({ saved: stored, effective: defaults, defaults, live: true, notLiveReason: null, websiteSlug: 'alpha', usage: { requestsToday: 12, dailyRequestLimit: 2000, tokensToday: 900, dailyTokenLimit: 400000 }, ...over })
const failure = (status, data = {}) => Object.assign(new Error('failed'), { response: { status, data } })
const mount = () => render(<MemoryRouter><OrganizationAiAssistant /></MemoryRouter>)

beforeEach(() => {
  organizationAssistantApi.settings.mockResolvedValue(settings())
  organizationAssistantApi.saveSettings.mockImplementation(async (input) => settings({ saved: { ...stored, ...input, accentColor: input.accentColor || '' } }))
  organizationAssistantApi.faqs.mockResolvedValue([{ id: 1, question: 'Do you offer placements?', answer: 'Yes, placement support is included.', isActive: true, sortOrder: 0 }])
  organizationAssistantApi.addFaq.mockResolvedValue({ id: 2 })
})
afterEach(() => { cleanup(); vi.clearAllMocks() })

it('previews changes live and saves them without sending an institute id', async () => {
  mount()
  const name = await screen.findByLabelText(/^Assistant name/)
  const preview = screen.getByRole('complementary', { name: 'Live preview' })
  expect(within(preview).getByRole('heading', { name: 'Alpha Guide' })).toBeInTheDocument()
  expect(within(preview).getByText('Default welcome.')).toBeInTheDocument()   // empty field: the institute's default
  expect(preview.querySelector('[style*="--pa-primary"]').style.getPropertyValue('--pa-primary')).toBe('#0F766E')
  expect(screen.getByRole('button', { name: 'Save settings' })).toBeDisabled()

  fireEvent.change(name, { target: { value: 'Admissions Desk' } })
  expect(within(preview).getByRole('heading', { name: 'Admissions Desk' })).toBeInTheDocument()
  expect(screen.getByText('You have unsaved changes.')).toBeInTheDocument()

  fireEvent.click(screen.getByRole('button', { name: 'Save settings' }))
  await waitFor(() => expect(organizationAssistantApi.saveSettings).toHaveBeenCalledTimes(1))
  const sent = organizationAssistantApi.saveSettings.mock.calls[0][0]
  expect(sent).toMatchObject({ assistantName: 'Admissions Desk', primaryColor: '#0F766E', accentColor: null, suggestedQuestions: ['Do you offer placements?'] })
  expect(JSON.stringify(sent)).not.toMatch(/organizationId/i)
  await waitFor(() => expect(screen.getByRole('button', { name: 'Save settings' })).toBeDisabled())
})

it("shows the server's field errors when saving is refused", async () => {
  organizationAssistantApi.saveSettings.mockRejectedValueOnce(failure(400, { message: 'Please check the settings.', errors: { assistantName: 'Use up to 60 characters.' } }))
  mount()
  fireEvent.change(await screen.findByLabelText(/^Assistant name/), { target: { value: 'X' } })
  fireEvent.click(screen.getByRole('button', { name: 'Save settings' }))
  expect(await screen.findByText('Use up to 60 characters.')).toBeInTheDocument()
  expect(screen.getByLabelText(/^Assistant name/)).toHaveValue('X')
})

it('says why the assistant is not live', async () => {
  organizationAssistantApi.settings.mockResolvedValue(settings({ live: false, notLiveReason: 'Publish your website to make the assistant available.' }))
  mount()
  expect(await screen.findByText('Publish your website to make the assistant available.')).toBeInTheDocument()
  expect(screen.queryByRole('link', { name: /Open website/ })).not.toBeInTheDocument()
})

it('shows a load error with a retry', async () => {
  organizationAssistantApi.settings.mockRejectedValueOnce(failure(500, { message: 'Server error.' }))
  mount()
  expect(await screen.findByText('Server error.')).toBeInTheDocument()
  fireEvent.click(screen.getByRole('button', { name: /try again|retry/i }))
  expect(await screen.findByLabelText(/^Assistant name/)).toBeInTheDocument()
})

it('lists the questions and adds one', async () => {
  mount()
  fireEvent.click(screen.getByRole('tab', { name: /FAQ/i }))
  expect(await screen.findByText('Yes, placement support is included.')).toBeInTheDocument()
  fireEvent.click(screen.getByRole('button', { name: /Add question/ }))
  fireEvent.change(screen.getByLabelText(/^Question/), { target: { value: 'What are the timings?' } })
  fireEvent.change(screen.getByLabelText(/^Answer/), { target: { value: 'Weekdays 6–8 pm.' } })
  fireEvent.click(screen.getByRole('button', { name: 'Add question' }))
  await waitFor(() => expect(organizationAssistantApi.addFaq).toHaveBeenCalledWith(expect.objectContaining({ question: 'What are the timings?', answer: 'Weekdays 6–8 pm.' })))
  await waitFor(() => expect(organizationAssistantApi.faqs).toHaveBeenCalledTimes(2))
})
