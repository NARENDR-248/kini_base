# Course Planning & Class Scheduling — Phase 1 analysis and plan

Status: **analysis only, nothing implemented yet.** Waiting for approval of the plan and the open decisions in §5.

## 1. What already exists (reuse, don't duplicate)

| Need in the brief | Existing piece | Where |
|---|---|---|
| Courses | `Course` (org-owned) | `backend/Models/Course.cs` |
| Modules / topics | `CourseModule` (number, name, description, `EstimatedDurationMinutes`, archived) → `CourseTopic` (number, `IsMandatory`) → `CourseLesson` | `Models/CourseModule.cs`, `CourseTopic.cs`, `CourseLesson.cs` |
| Syllabus editing / versions | `CourseSyllabusController` (`api/v1/organization/courses/{id}/syllabus`, incl. PDF import); `CourseSyllabusVersion` Draft → PendingApproval → Published, batches pinned to a version | `Controllers/CourseSyllabusController.cs`, `ModuleProgressController.cs`, `Models/ModuleProgress/ModuleProgressModels.cs` |
| Batch-level module progress | `BatchModuleCompletion` (Pending / InProgress / Completed, concurrency version), `BatchModuleAssignment` (mentor per module per batch) | same |
| Class schedule | `LiveClass` (course, batch, mentor, date, start/end, meeting link, `ModuleId`, `TopicId`, `ClassType` Regular/Revision, Status Scheduled / Live / Completed / Cancelled) | `Models/LiveClass.cs`, `Services/LiveClassService.cs` |
| Conflict checks | Mentor and batch overlap checks already in `LiveClassService` create + update (lines ~383, ~631); module/topic rules enforced server-side | `Services/LiveClassService.cs` |
| Start / End class | `PUT live-classes/{id}/start` and `/end` (creates student attendance rows; no actual start/end timestamps stored) | `Controllers/LiveClassesController.cs` |
| Class completion + topic coverage | `ClassCompletionReport` + `ClassCompletionReportTopic` (FullyCompleted / PartiallyCompleted / NotConducted). One report per class, 409 on duplicates, mandatory-topic rule before a module can complete | `ModuleProgressModels.cs`, documented in `docs/KINI_MODULE_PROGRESS_REPORT.md` |
| Student attendance | `Attendance` + `AttendanceSession` per live class (Zoom sync), `AttendanceController` | `Models/Attendance.cs` |
| Daily employee check-in/out | `EmployeeAttendance` (date, check-in/out, working hours) | `Models/EmployeeAttendance.cs` |
| Holidays / events | `HrCalendarEvent` (EventType, all-day, org-owned), `CalendarController` month/week/day | `Models/HrCalendarEvent.cs` |
| Progress metrics | `api/v1/progress/me`, `/progress/batches/{id}`, `/progress/organization` | `ModuleProgressController.cs` |
| Permissions | `[HasPermission("LiveClass","Add")]` style module/action checks, plus org scoping via `ManageableAsync` | `Authorization/HasPermissionAttribute.cs` |
| Frontend | Mentor calendar page (`MentorCalendar.jsx` → shared `pages/schedule/SchedulePage.jsx`), `ScheduleLiveClassDialog`, `features/live-classes` (`ScheduleCalendar`, `ScheduleWorkspace`, form modal), `features/module-progress` (`ClassReportDialog`, `BatchCurriculumProgress`, `MentorTeachingProgress`). Libraries: `date-fns`, `@dnd-kit/core`. **No calendar library**; the existing calendar is custom. |

So the syllabus → batch → class → completion-report → progress chain already works. The new module is mostly **availability, a planning dashboard, richer sessions (actual times, multiple topics, mode), and verified teaching hours**.

## 2. Gaps to build

