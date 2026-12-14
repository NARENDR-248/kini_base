import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import KiniAssistant from '@features/kini-assistant/components/KiniAssistant'
import { copilotApi, regenerateCopilotMessage, sendCopilotMessage } from '@features/kini-assistant/services/copilotApi'
import { highlight } from '@features/kini-assistant/services/copilotFormat'

const auth = vi.hoisted(() => ({ user: { id: 7 }, role: 'student', isAuthenticated: true, loading: false }))
vi.mock('@shared/hooks/useAuth', () => ({ useAuth: () => auth }))
vi.mock('@shared/hooks/usePermission', () => ({ default: () => ({ hasPermission: () => true }) }))
vi.mock('@features/kini-assistant/components/ChatWindow', () => ({ default: () => <p>LEGACY ASSISTANT</p> }))
vi.mock('@features/kini-assistant/services/copilotApi', async () => {
  const actual = await vi.importActual('@features/kini-assistant/services/copilotApi')
  return {
    ...actual,
    copilotApi: { profile: vi.fn(), conversations: vi.fn(), create: vi.fn(), conversation: vi.fn(), remove: vi.fn(), feedback: vi.fn() },
    sendCopilotMessage: vi.fn(),
    regenerateCopilotMessage: vi.fn(),
  }
})

const PROFILES = {
  student: {
    role: 'student', title: 'Kini Student Assistant', subtitle: 'AI Learning & Career Copilot', accent: 'blue',
    welcome: "Hi! I'm your personal AI learning assistant.", placeholder: 'Ask anything about your learning...', pageType: 'interview-report',
    suggestions: [{ id: 's-courses', label: 'Show my courses' }, { id: 's-gaps', label: 'Find my skill gaps' }],
    pageSuggestions: [{ id: 'p-explain-score', label: 'Explain my interview score' }],
    aiAvailable: true, aiUnavailableReason: null, maxInputChars: 2000,
  },
  mentor: {
    role: 'mentor', title: 'Kini Mentor Assistant', subtitle: 'AI Teaching & Mentorship Copilot', accent: 'purple',
    welcome: 'Hi! I can help you manage your students.', placeholder: 'Ask about students and mentoring...', pageType: 'mentor-student',
    suggestions: [{ id: 'm-students', label: 'Show my assigned students' }], pageSuggestions: [{ id: 'p-feedback', label: 'Generate feedback' }],
    aiAvailable: true, aiUnavailableReason: null, maxInputChars: 2000,
  },
  'org-admin': {
    role: 'organization', title: 'Kini Organization Assistant', subtitle: 'AI Management & Business Intelligence Copilot', accent: 'emerald',
    welcome: 'Hi! I can help you understand organization performance.', placeholder: 'Ask about your organization...', pageType: 'org-payments',
    suggestions: [{ id: 'o-revenue', label: 'Analyze revenue and payments' }], pageSuggestions: [{ id: 'p-pending-payments', label: 'Summarize pending payments' }],
    aiAvailable: false, aiUnavailableReason: 'AI answers are turned off for the Copilot.', maxInputChars: 2000,
  },
}

const answer = (id, extra = {}) => ({ id, sender: 'assistant', content: 'You have **2** courses.', blocks: [], tools: ['my_courses'], feedback: 0, failureCode: null, createdAt: '2026-12-06T10:00:00Z', ...extra })

const renderAt = (route = '/student/dashboard') => render(<MemoryRouter initialEntries={[route]}><KiniAssistant /></MemoryRouter>)

const openPanel = async (name = /Open Kini Student Assistant/) => {
  fireEvent.click(await screen.findByRole('button', { name }))
  return screen.findByRole('dialog')
}

const BLOCKS = [
  { type: 'stats', title: 'My learning', stats: [{ label: 'Active courses', value: '2' }] },
  { type: 'table', title: 'My courses', columns: ['Course', 'Batch'], rows: [['React', 'B1']] },
  { type: 'bars', title: 'Score by topic', bars: [{ label: 'Hooks', value: 64 }] },
  { type: 'links', links: [{ label: 'My courses', path: '/student/courses' }] },
]

