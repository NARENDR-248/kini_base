import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import PublicAssistant from '@features/public-assistant/PublicAssistant'
import KiniAssistant from '@features/kini-assistant/components/KiniAssistant'
import { courseLinks, instituteSlugOf, showsMainSiteAssistant } from '@features/public-assistant/assistantRoutes'
import { validateLead } from '@features/public-assistant/leadValidation'
import { brandStyle, safeHex } from '@features/public-assistant/assistantFormat'
import { publicAssistantApi } from '@shared/services/publicAssistantApi'

const auth = vi.hoisted(() => ({ user: null, role: 'guest', isAuthenticated: false, loading: false }))
vi.mock('@shared/hooks/useAuth', () => ({ useAuth: () => auth }))
vi.mock('@shared/hooks/usePermission', () => ({ default: () => ({ hasPermission: () => true }) }))
vi.mock('@shared/services/publicAssistantApi', async (original) => {
  const actual = await original()
  const mocked = (object) => Object.fromEntries(Object.keys(object).map((key) => [key, vi.fn()]))
  return { ...actual, publicAssistantApi: mocked(actual.publicAssistantApi), organizationAssistantApi: mocked(actual.organizationAssistantApi) }
})
vi.mock('@features/kini-assistant/components/ChatWindow', () => ({ default: () => <div>OLD ASSISTANT</div> }))
vi.mock('@features/kini-assistant/components/CopilotWindow', () => ({ default: () => <div>COPILOT</div> }))
vi.mock('@features/kini-assistant/hooks/useKiniCopilot', () => ({ useKiniCopilot: () => ({ unsupported: false }) }))
vi.mock('@features/kini-assistant/hooks/useKiniAssistant', () => ({ useKiniAssistantState: () => ({}) }))

const QUICK = [
  { id: 'explore_courses', label: 'Explore courses' }, { id: 'fees_duration', label: 'Fees & duration' },
  { id: 'find_course', label: 'Find the right course' }, { id: 'meet_mentors', label: 'Meet mentors' },
  { id: 'upcoming_batches', label: 'Upcoming batches' }, { id: 'talk_counselor', label: 'Talk to a counselor' },
]
const institute = (over = {}) => ({
  enabled: true, slug: 'alpha', organizationId: 3, instituteName: 'Alpha Academy', assistantName: 'Alpha Guide', subtitle: 'Admissions help',
  welcomeMessage: 'Welcome to Alpha Academy.', placeholder: 'Ask Alpha…', primaryColor: '#0F766E', accentColor: '#F59E0B', logoUrl: null,
  suggestedQuestions: ['Do you offer placements?'], quickActions: QUICK, leadCapture: true, maxInputChars: 600,
  courses: [{ id: 11, title: 'Alpha Python' }], ...over,
})
const BETA = institute({ slug: 'beta', organizationId: 4, instituteName: 'Beta Institute', assistantName: 'Beta Helper', welcomeMessage: 'Hello from Beta.',
  placeholder: 'Ask Beta…', primaryColor: '#7C3AED', suggestedQuestions: [], courses: [{ id: 22, title: 'Beta Design' }] })
const answer = (over = {}) => ({ message: { id: 501, sender: 'assistant', content: 'We have **one** course.', feedback: 0, cards: [], ...over }, quickReplies: [{ id: 'fees_duration', label: 'Fees & duration' }] })
const failure = (status, data = {}) => Object.assign(new Error('failed'), { response: { status, data } })

function Where() { const l = useLocation(); return <p data-testid="where">{l.pathname + l.search}</p> }
const mount = (ui, path = '/institute/alpha') => render(<MemoryRouter initialEntries={[path]}><Routes><Route path="*" element={<>{ui}<Where /></>} /></Routes></MemoryRouter>)
const openChat = async (name = 'Chat with Alpha Guide') => { fireEvent.click(await screen.findByRole('button', { name })); await screen.findByRole('list', { name: 'Quick actions' }) }

beforeEach(() => {
  publicAssistantApi.config.mockImplementation(async (slug) => (slug === 'beta' ? BETA : institute()))
  publicAssistantApi.session.mockImplementation(async (slug) => ({ sessionToken: `token-${slug || 'main'}`, messages: [] }))
  publicAssistantApi.chat.mockResolvedValue(answer())
  publicAssistantApi.lead.mockResolvedValue({ ok: true })
  publicAssistantApi.feedback.mockResolvedValue({ ok: true })
})
afterEach(() => { cleanup(); sessionStorage.clear(); localStorage.clear(); vi.clearAllMocks(); Object.assign(auth, { user: null, role: 'guest', isAuthenticated: false, loading: false }) })

