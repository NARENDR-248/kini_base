import { act, cleanup, fireEvent, render, renderHook, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import toast from 'react-hot-toast'
import { NotificationCenter } from '@/features/mentor/pages/MentorNotifications'
import { notificationService } from '@shared/services/notificationService'
import { useConversationDeepLink } from '@shared/hooks/useConversationDeepLink'

vi.mock('@shared/services/notificationService', () => ({ notificationService: {
  getStudentNotifications: vi.fn(), getMentorNotifications: vi.fn(), markRead: vi.fn(),
} }))
vi.mock('react-hot-toast', () => ({ default: Object.assign(vi.fn(), { error: vi.fn(), success: vi.fn() }) }))
afterEach(() => { cleanup(); vi.clearAllMocks() })

const Where = () => { const location = useLocation(); return <p data-testid="where">{location.pathname + location.search}</p> }
const chatNotice = (overrides = {}) => ({
  notificationId: 9, title: 'New Chat Message', message: 'MAHESH MAHI: hiii', isRead: false,
  notificationType: 'ChatMessageReceived', referenceType: 'ChatConversation', referenceId: 14,
  link: '/student/mentor-chat?conversationId=14&messageId=91', ...overrides,
})
const renderCenter = (recipientType = 'student') => render(
  <MemoryRouter initialEntries={['/notifications']}>
    <Routes>
      <Route path="/notifications" element={<NotificationCenter recipientType={recipientType} recipientId={5} notificationCategories={['All', 'Unread']} hideAnalytics hideSecondaryPanels hideSettings />} />
      <Route path="*" element={<Where />} />
    </Routes>
  </MemoryRouter>,
)

describe('Notifications page: chat notifications', () => {
  it('marks an unread chat notification read once and opens its conversation', async () => {
    notificationService.getStudentNotifications.mockResolvedValue([chatNotice()])
    notificationService.markRead.mockResolvedValue({})
    renderCenter()
    fireEvent.click(await screen.findByText('New Chat Message'))
    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent('/student/mentor-chat?conversationId=14&messageId=91'))
    expect(notificationService.markRead).toHaveBeenCalledTimes(1)
    expect(notificationService.markRead).toHaveBeenCalledWith(9)
  })

  it('opens the conversation from the action icon for an already-read notification without another read call', async () => {
    notificationService.getMentorNotifications.mockResolvedValue([chatNotice({ isRead: true, link: null })])
    renderCenter('mentor')
    fireEvent.click(await screen.findByRole('button', { name: 'Open conversation' }))
    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent('/mentor/messages?conversationId=14'))
    expect(notificationService.markRead).not.toHaveBeenCalled()
  })

  it('keeps non-chat notifications on the page', async () => {
    notificationService.getStudentNotifications.mockResolvedValue([{ notificationId: 3, title: 'Live Class Scheduled', isRead: false, notificationType: 'LiveClassScheduled', referenceType: 'LiveClass', referenceId: 14 }])
    notificationService.markRead.mockResolvedValue({})
    renderCenter()
    fireEvent.click(await screen.findByText('Live Class Scheduled'))
    await waitFor(() => expect(notificationService.markRead).toHaveBeenCalledWith(3))
    expect(screen.queryByTestId('where')).not.toBeInTheDocument()
  })
})

describe('Chat module deep link', () => {
  const wrapper = (entry) => ({ children }) => <MemoryRouter initialEntries={[entry]}>{children}<Where /></MemoryRouter>
  const list = [{ conversationId: 14, name: 'Mahesh' }, { conversationId: 15, name: 'Group' }]

  it('opens the exact conversation and exposes the linked message once the list has loaded', async () => {
    const onOpen = vi.fn()
    const { result, rerender } = renderHook((props) => useConversationDeepLink({ onOpen, ...props }),
      { wrapper: wrapper('/chat?conversationId=15&messageId=91'), initialProps: { conversations: [], loading: true } })
    expect(onOpen).not.toHaveBeenCalled()
    rerender({ conversations: list, loading: false })
    expect(onOpen).toHaveBeenCalledTimes(1)
    expect(onOpen).toHaveBeenCalledWith(list[1])
    expect(result.current.highlightMessageId).toBe('91')
    // A later list refresh (polling, unread counts) does not reopen it.
    rerender({ conversations: [...list], loading: false })
    expect(onOpen).toHaveBeenCalledTimes(1)
    // Clearing the highlight keeps the conversation in the URL for a refresh.
    act(() => result.current.clearHighlight())
    expect(screen.getByTestId('where')).toHaveTextContent('/chat?conversationId=15')
    expect(screen.getByTestId('where')).not.toHaveTextContent('messageId')
    expect(onOpen).toHaveBeenCalledTimes(1)
  })

  it('reloads once for an unknown conversation, then reports it unavailable and never opens it', async () => {
    const onOpen = vi.fn(); const onUnavailable = vi.fn(); const reload = vi.fn()
    const { rerender } = renderHook((props) => useConversationDeepLink({ onOpen, onUnavailable, reload, ...props }),
      { wrapper: wrapper('/chat?conversationId=999&messageId=1'), initialProps: { conversations: list, loading: false } })
    expect(reload).toHaveBeenCalledTimes(1)
    expect(onUnavailable).not.toHaveBeenCalled()
    rerender({ conversations: list, loading: true })
    rerender({ conversations: [...list], loading: false })
    expect(reload).toHaveBeenCalledTimes(1)
    expect(onUnavailable).toHaveBeenCalledTimes(1)
    expect(onOpen).not.toHaveBeenCalled()
    expect(toast.error).toHaveBeenCalledWith('This conversation is no longer available.', expect.anything())
    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent(/^\/chat$/))
  })

  it('does nothing without a conversationId', () => {
    const onOpen = vi.fn(); const reload = vi.fn()
    renderHook(() => useConversationDeepLink({ conversations: list, loading: false, onOpen, reload }), { wrapper: wrapper('/chat?studentId=4') })
    expect(onOpen).not.toHaveBeenCalled()
    expect(reload).not.toHaveBeenCalled()
  })
})