/** A streamed turn: start, a tool, data blocks, the answer in two pieces, done. */
const streamTurn = (userMessageId, saved) => async (_id, _input, { onEvent }) => {
  onEvent('start', { conversationId: 5, userMessageId, title: 'Show my courses' })
  onEvent('tool', { name: 'my_courses', status: 'running' })
  onEvent('tool', { name: 'my_courses', status: 'ok' })
  onEvent('blocks', { blocks: BLOCKS })
  onEvent('delta', { text: 'You have ' })
  onEvent('delta', { text: '**2** courses.' })
  onEvent('done', { message: { ...saved, blocks: BLOCKS } })
}

beforeEach(() => {
  copilotApi.profile.mockImplementation(async () => PROFILES[auth.role])
  copilotApi.conversations.mockResolvedValue([])
  copilotApi.create.mockResolvedValue({ id: 5, title: 'New conversation', updatedAt: '2026-12-06T10:00:00Z', messages: [] })
  copilotApi.feedback.mockImplementation(async (id, value) => ({ ...answer(id), feedback: value }))
})
afterEach(() => { cleanup(); vi.clearAllMocks(); Object.assign(auth, { user: { id: 7 }, role: 'student', isAuthenticated: true, loading: false }) })

describe('Kini AI Copilot', () => {
  it.each([
    ['student', '/student/interview-coach/session/42/report', /Open Kini Student Assistant/, 'AI Learning & Career Copilot', 'Explain my interview score'],
    ['mentor', '/mentor/students/502', /Open Kini Mentor Assistant/, 'AI Teaching & Mentorship Copilot', 'Generate feedback'],
    ['org-admin', '/organization/finance', /Open Kini Organization Assistant/, 'AI Management & Business Intelligence Copilot', 'Summarize pending payments'],
  ])('shows the %s assistant with its own title and page suggestions', async (role, route, button, subtitle, pageSuggestion) => {
    Object.assign(auth, { role })
    renderAt(route)
    const dialog = await openPanel(button)
    expect(within(dialog).getByText(subtitle)).toBeInTheDocument()
    expect(within(dialog).getByRole('region', { name: 'On this page' })).toHaveTextContent(pageSuggestion)
    expect(copilotApi.profile).toHaveBeenCalledWith(route)
    // Attachments, emoji and voice are not offered: they don't work in the Copilot.
    expect(within(dialog).queryByRole('button', { name: /attach|emoji|voice|microphone/i })).not.toBeInTheDocument()
  })

  it('says when only live data is available', async () => {
    Object.assign(auth, { role: 'org-admin' })
    renderAt('/organization/finance')
    const dialog = await openPanel(/Open Kini Organization Assistant/)
    expect(within(dialog).getByText('Live data only')).toBeInTheDocument()
    expect(within(dialog).getByText(/The suggested questions still show live Kini data/)).toBeInTheDocument()
  })

  it('runs a suggestion and renders the data blocks and the streamed answer', async () => {
    sendCopilotMessage.mockImplementation(streamTurn(11, answer(12)))
    renderAt('/student/dashboard')
    const dialog = await openPanel()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Show my courses' }))

    expect(await within(dialog).findByText('Active courses')).toBeInTheDocument()
    expect(sendCopilotMessage).toHaveBeenCalledWith(5, { text: null, suggestionId: 's-courses', route: '/student/dashboard' }, expect.any(Object))
    expect(within(dialog).getByRole('table')).toHaveTextContent('React')
    expect(within(dialog).getByRole('img', { name: 'Hooks: 64' })).toBeInTheDocument()
    expect(within(dialog).getByRole('link', { name: /My courses/ })).toHaveAttribute('href', '/student/courses')
    expect(within(dialog).getByText('2', { selector: 'strong' })).toBeInTheDocument()
    expect(within(dialog).getByRole('button', { name: 'Regenerate answer' })).toBeInTheDocument()
  })

  it('sends typed text with the current route and never a role or id', async () => {
    sendCopilotMessage.mockImplementation(streamTurn(11, answer(12)))
    renderAt('/student/courses')
    const dialog = await openPanel()
    const box = within(dialog).getByLabelText(/Message Kini Student Assistant/)
    fireEvent.change(box, { target: { value: 'What should I learn next?' } })
    fireEvent.keyDown(box, { key: 'Enter' })
    await waitFor(() => expect(sendCopilotMessage).toHaveBeenCalled())
    expect(sendCopilotMessage.mock.calls[0][1]).toEqual({ text: 'What should I learn next?', suggestionId: null, route: '/student/courses' })
  })

  it('stops a streaming answer and reloads what the server kept', async () => {
    sendCopilotMessage.mockImplementation((_id, _input, { onEvent, signal }) => new Promise((_resolve, reject) => {
      onEvent('start', { conversationId: 5, userMessageId: 11, title: 'Hi' })
      onEvent('delta', { text: 'Partial answer' })
      signal.addEventListener('abort', () => reject(Object.assign(new Error('aborted'), { name: 'AbortError' })))
    }))
    copilotApi.conversation.mockResolvedValue({ id: 5, title: 'Hi', messages: [
      { id: 11, sender: 'user', content: 'Hi', blocks: [], tools: [], feedback: 0 },
      answer(12, { content: 'Partial answer', failureCode: 'STOPPED' }),
    ] })
    renderAt()
    const dialog = await openPanel()
    const box = within(dialog).getByLabelText(/Message Kini Student Assistant/)
    fireEvent.change(box, { target: { value: 'Hi' } })
    fireEvent.click(within(dialog).getByRole('button', { name: 'Send message' }))
    fireEvent.click(await within(dialog).findByRole('button', { name: 'Stop answer' }))

    expect(await within(dialog).findByText('Stopped')).toBeInTheDocument()
    expect(copilotApi.conversation).toHaveBeenCalledWith(5)
    expect(within(dialog).getByRole('button', { name: 'Send message' })).toBeInTheDocument()
  })

  it('regenerates the latest answer and saves feedback', async () => {
    sendCopilotMessage.mockImplementation(streamTurn(11, answer(12)))
    regenerateCopilotMessage.mockImplementation(async (_id, _messageId, _route, { onEvent }) => {
      onEvent('start', { conversationId: 5, userMessageId: 11 })
      onEvent('delta', { text: 'A better answer.' })
      onEvent('done', { message: answer(13, { content: 'A better answer.' }) })
    })
    renderAt()
    const dialog = await openPanel()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Show my courses' }))
    fireEvent.click(await within(dialog).findByRole('button', { name: 'Helpful' }))
    await waitFor(() => expect(copilotApi.feedback).toHaveBeenCalledWith(12, 1))
    expect(within(dialog).getByRole('button', { name: 'Helpful' })).toHaveAttribute('aria-pressed', 'true')

    fireEvent.click(within(dialog).getByRole('button', { name: 'Regenerate answer' }))
    expect(await within(dialog).findByText('A better answer.')).toBeInTheDocument()
    expect(regenerateCopilotMessage).toHaveBeenCalledWith(5, 12, '/student/dashboard', expect.any(Object))
    expect(within(dialog).queryByText('courses.', { exact: false })).not.toBeInTheDocument()
  })

  it('shows server errors instead of a fake answer', async () => {
    sendCopilotMessage.mockImplementation(async (_id, _input, { onEvent }) => {
      onEvent('start', { conversationId: 5, userMessageId: 11 })
      onEvent('error', { code: 'ASSISTANT_FAILED', message: 'Something went wrong while answering. Please try again.' })
    })
    renderAt()
    const dialog = await openPanel()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Show my courses' }))
    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Something went wrong while answering')
  })

  it('lists, opens and deletes conversations after confirmation', async () => {
    copilotApi.conversations.mockResolvedValue([{ id: 9, title: 'Interview prep', updatedAt: '2026-12-05T10:00:00Z' }])
    copilotApi.conversation.mockResolvedValue({ id: 9, title: 'Interview prep', messages: [{ id: 1, sender: 'user', content: 'Help me prepare', blocks: [], tools: [], feedback: 0 }, answer(2, { content: 'Start with hooks.' })] })
    copilotApi.remove.mockResolvedValue(null)
    renderAt()
    const dialog = await openPanel()
    fireEvent.click(await within(dialog).findByRole('button', { name: 'Interview prep' }))
    expect(await within(dialog).findByText('Start with hooks.')).toBeInTheDocument()

    fireEvent.click(within(dialog).getByRole('button', { name: 'Delete conversation' }))
    expect(copilotApi.remove).not.toHaveBeenCalled()
    fireEvent.click(within(within(dialog).getByRole('group', { name: 'Confirm delete' })).getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(copilotApi.remove).toHaveBeenCalledWith(9))
    expect(within(dialog).queryByText('Start with hooks.')).not.toBeInTheDocument()
  })

  it('falls back to the existing assistant when the server declines the account', async () => {
    copilotApi.profile.mockRejectedValue(Object.assign(new Error('no'), { status: 403 }))
    renderAt()
    expect(await screen.findByText('LEGACY ASSISTANT')).toBeInTheDocument()
  })

  it('keeps guests and employees on the existing assistant', () => {
    Object.assign(auth, { role: 'employee' })
    renderAt()
    expect(screen.getByText('LEGACY ASSISTANT')).toBeInTheDocument()
    expect(copilotApi.profile).not.toHaveBeenCalled()
  })

  it('renders only internal links from AI text and highlights code', async () => {
    sendCopilotMessage.mockImplementation(streamTurn(11, answer(12, { content: 'See [courses](/student/courses) or [this](https://evil.example).\n\n```js\nconst x = 1 // note\n```' })))
    renderAt()
    const dialog = await openPanel()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Show my courses' }))
    expect(await within(dialog).findByRole('button', { name: 'Copy code' })).toBeInTheDocument()
    expect(within(dialog).getByRole('link', { name: 'courses' })).toHaveAttribute('href', '/student/courses')
    expect(within(dialog).queryByRole('link', { name: 'this' })).not.toBeInTheDocument()
    expect(within(dialog).getByText('const')).toHaveClass('text-sky-300')
  })
})

