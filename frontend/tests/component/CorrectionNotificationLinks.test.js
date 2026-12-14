import { expect, it } from 'vitest';
import { notificationDestination as target } from '../../src/shared/utils/notificationDestination';
import { notificationCategory } from '../../src/shared/utils/organizationNotifications';

// HRMS Phase 2, step 5: each attendance-correction notification opens its screen in the recipient's own portal.
const note = (notificationType, link) => ({ notificationType, referenceType: 'AttendanceCorrection', referenceId: 7, link });

it.each([
  ['org-admin', note('AttendanceCorrectionRequested', '/organization/attendance?scope=corrections'), '/organization/attendance?scope=corrections'],
  ['employee', note('AttendanceCorrectionRequested', '/employee/hr-attendance?view=corrections'), '/employee/hr-attendance?view=corrections'],
  ['employee', note('AttendanceCorrectionApproved', '/employee/attendance'), '/employee/attendance'],
  ['employee', note('AttendanceCorrectionRejected', '/employee/attendance'), '/employee/attendance'],
  ['mentor', note('AttendanceCorrectionApproved', '/mentor/attendance'), '/mentor/attendance'],
  ['mentor', note('AttendanceCorrectionRejected', '/mentor/attendance'), '/mentor/attendance'],
])('%s opens %j', (role, item, expected) => expect(target(item, role)).toBe(expected));

it('never follows a link into another portal', () => {
  expect(target(note('AttendanceCorrectionRequested', '/employee/hr-attendance?view=corrections'), 'mentor')).toBe('/mentor/notifications');
  expect(target(note('AttendanceCorrectionApproved', '/mentor/attendance'), 'employee')).toBe('/employee/notifications');
  expect(target(note('AttendanceCorrectionRequested', '/organization/attendance?scope=corrections'), 'employee')).toBe('/employee/notifications');
});

it('falls back to the institute attendance page for an old notification without a link', () => {
  expect(target({ notificationType: 'AttendanceCorrectionRequested', title: 'Attendance correction waiting' }, 'org-admin')).toBe('/organization/attendance');
});

it('files every correction notification under Attendance in the institute list', () => {
  for (const type of ['AttendanceCorrectionRequested', 'AttendanceCorrectionApproved', 'AttendanceCorrectionRejected'])
    expect(notificationCategory({ notificationType: type })).toBe('Attendance');
});
