import { useCallback, useEffect, useRef } from 'react'
import { useLocation, useSearchParams } from 'react-router-dom'
import toast from 'react-hot-toast'

const HIGHLIGHT_MS = 2600

// Opens the conversation named by ?conversationId= (and remembers ?messageId=
// for highlighting). Used by chat notifications, direct URLs and refreshes.
//
// Only conversations returned by GET /chat/conversations for the signed-in
// user can open, so an id from another user or organization never resolves;
// the backend independently rejects its messages. An id that is not in the
// list is retried once (the conversation may be newer than the loaded list)
// and then reported as unavailable.
export function useConversationDeepLink({ conversations, loading, reload, onOpen, onUnavailable }) {
  const location = useLocation()
  const [searchParams, setSearchParams] = useSearchParams()
  const requestedId = searchParams.get('conversationId')
  const requestedMessageId = searchParams.get('messageId')
  const handledKey = useRef(null)
  const retriedFor = useRef(null)
  const ownUpdate = useRef(false)
  const callbacks = useRef({ onOpen, onUnavailable, reload })
  useEffect(() => { callbacks.current = { onOpen, onUnavailable, reload } })

  useEffect(() => {
    // Removing ?messageId= below is this hook's own URL change, not a new request.
    if (ownUpdate.current) {
      ownUpdate.current = false
      handledKey.current = location.key
      return
    }
    if (!requestedId || loading) return
    // One navigation opens a conversation once; later list refreshes must not
    // pull the user back into it.
    if (handledKey.current === location.key) return
    const match = conversations.find((item) => String(item.conversationId) === requestedId)
    if (match) {
      handledKey.current = location.key
      retriedFor.current = null
      callbacks.current.onOpen?.(match)
      return
    }
    if (retriedFor.current !== requestedId) {
      retriedFor.current = requestedId
      callbacks.current.reload?.()
      return
    }
    handledKey.current = location.key
    retriedFor.current = null
    toast.error('This conversation is no longer available.', { id: 'chat-deep-link' })
    callbacks.current.onUnavailable?.()
    setSearchParams((current) => {
      const next = new URLSearchParams(current)
      next.delete('conversationId')
      next.delete('messageId')
      return next
    }, { replace: true })
  }, [requestedId, conversations, loading, location.key, setSearchParams])

  // The linked message stays in the URL only while it is being shown, so a
  // refresh reopens the conversation without highlighting again.
  const clearHighlight = useCallback(() => {
    ownUpdate.current = true
    setSearchParams((current) => {
      const next = new URLSearchParams(current)
      next.delete('messageId')
      return next
    }, { replace: true })
  }, [setSearchParams])

  return { highlightMessageId: requestedMessageId, clearHighlight }
}

// Scrolls to the highlighted message once the conversation's messages are on
// screen, then clears the highlight. A message that is not there (deleted, or
// older than the loaded page) is skipped silently: the conversation stays open.
export function useMessageHighlight({ messageId, conversationId, messages, loading, onDone }) {
  const done = useRef(onDone)
  useEffect(() => { done.current = onDone })
  const ready = messageId != null && conversationId != null && !loading && messages.length > 0

  useEffect(() => {
    if (!ready) return undefined
    let clearTimer
    // After the page's own scroll-to-latest has been queued.
    const scrollTimer = window.setTimeout(() => {
      const node = document.querySelector(`[data-message-id="${CSS.escape(String(messageId))}"]`)
      if (!node) { done.current?.(); return }
      try { node.scrollIntoView({ behavior: 'smooth', block: 'center' }) } catch { /* highlight still shows */ }
      clearTimer = window.setTimeout(() => done.current?.(), HIGHLIGHT_MS)
    }, 250)
    return () => { window.clearTimeout(scrollTimer); window.clearTimeout(clearTimer) }
  }, [ready, messageId, conversationId])
}

export const highlightedMessageClass = 'rounded-2xl bg-amber-100/80 ring-2 ring-amber-300 ring-offset-2 ring-offset-transparent transition-colors duration-500'

export default useConversationDeepLink