describe('Copilot stream reader', () => {
  const sse = (chunks, { status = 200, type = 'text/event-stream; charset=utf-8', json } = {}) => vi.fn(async () => ({
    ok: status < 400, status,
    headers: { get: () => type },
    json: async () => json,
    body: { getReader: () => { let i = 0; const enc = new TextEncoder(); return { read: async () => (i < chunks.length ? { value: enc.encode(chunks[i++]), done: false } : { done: true }) } } },
  }))

  it('parses events split across chunks', async () => {
    const { streamCopilot } = await vi.importActual('@features/kini-assistant/services/copilotApi')
    const events = []
    await streamCopilot('/x', { text: 'hi' }, {
      fetchImpl: sse(['event: start\ndata: {"conversationId":5}\n\nevent: del', 'ta\ndata: {"text":"Hel"}\n\n', 'event: delta\r\ndata: {"text":"lo"}\r\n\r\nevent: done\ndata: {"message":{"id":3}}\n\n']),
      onEvent: (name, data) => events.push([name, data]),
    })
    expect(events).toEqual([['start', { conversationId: 5 }], ['delta', { text: 'Hel' }], ['delta', { text: 'lo' }], ['done', { message: { id: 3 } }]])
  })

  it('turns an HTTP error into a readable error with its code', async () => {
    const { streamCopilot, CopilotError } = await vi.importActual('@features/kini-assistant/services/copilotApi')
    const fetchImpl = sse([], { status: 409, type: 'application/json', json: { code: 'NOT_LATEST_ANSWER', message: 'Only the latest answer can be regenerated.' } })
    const error = await streamCopilot('/x', {}, { fetchImpl }).catch((e) => e)
    expect(error).toBeInstanceOf(CopilotError)
    expect([error.status, error.code, error.message]).toEqual([409, 'NOT_LATEST_ANSWER', 'Only the latest answer can be regenerated.'])
    const limited = await streamCopilot('/x', {}, { fetchImpl: sse([], { status: 429, type: 'text/plain' }) }).catch((e) => e)
    expect(limited.message).toMatch(/sending messages quickly/)
  })

  it('highlights keywords, strings and comments', () => {
    const { container } = render(<pre>{highlight('const s = "x" // done', 'js')}</pre>)
    expect(container.querySelector('.text-sky-300')).toHaveTextContent('const')
    expect(container.querySelector('.text-emerald-300')).toHaveTextContent('"x"')
    expect(container.querySelector('.italic')).toHaveTextContent('// done')
  })
})