describe('public assistant: branding and configuration per institute', () => {
  it('shows each institute its own name, texts, colours and questions from the server', async () => {
    mount(<PublicAssistant slug="alpha" />)
    await openChat()
    const dialog = screen.getByRole('dialog', { name: 'Alpha Guide chat' })
    expect(within(dialog).getByRole('heading', { name: 'Alpha Guide' })).toBeInTheDocument()
    expect(within(dialog).getByText('Welcome to Alpha Academy.')).toBeInTheDocument()
    expect(within(dialog).getByPlaceholderText('Ask Alpha…')).toBeInTheDocument()
    expect(within(dialog).getByRole('button', { name: 'Do you offer placements?' })).toBeInTheDocument()
    expect(dialog.parentElement.style.getPropertyValue('--pa-primary')).toBe('#0F766E')
    expect(publicAssistantApi.config).toHaveBeenCalledWith('alpha')
    cleanup()

    mount(<PublicAssistant slug="beta" />, '/institute/beta')
    await openChat('Chat with Beta Helper')
    const other = screen.getByRole('dialog', { name: 'Beta Helper chat' })
    expect(within(other).getByText('Hello from Beta.')).toBeInTheDocument()
    expect(other.parentElement.style.getPropertyValue('--pa-primary')).toBe('#7C3AED')
    expect(screen.queryByText(/Alpha/)).not.toBeInTheDocument()
  })

  it('shows the six quick actions and no internal panels', async () => {
    mount(<PublicAssistant slug="alpha" />)
    await openChat()
    expect(within(screen.getByRole('list', { name: 'Quick actions' })).getAllByRole('button').map((b) => b.textContent)).toEqual(QUICK.map((a) => a.label))
    expect(within(screen.getByRole('dialog')).queryByText(/memory|session|context|subscription|employees|dashboard/i)).not.toBeInTheDocument()
  })

  it('shows no launcher when the institute has the assistant off, or the address is unknown', async () => {
    publicAssistantApi.config.mockResolvedValueOnce({ enabled: false })
    mount(<PublicAssistant slug="alpha" />)
    await waitFor(() => expect(publicAssistantApi.config).toHaveBeenCalled())
    expect(screen.queryByRole('button', { name: /chat/i })).not.toBeInTheDocument()
    cleanup()
    publicAssistantApi.config.mockRejectedValueOnce(failure(404, { code: 'ASSISTANT_NOT_FOUND' }))
    mount(<PublicAssistant slug="nobody" />, '/institute/nobody')
    await waitFor(() => expect(publicAssistantApi.config).toHaveBeenCalledTimes(2))
    expect(screen.queryByRole('button', { name: /chat/i })).not.toBeInTheDocument()
    expect(publicAssistantApi.session).not.toHaveBeenCalled()
  })

  it('never sends an institute id; the address is the only thing that names the institute', async () => {
    mount(<PublicAssistant slug="alpha" />)
    await openChat()
    fireEvent.click(screen.getByRole('button', { name: 'Explore courses' }))
    await screen.findByText('one')
    expect(publicAssistantApi.chat).toHaveBeenCalledWith('alpha', { actionId: 'explore_courses', sessionToken: 'token-alpha' })
    for (const call of [...publicAssistantApi.session.mock.calls, ...publicAssistantApi.chat.mock.calls]) expect(JSON.stringify(call)).not.toMatch(/organizationId/i)
  })

  it('keeps one session per institute', async () => {
    mount(<PublicAssistant slug="alpha" />)
    await openChat()
    cleanup()
    mount(<PublicAssistant slug="beta" />, '/institute/beta')
    await openChat('Chat with Beta Helper')
    expect(publicAssistantApi.session).toHaveBeenNthCalledWith(1, 'alpha', null)
    expect(publicAssistantApi.session).toHaveBeenNthCalledWith(2, 'beta', null)   // alpha's token is not offered to beta
    expect(sessionStorage.getItem('kini:public-assistant:alpha')).toBe('token-alpha')
    expect(sessionStorage.getItem('kini:public-assistant:beta')).toBe('token-beta')
    cleanup()
    mount(<PublicAssistant slug="alpha" />)
    await openChat()
    expect(publicAssistantApi.session).toHaveBeenLastCalledWith('alpha', 'token-alpha')
  })
})

