import { expect, it } from 'vitest';
import { notificationDestination as target } from '../../src/shared/utils/notificationDestination';
it.each([
 [{title:'Employee Permissions Changed',description:'Permissions for employee ID 16 have been updated.'}, '/organization/employees?access=16'],
 [{notificationType:'EmployeePermissionsChanged',employeeId:22}, '/organization/employees?access=22'],
 [{title:'New HR User Created'}, '/employee/hr-settings?tab=users'],
 [{title:'Course updated',courseId:8}, '/organization/courses/8/details'],
 [{title:'Batch updated',batchId:9}, '/organization/batches/9/details'],
 [{title:'Student enrolled',studentId:3}, '/organization/students/3'],
 [{title:'Student approval pending'}, '/organization/students?tab=approvals'],
 [{title:'Live Class Scheduled'}, '/organization/live-classes'],
 [{title:'Other system notice'}, '/organization/notifications'],
 [{actionUrl:'/organization/batches?tab=active'}, '/organization/batches?tab=active'],
 [{actionUrl:'https://example.com'}, '/organization/notifications'],
 [{actionUrl:'//example.com'}, '/organization/notifications'],
 [{actionUrl:'/super-admin/dashboard'}, '/organization/notifications'],
])('resolves %j', (item, expected) => expect(target(item,'org-admin')).toBe(expected));
it('keeps other portals in their own notification area', () => {
 expect(target({title:'Employee Permissions Changed'}, 'student')).toBe('/student/notifications');
});

// Chat notifications open the conversation in the recipient's own Chat module.
const chat = { notificationType: 'ChatMessageReceived', referenceType: 'ChatConversation', referenceId: 14 };
it.each([
 ['student', chat, '/student/mentor-chat?conversationId=14'],
 ['mentor', chat, '/mentor/messages?conversationId=14'],
 ['mentor', { ...chat, link: '/mentor/messages?conversationId=14&messageId=91' }, '/mentor/messages?conversationId=14&messageId=91'],
 ['student', { ...chat, messageId: 77 }, '/student/mentor-chat?conversationId=14&messageId=77'],
 // The conversation id, not a stored path, decides where a chat notification goes.
 ['student', { ...chat, link: '/student/somewhere-else?conversationId=999&messageId=5' }, '/student/mentor-chat?conversationId=14&messageId=5'],
 ['student', { referenceType: 'ChatConversation', referenceId: 3 }, '/student/mentor-chat?conversationId=3'],
 ['student', { ...chat, referenceId: 0 }, '/student/notifications'],
 ['student', { ...chat, referenceId: '14 OR 1=1' }, '/student/notifications'],
 // Portals without a Chat module keep their existing behaviour.
 ['org-admin', chat, '/organization/notifications'],
 ['employee', chat, '/employee/notifications'],
 // Non-chat notifications are untouched, even with a numeric reference id.
 ['student', { notificationType: 'LiveClassScheduled', referenceType: 'LiveClass', referenceId: 14 }, '/student/notifications'],
])('chat deep link for %s: %j', (role, item, expected) => expect(target(item, role)).toBe(expected));