1. **Mentor availability** (new): weekly recurring slots (multiple per day, breaks) + date exceptions / temporary leave. New tables `MentorAvailabilitySlots`, `MentorAvailabilityExceptions` (org-owned, mentor-scoped).
2. **Planned class count per module**: add `PlannedClassCount` to `CourseModule` (nullable; estimated duration already exists).
3. **Session details on `LiveClass`** (extend, not replace): `ActualStartUtc`, `ActualEndUtc`, `ClassMode` (Online/Offline/Hybrid), `Classroom`, `RecurrenceGroupId`, `RowVersion` (concurrency), and a `LiveClassTopics` join table for multiple topics (keep `TopicId` as the primary topic for compatibility). Status adds `Draft`, `PartiallyCompleted` and `Missed`. `Live` stays the stored value for "In progress" so existing screens keep working.
4. **Reschedule history**: `LiveClassScheduleChanges` (old/new date+time, who, when, reason).
5. **Scheduling validation additions**: inside mentor availability, not on an exception/leave day, not on an institute holiday (`HrCalendarEvent` with a holiday type), classroom not double-booked, plus a DB-level guard against two concurrent requests booking the same mentor slot (serializable transaction or unique filtered index on mentor+start).
6. **Verified teaching hours**: `MentorWorkLogs` written once per class at End Class (unique per `LiveClassId`, idempotent), duration from server timestamps, `VerificationStatus` Pending / Verified / Flagged / Rejected. Auto-flag short classes (configurable minimum) and missed check-outs (background job).
7. **Corrections + audit**: `AttendanceCorrectionRequests` (mentor requests, admin/HR approves), changes audited to the existing audit log pattern.
8. **Institute policy settings**: minimum class duration, allowed early start, auto-verify vs. manual verify. Device registration and geofence as **off-by-default** flags in a later phase.
9. **Planning dashboard UI**: one page with the 4 tabs and the 3-column layout, used in the mentor portal (own data) and the institute portal (all mentors, filters).
10. **Pre-existing bug blocking attendance**: `PUT /api/Attendance` returns 400 because it binds the EF entity directly (documented in the module-progress report). Mentors can't record student attendance until this is fixed, so it's in Phase 5.

## 3. Proposed phases (each ends with tests + a checkpoint before the next)

| Phase | Scope | Backend | Frontend |
|---|---|---|---|
| **A** | Dashboard + syllabus + availability | Migration: availability tables, `PlannedClassCount`. Availability API (get/put weekly, exceptions, conflict warning against scheduled classes). Plan-summary API (computed from real data) | New page `/mentor/course-planning` with the 4 tabs and 3-column layout; syllabus panel (modules/topics CRUD, reorder, expand) reusing the syllabus API; availability panel; plan summary |
| **B** | Smart scheduling | Extend `LiveClass` (mode, classroom, topics join, recurrence, row version, history). Availability + holiday + classroom checks and the concurrency guard in `LiveClassService` | Day/week/month calendar with availability shading, holidays and module colours; click-to-schedule modal; drag to reschedule (`@dnd-kit/core`) |
| **C** | Class check-in/out + teaching hours | Actual start/end on server clock, one active session per mentor, End Class completion modal that writes the existing `ClassCompletionReport` + a `MentorWorkLog` in one transaction; flags; fix the attendance-save bug | Before / during / end-class views with live timer, attendance and topics |
| **D** | Institute admin + reports + students | Workload report, flagged-session review, corrections approval, filters + export | Institute view of the same page; student upcoming classes and progress use the existing progress API |

## 4. Rules carried over from the brief (and already true in the codebase)

- Scheduling never marks progress; only completion reports do (already enforced).
- Course completion % = completed modules ÷ modules in the batch's syllabus version (existing formula). Scheduling % and remaining unscheduled classes are computed separately from `PlannedClassCount`.
- Availability is never attendance or working time; free time between classes is not counted.
- Flagged / pending work logs are never counted as verified hours.
- All new tables carry `OrganizationId`; every query is org-scoped server-side.

## 5. Decisions needed before Phase A

1. **Reference screenshot**: the brief refers to an attached reference image, but none arrived. Please attach it so Phase A's layout can match it.
2. **Branch scoping**: `Branch` exists, but `Batch`, `LiveClass` and `Mentor` have no `BranchId` today. Options: (a) organization-level scoping only for now (recommended; no data change), or (b) add a nullable `BranchId` to `Batch` that classes inherit.
3. **Where the page lives**: recommended as a new `/mentor/course-planning` route plus an institute-admin route reusing the same page. The existing `/mentor/calendar` stays as it is.
4. **Rollout**: recommended Phase A first, checkpoint, then B, C and D. Each phase includes an EF migration that only adds columns and tables; no data is deleted.