describe('public assistant: conversation', () => {
  it('hides the quick actions once chatting starts and shows the answer with follow-up questions', async () => {
    mount(<PublicAssistant slug="alpha" />)
    await openChat()
    fireEvent.change(screen.getByLabelText('Your question'), { target: { value: 'What do you teach?' } })
    fireEvent.click(screen.getByRole('button', { name: 'Send' }))
    expect(await screen.findByText('one')).toBeInTheDocument()   // **one** rendered as bold text
    expect(screen.queryByRole('list', { name: 'Quick actions' })).not.toBeInTheDocument()
    expect(screen.getByText('What do you teach?')).toBeInTheDocument()
    expect(within(screen.getByRole('list', { name: 'Suggested next questions' })).getByRole('button', { name: 'Fees & duration' })).toBeInTheDocument()
    expect(publicAssistantApi.chat).toHaveBeenCalledWith('alpha', { text: 'What do you teach?', sessionToken: 'token-alpha' })
  })

  it('renders an answer as text, never as HTML', async () => {
    publicAssistantApi.chat.mockResolvedValue(answer({ content: '<img src=x onerror=alert(1)> hello' }))
    mount(<PublicAssistant slug="alpha" />)
    await openChat()
    fireEvent.click(screen.getByRole('button', { name: 'Explore courses' }))
    expect(await screen.findByText('<img src=x onerror=alert(1)> hello')).toBeInTheDocument()
    expect(document.querySelector('img[src="x"]')).toBeNull()
  })

  it('course cards link to the existing application page and the institute course list', async () => {
    publicAssistantApi.chat.mockResolvedValue(answer({ cards: [{ type: 'courses', title: 'Courses', courses: [{ id: 11, title: 'Alpha Python', fee: 25000, duration: '3 months', level: 'Beginner' }] }, { type: 'counselor' }] }))
    mount(<PublicAssistant slug="alpha" />)
    await openChat()
    fireEvent.click(screen.getByRole('button', { name: 'Explore courses' }))
    const card = await screen.findByRole('region', { name: 'Courses' })
    expect(within(card).getByText('Alpha Python')).toBeInTheDocument()
    expect(within(card).getByText(/25,000/)).toBeInTheDocument()
    expect(within(card).getByRole('link', { name: 'View details' })).toHaveAttribute('href', '/institute/alpha#courses')
    expect(screen.getByRole('button', { name: 'Request a call' })).toBeInTheDocument()
    const apply = within(card).getByRole('link', { name: 'Apply' })
    expect(apply).toHaveAttribute('href', '/enrollment?courseId=11')
    fireEvent.click(apply)
    expect(screen.getByTestId('where')).toHaveTextContent('/enrollment?courseId=11')
  })

  it('shows a failed answer with Try again, and sends the same question again', async () => {
    publicAssistantApi.chat.mockRejectedValueOnce(new Error('Network Error'))
    mount(<PublicAssistant slug="alpha" />)
    await openChat()
    fireEvent.click(screen.getByRole('button', { name: 'Meet mentors' }))
    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent("I couldn't answer just now")
    fireEvent.click(within(alert).getByRole('button', { name: 'Try again' }))
    expect(await screen.findByText('one')).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.getAllByText('Meet mentors')).toHaveLength(1)
    expect(publicAssistantApi.chat).toHaveBeenCalledTimes(2)
  })

  it('shows the server message when a limit is reached, without a retry', async () => {
    publicAssistantApi.chat.mockRejectedValueOnce(failure(429, { code: 'RATE_LIMITED', message: 'Too many questions. Please wait a few minutes.' }))
    mount(<PublicAssistant slug="alpha" />)
    await openChat()
    fireEvent.click(screen.getByRole('button', { name: 'Meet mentors' }))
    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('Too many questions. Please wait a few minutes.')
    expect(within(alert).queryByRole('button')).not.toBeInTheDocument()
  })

  it('starts a new session once when the old one has ended', async () => {
    publicAssistantApi.chat.mockRejectedValueOnce(failure(404, { code: 'SESSION_NOT_FOUND' }))
    mount(<PublicAssistant slug="alpha" />)
    await openChat()
    fireEvent.click(screen.getByRole('button', { name: 'Meet mentors' }))
    expect(await screen.findByText('one')).toBeInTheDocument()
    expect(publicAssistantApi.session).toHaveBeenCalledTimes(2)
  })

  it('shows a start error with a working Try again', async () => {
    publicAssistantApi.session.mockRejectedValueOnce(new Error('Network Error'))
    mount(<PublicAssistant slug="alpha" />)
    fireEvent.click(await screen.findByRole('button', { name: 'Chat with Alpha Guide' }))
    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent("The chat couldn't start")
    fireEvent.click(within(alert).getByRole('button', { name: 'Try again' }))
    expect(await screen.findByRole('list', { name: 'Quick actions' })).toBeInTheDocument()
  })

  it('records a rating and takes it back if saving fails', async () => {
    mount(<PublicAssistant slug="alpha" />)
    await openChat()
    fireEvent.click(screen.getByRole('button', { name: 'Explore courses' }))
    fireEvent.click(await screen.findByRole('button', { name: 'Helpful' }))
    expect(screen.getByRole('button', { name: 'Helpful' })).toHaveAttribute('aria-pressed', 'true')
    expect(publicAssistantApi.feedback).toHaveBeenCalledWith('alpha', { sessionToken: 'token-alpha', messageId: 501, value: 1 })
    publicAssistantApi.feedback.mockRejectedValueOnce(new Error('Network Error'))
    fireEvent.click(screen.getByRole('button', { name: 'Not helpful' }))
    await waitFor(() => expect(screen.getByRole('button', { name: 'Helpful' })).toHaveAttribute('aria-pressed', 'true'))
    expect(screen.getByRole('button', { name: 'Not helpful' })).toHaveAttribute('aria-pressed', 'false')
  })

  it('closes with Escape and returns focus to the launcher', async () => {
    mount(<PublicAssistant slug="alpha" />)
    await openChat()
    fireEvent.keyDown(window, { key: 'Escape' })
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Chat with Alpha Guide' })).toHaveFocus()
  })
})

