import { useCallback, useEffect, useState } from 'react'
import { motion } from 'framer-motion'
import { Bell, CalendarCheck, CheckCheck, Eye, FileText, Trash2 } from 'lucide-react'
import { useNavigate } from 'react-router-dom'
import toast from 'react-hot-toast'
import { staffNotificationsApi } from '@shared/services/attendanceCorrectionsApi'
import { notificationDestination } from '@shared/utils/notificationDestination'

// HRMS Phase 2: the signed-in staff member's own notifications (Employee and HR portals), from
// GET /api/v1/notifications/employee/me. The server finds the staff record from the sign-in.
const typeConfig = {
  attendance: { bg: 'bg-blue-100 dark:bg-blue-500/15', icon: CalendarCheck, color: 'text-blue-600' },
  other: { bg: 'bg-slate-100 dark:bg-slate-500/15', icon: FileText, color: 'text-slate-600' },
}
// The header bell listens for this and refreshes its unread count.
const notifyNotificationsChanged = () => window.dispatchEvent(new Event('kini:notifications-changed'))
const kindOf = (n) => (/^AttendanceCorrection/.test(n.notificationType ?? '') ? 'attendance' : 'other')
const timeText = (value) => {
  if (!value) return ''
  const d = new Date(/[zZ]|[+-]\d{2}:\d{2}$/.test(value) ? value : `${value}Z`)
  return Number.isNaN(d.getTime()) ? '' : new Intl.DateTimeFormat('en-IN', { day: '2-digit', month: 'short', hour: 'numeric', minute: '2-digit' }).format(d)
}

export default function EmployeeNotifications() {
  const navigate = useNavigate()
  const [state, setState] = useState({ loading: true, error: '', items: [] })

  const load = useCallback(() =>
    Promise.resolve().then(() => staffNotificationsApi.list({ pageSize: 100 })).then(
      (rows) => setState({ loading: false, error: '', items: Array.isArray(rows) ? rows : [] }),
      (err) => setState({ loading: false, error: err?.response?.status === 403 ? '' : 'Notifications could not be loaded.', items: [] })), [])
  useEffect(() => { load() }, [load])

  const changed = () => { notifyNotificationsChanged(); load() }
  const markAllRead = async () => {
    try { await staffNotificationsApi.markAllRead(); toast.success('All notifications marked as read'); changed() }
    catch { toast.error('Unable to mark notifications as read.') }
  }
  const markAsRead = async (n) => {
    try { await staffNotificationsApi.markRead(n.notificationId); changed() }
    catch { toast.error('Unable to mark the notification as read.') }
  }
  const remove = async (n) => {
    try { await staffNotificationsApi.remove(n.notificationId); toast.success('Notification removed'); changed() }
    catch { toast.error('Unable to remove the notification.') }
  }
  const openItem = async (n) => {
    if (!n.isRead) { try { await staffNotificationsApi.markRead(n.notificationId); notifyNotificationsChanged() } catch { /* opening still works */ } }
    navigate(notificationDestination(n, 'employee'))
  }

  const unreadCount = state.items.filter((n) => !n.isRead).length

  return (
    <div className="max-w-3xl mx-auto px-4 sm:px-5 py-4 sm:py-5 lg:py-6">
      <div className="flex items-center justify-between mb-6">
        <div>
          <h1 className="text-xl sm:text-2xl font-bold text-slate-900 dark:text-white">Notifications</h1>
          <p className="mt-1 text-sm text-slate-500">{unreadCount} unread · {state.items.length} total</p>
        </div>
        {unreadCount > 0 && (
          <button type="button" onClick={markAllRead}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-semibold text-blue-600 hover:bg-blue-50 dark:hover:bg-blue-500/10 transition-colors">
            <CheckCheck className="w-3.5 h-3.5" />Mark all read
          </button>
        )}
      </div>
      {state.loading ? (
        <p role="status" className="py-16 text-center text-sm text-slate-500">Loading notifications…</p>
      ) : state.error ? (
        <p role="alert" className="py-16 text-center text-sm text-rose-600">{state.error} <button type="button" className="font-semibold underline" onClick={load}>Try again</button></p>
      ) : state.items.length === 0 ? (
        <div className="flex flex-col items-center justify-center py-16 text-slate-400">
          <Bell className="w-16 h-16 mb-4 opacity-30" />
          <p className="text-sm font-medium">No notifications</p>
          <p className="text-xs mt-1">You're all caught up!</p>
        </div>
      ) : (
        <ul className="space-y-2">
          {state.items.map((n, i) => {
            const config = typeConfig[kindOf(n)]
            const unread = !n.isRead
            return (
              <motion.li key={n.notificationId} initial={{ opacity: 0, y: 8 }} animate={{ opacity: 1, y: 0 }} transition={{ delay: Math.min(0.03 * i, 0.3) }}
                className={`flex items-start gap-3 rounded-xl p-4 transition-all ${unread ? 'bg-blue-50/50 dark:bg-blue-500/[0.03] border border-blue-200/50 dark:border-blue-500/10' : 'border border-transparent hover:bg-slate-50 dark:hover:bg-slate-800/30'}`}>
                <div className={`w-9 h-9 rounded-xl ${config.bg} flex items-center justify-center shrink-0`}>
                  <config.icon className={`w-4 h-4 ${config.color}`} aria-hidden="true" />
                </div>
                <button type="button" className="min-w-0 flex-1 text-left" onClick={() => openItem(n)}>
                  <p className={`text-sm ${unread ? 'font-bold text-slate-900 dark:text-white' : 'font-medium text-slate-700 dark:text-slate-300'}`}>{n.title}</p>
                  <p className="text-xs text-slate-500 mt-0.5">{n.message}</p>
                  <p className="text-[10px] text-slate-400 mt-1">{timeText(n.createdAt)}</p>
                </button>
                <div className="flex items-center gap-1 shrink-0">
                  {unread && (
                    <button type="button" onClick={() => markAsRead(n)} className="p-1 rounded-lg hover:bg-blue-100 dark:hover:bg-blue-500/20 text-blue-600 transition-colors" title="Mark as read" aria-label={`Mark “${n.title}” as read`}>
                      <Eye className="w-3.5 h-3.5" />
                    </button>
                  )}
                  <button type="button" onClick={() => remove(n)} className="p-1 rounded-lg hover:bg-red-100 dark:hover:bg-red-500/20 text-slate-400 hover:text-red-500 transition-colors" title="Delete" aria-label={`Delete “${n.title}”`}>
                    <Trash2 className="w-3.5 h-3.5" />
                  </button>
                  {unread && <span className="w-2 h-2 rounded-full bg-blue-600 shrink-0" aria-label="Unread" />}
                </div>
              </motion.li>
            )
          })}
        </ul>
      )}
    </div>
  )
}
