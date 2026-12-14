import { ROUTES } from '@shared/constants/routeConstants';

// Portals whose Chat module is backed by the chat API. Other roles have no
// conversations, so their chat-typed notifications keep the default target.
const CHAT_ROUTES = { student: ROUTES.STUDENT.MENTOR_CHAT, mentor: ROUTES.MENTOR.MESSAGES };
const positiveId = (value) => {
  const id = Number(value);
  return Number.isInteger(id) && id > 0 ? id : null;
};

// The conversation (and, when known, the message) a chat notification refers
// to. The backend stores the conversation id as the notification's reference
// id, so this also resolves notifications created before `link` was sent.
export function chatNotificationTarget(item) {
  if (!item) return null;
  const isChat = item.notificationType === 'ChatMessageReceived' || item.referenceType === 'ChatConversation';
  if (!isChat) return null;
  const conversationId = positiveId(item.conversationId) ?? positiveId(item.referenceId);
  if (!conversationId) return null;
  const linked = typeof item.link === 'string' ? item.link.match(/[?&]messageId=(\d+)(?:&|$)/)?.[1] : null;
  return { conversationId, messageId: positiveId(item.messageId) ?? positiveId(linked) };
}

// Chat route of the given portal with the conversation selected, or null when
// the item is not a chat notification or the portal has no Chat module.
export function chatNotificationPath(item, role) {
  const route = CHAT_ROUTES[role];
  const target = route ? chatNotificationTarget(item) : null;
  if (!target) return null;
  return route + '?conversationId=' + target.conversationId + (target.messageId ? '&messageId=' + target.messageId : '');
}

export function notificationDestination(item, role) {
  const chatPath = chatNotificationPath(item, role);
  if (chatPath) return chatPath;
  const prefix = role === 'org-admin' ? '/organization' : role === 'student' ? '/student' : role === 'mentor' ? '/mentor' : role === 'super-admin' ? '/super-admin' : '/employee';
  // Only follow application paths belonging to this portal. Route guards still
  // enforce access; notification metadata never grants permissions.
  for (const value of [item.actionUrl, item.targetUrl, item.link, item.url, item.path]) {
    if (typeof value !== 'string' || /[\\\s]/.test(value)) continue;
    if (value.startsWith(prefix + '/') || (role === 'org-admin' && /^\/employee\/hr-settings(?:[?#]|$)/.test(value))) return value;
  }
  if (role !== 'org-admin') return prefix + '/notifications';
  const kind = [item.notificationType, item.type, item.relatedModule, item.module, item.category, item.title, item.subject]
    .filter(Boolean).join(' ').replace(/([a-z])([A-Z])/g, '$1 $2').replace(/[_-]/g, ' ').toLowerCase();
  const employeeId = item.employeeId ?? item.employee?.employeeId
    ?? String(item.description ?? item.message ?? item.desc ?? '').match(/employee\s+id\s*[:#]?\s*(\d+)/i)?.[1];
  const encode = value => encodeURIComponent(String(value));
  if (/\bemployee\b/.test(kind) && /\bpermissions?\b/.test(kind)) {
    return employeeId != null ? ROUTES.ORG_ADMIN.EMPLOYEES + '?access=' + encode(employeeId) : ROUTES.ORG_ADMIN.EMPLOYEES;
  }
  if (/\bhr\b/.test(kind) && /\b(user|users|created|permissions?)\b/.test(kind)) return ROUTES.EMPLOYEE.HR_SETTINGS + '?tab=users';
  if (/\b(employee|employees)\b/.test(kind)) return employeeId != null ? ROUTES.ORG_ADMIN.EMPLOYEE_DETAILS.replace(':employeeId', encode(employeeId)) : ROUTES.ORG_ADMIN.EMPLOYEES;
  if (/\b(student|students|enrollment|registration)\b/.test(kind)) {
    if (/\b(approval|pending)\b/.test(kind)) return ROUTES.ORG_ADMIN.STUDENTS + '?tab=approvals';
    return item.studentId != null ? ROUTES.ORG_ADMIN.STUDENT_DETAILS.replace(':studentId', encode(item.studentId)) : ROUTES.ORG_ADMIN.STUDENTS;
  }
  if (/\b(class|classes)\b/.test(kind)) return ROUTES.ORG_ADMIN.LIVE_CLASSES;
  if (/\b(batch|batches)\b/.test(kind)) return item.batchId != null ? ROUTES.ORG_ADMIN.BATCH_DETAILS.replace(':batchId', encode(item.batchId)) : ROUTES.ORG_ADMIN.BATCHES;
  if (/\b(course|courses)\b/.test(kind)) return item.courseId != null ? ROUTES.ORG_ADMIN.COURSE_DETAILS.replace(':courseId', encode(item.courseId)) : ROUTES.ORG_ADMIN.COURSES;
  if (/\b(mentor|mentors|tutor|tutors)\b/.test(kind)) return ROUTES.ORG_ADMIN.TUTORS;
  if (/\battendance\b/.test(kind)) return ROUTES.ORG_ADMIN.ATTENDANCE;
  if (/\bpayroll\b/.test(kind)) return ROUTES.ORG_ADMIN.PAYROLL;
  if (/\b(invoice|invoices)\b/.test(kind)) return ROUTES.ORG_ADMIN.INVOICES;
  return prefix + '/notifications';
}