describe('public assistant: counselor callback form', () => {
  const openForm = async () => { mount(<PublicAssistant slug="alpha" />); await openChat(); fireEvent.click(screen.getByRole('button', { name: 'Talk to a counselor' })) }

  it('validates name, contact and consent before sending', async () => {
    await openForm()
    fireEvent.click(screen.getByRole('button', { name: 'Request a call back' }))
    expect(screen.getByText('Enter your name.')).toBeInTheDocument()
    expect(screen.getByText('Enter an email address or a phone number.')).toBeInTheDocument()
    expect(screen.getByText('Please agree to be contacted.')).toBeInTheDocument()
    expect(publicAssistantApi.lead).not.toHaveBeenCalled()
    expect(validateLead({ name: 'Asha', email: 'nope', phone: '12', consent: true })).toEqual({ email: 'Enter a valid email address.', phone: 'Enter a valid phone number (7–15 digits).' })
    expect(validateLead({ name: 'Asha', email: '', phone: '+91 98765 43210', consent: true })).toEqual({})
  })

  it('sends the request for this institute and confirms it', async () => {
    await openForm()
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: ' Asha Rao ' } })
    fireEvent.change(screen.getByLabelText(/^Email/), { target: { value: 'asha@example.com' } })
    fireEvent.change(screen.getByLabelText(/^Course/), { target: { value: '11' } })
    fireEvent.change(screen.getByLabelText(/Preferred time/), { target: { value: 'After 6 pm' } })
    fireEvent.click(screen.getByRole('checkbox'))
    fireEvent.click(screen.getByRole('button', { name: 'Request a call back' }))
    expect(await screen.findByText('Request sent')).toBeInTheDocument()
    expect(screen.getByText(/A counselor from Alpha Academy will contact you soon/)).toBeInTheDocument()
    expect(publicAssistantApi.lead).toHaveBeenCalledWith('alpha', { name: 'Asha Rao', email: 'asha@example.com', phone: null, courseId: 11, preferredTime: 'After 6 pm', consent: true, website: '', sessionToken: 'token-alpha' })
  })

  it("shows the server's field errors and keeps what was typed", async () => {
    publicAssistantApi.lead.mockRejectedValueOnce(failure(400, { code: 'VALIDATION_ERROR', message: 'Please check the form.', errors: { phone: 'Enter a valid phone number.' } }))
    await openForm()
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'Asha' } })
    fireEvent.change(screen.getByLabelText(/^Phone/), { target: { value: '9876543210' } })
    fireEvent.click(screen.getByRole('checkbox'))
    fireEvent.click(screen.getByRole('button', { name: 'Request a call back' }))
    expect(await screen.findByText('Please check the form.')).toBeInTheDocument()
    expect(screen.getByText('Enter a valid phone number.')).toBeInTheDocument()
    expect(screen.getByLabelText(/^Name/)).toHaveValue('Asha')
  })

  it('asks the assistant instead when the institute has the form off', async () => {
    publicAssistantApi.config.mockResolvedValue(institute({ leadCapture: false }))
    await openForm()
    expect(await screen.findByText('one')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Request a call back' })).not.toBeInTheDocument()
    expect(publicAssistantApi.chat).toHaveBeenCalledWith('alpha', { actionId: 'talk_counselor', sessionToken: 'token-alpha' })
  })
})

describe('which assistant a page gets', () => {
  it('reads the institute from /institute/{slug} only', () => {
    expect(instituteSlugOf('/institute/Alpha-Academy')).toBe('alpha-academy')
    expect(instituteSlugOf('/institute/alpha/')).toBe('alpha')
    expect(instituteSlugOf('/institute/alpha/courses')).toBeNull()
    expect(instituteSlugOf('/courses')).toBeNull()
    expect(instituteSlugOf('/institute/%E0%A4%A')).toBeNull()
    expect(showsMainSiteAssistant('/')).toBe(true)
    for (const path of ['/platform', '/subscription-plans', '/enrollment', '/checkout/5', '/website-templates']) expect(showsMainSiteAssistant(path)).toBe(false)
  })

  it("gives visitors the institute's assistant on its website and the main site's elsewhere", async () => {
    mount(<KiniAssistant />, '/institute/beta')
    expect(await screen.findByRole('button', { name: 'Chat with Beta Helper' })).toBeInTheDocument()
    expect(publicAssistantApi.config).toHaveBeenCalledWith('beta')
    expect(screen.queryByText('OLD ASSISTANT')).not.toBeInTheDocument()
    cleanup()
    mount(<KiniAssistant />, '/courses')
    expect(await screen.findByRole('button', { name: 'Chat with Alpha Guide' })).toBeInTheDocument()
    expect(publicAssistantApi.config).toHaveBeenLastCalledWith(undefined)
    cleanup()
    mount(<KiniAssistant />, '/enrollment')
    expect(publicAssistantApi.config).toHaveBeenCalledTimes(2)
    expect(screen.queryByRole('button', { name: /chat/i })).not.toBeInTheDocument()
  })

  it('keeps the Copilot for signed-in students, mentors and organization admins, and the old assistant for other roles', async () => {
    for (const role of ['student', 'mentor', 'org-admin']) {
      Object.assign(auth, { user: { id: 7 }, role, isAuthenticated: true })
      mount(<KiniAssistant />, '/dashboard')
      expect(screen.getByText('COPILOT')).toBeInTheDocument()
      cleanup()
    }
    Object.assign(auth, { user: { id: 8 }, role: 'employee', isAuthenticated: true })
    mount(<KiniAssistant />, '/dashboard')
    expect(screen.getByText('OLD ASSISTANT')).toBeInTheDocument()
    expect(publicAssistantApi.config).not.toHaveBeenCalled()
    cleanup()
    // On an institute's website even a signed-in person gets that institute's public assistant, not their private one.
    mount(<KiniAssistant />, '/institute/beta')
    expect(await screen.findByRole('button', { name: 'Chat with Beta Helper' })).toBeInTheDocument()
    expect(screen.queryByText('OLD ASSISTANT')).not.toBeInTheDocument()
  })

  it('builds course links from the configuration', () => {
    const navigate = vi.fn()
    expect(courseLinks(institute(), navigate).details()).toBe('/institute/alpha#courses')
    expect(courseLinks(institute({ slug: null }), navigate).details()).toBe('/courses')
    expect(courseLinks(institute(), navigate).apply({ id: 11 })).toBe('/enrollment?courseId=11')
  })
})

describe('colours', () => {
  it('accepts only hex colours and picks readable text on them', () => {
    expect(safeHex('red; background:url(x)', '#112233')).toBe('#112233')
    expect(safeHex('javascript:alert(1)', '#112233')).toBe('#112233')
    expect(safeHex('#0F766E', '#112233')).toBe('#0F766E')
    expect(brandStyle({ primaryColor: '#FFFFFF', accentColor: '#000000' })['--pa-on-primary']).not.toBe(brandStyle({ primaryColor: '#000000', accentColor: '#000000' })['--pa-on-primary'])
  })
})
