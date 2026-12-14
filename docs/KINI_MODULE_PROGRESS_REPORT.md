# Kini – Module-Based Course Completion & Progress Tracking

**Status:** implemented and tested locally (backend on 5149, frontend on 5181, DB `talentspheredb9`).
- Nothing has been committed or deployed.
- The migration has been applied to the local DB only.

**Contents**
1. Architecture audit
2. Implementation plan and design decisions
3. Migration details
4. API documentation
5. Backend implementation
6. Frontend implementation
7. Automated test results
8. Manual testing checklist (and E2E evidence)
9. Security validation report
10. Modified files
11. Known limitations and findings

---

## 1. Architecture audit (before this work)

| Area | What existed | Gap found |
|---|---|---|
| Syllabus | `CourseModule` → `CourseTopic` → `CourseLesson`, scoped to the org | No duration, mandatory flag, status or version. |
| Syllabus save | `CreateOrReplaceAsync` cleared and recreated every module | **Destructive.** Module ids changed on every save. Once a live class referenced a module, the save failed (`Restrict` FK). |
| Syllabus API | `…/courses/{courseId}/syllabus` | Only `[Authorize]`, no permission check. |
| `BatchModuleCompletion` | Table existed | **Never written**, so the "block completed modules" check never fired. |
| Live classes | `ModuleId` and a string status | No topic, no class type, no completion report. |
| Live-class security | `[HasPermission("LiveClass", …)]` | **Cross-tenant.** `{id}` routes bypassed `TenantRouteFilter`, and the service never checked the organization, so a mentor could cancel or delete another org's class by id. |
| Mentor assignment | `Batch.MentorId` only | No per-module mentor. |
| Student progress page | `StudentProgress.jsx` | **Mock data:** localStorage percentages, `recordingDone ? 13 : 0`, and a hardcoded "DevOps / Praveen Sai" course. |
| Dashboards | Mentor, org and student | No module-progress source. |

## 2. Implementation plan and design decisions

- **Extend, don't duplicate.**
  - The existing tables were kept: `CourseModule`, `CourseTopic`, `LiveClass`, `Attendance`, `BatchModuleCompletion`.
  - The existing endpoints were extended. Live-class scheduling still uses `POST/PUT api/v1/live-classes`.
- **Stable ids.**
  - Syllabus save is now an upsert by id.
  - A removed module or topic that anything references is **archived**; an unreferenced one is deleted.
- **Progress is always derived on the server.**
  - `ModuleProgressService` computes every percentage from DB records.
  - No request carries a percentage, role, organization id or mentor id.
- **Versions.** A batch is measured against its *effective* syllabus version: its pinned `Batch.SyllabusVersionId`, or else the course's latest Published version. The batch is pinned automatically on its first report or when it is closed.
- **Equal module weights.** `Math.Round(completed × 100 / total, 1)`. A total of 0 returns 0 with `hasModules = false`; the UI shows "—", never a misleading 0%.

### Business rules as implemented

**Scheduling**
- *Regular class:* only modules that are not yet Completed for the batch. For a mentor, only modules assigned to them (`BatchModuleAssignment`, falling back to `Batch.MentorId`).
- *Revision class:* only modules that are InProgress or Completed.
- The topic, if given, must belong to the module.
- The rules are enforced in `LiveClassService` create and update, not just in the dropdown.
- Scheduling, rescheduling, cancelling and deleting never change progress.

**Completion report**
- One report per class (unique index). A duplicate or concurrent submission returns **409**, and nothing changes.
- Allowed only after the class's start time and not for a Cancelled class (`CLASS_NOT_REPORTABLE`).
- Once a report exists, the class can't be edited, cancelled or deleted (`CLASS_REPORTED`).
- `NotConducted` records no topics and has no effect.
- `PartiallyCompleted` sets the module to InProgress.
- `FullyCompleted` needs every mandatory topic covered cumulatively by Regular reports. Otherwise it returns **400 `MANDATORY_TOPICS_MISSING`**, listing the missing topics, and nothing is saved.
- Revision reports never change module status, curriculum progress or mentor progress.

**Progress**
- *Curriculum:* Completed modules ÷ modules in the batch's effective version.
- *Mentor:* Completed ÷ modules currently assigned to the mentor, across their batches. After a reassignment, credit follows the module.
- *Student:* modules the student completed ÷ modules in the version. A student completes a module only when:
  - the batch module is Completed, **and**
  - for every mandatory topic, the student was **Present or Late** in a held class (Regular or Revision) whose report covered that topic.
  - Excused and LeftEarly do not count. A module with no mandatory topics needs attendance at one held class.
- So **student progress never rises just because the mentor completed a module.**

**Closing a batch**
- Org admin only.
- Allowed when the curriculum is at 100%, or as a forced close with a reason of at least 10 characters, which is audited.
- Student pass status is not required.

## 3. Migration details

**`20261206080547_AddModuleProgressTracking`** is additive only: no drops and no column type changes.

| Change | Notes |
|---|---|
| `CourseModules` + `EstimatedDurationMinutes int NULL`, `IsArchived bool` | |
| `CourseTopics` + `IsMandatory bool DEFAULT 1`, `IsArchived bool` | Existing topics become mandatory. |
| `Batches` + `SyllabusVersionId int NULL` | FK → version, `Restrict`. |
| `LiveClasses` + `TopicId int NULL`, `ClassType varchar(20) DEFAULT 'Regular'` | FK `TopicId` → `CourseTopics`, `Restrict`. |
| `BatchModuleCompletions` + `Status varchar DEFAULT 'Pending'`, `SyllabusVersionId`, `ConcurrencyVersion` | `ConcurrencyVersion` is the EF concurrency token. `IsCompleted` is kept in sync for existing readers. |
| New `CourseSyllabusVersions` | Unique (CourseId, VersionNumber). Status Draft / PendingApproval / Published / Superseded. |
| New `CourseSyllabusVersionModules` | Unique (SyllabusVersionId, ModuleId). |
| New `BatchModuleAssignments` | Unique (BatchId, ModuleId). |
| New `ClassCompletionReports` | **Unique LiveClassId.** |
| New `ClassCompletionReportTopics` | Unique (ReportId, TopicId). |
| New `StudentModuleProgress` | Unique (StudentId, BatchId, ModuleId). Snapshot for reporting and audit. |
| New `ModuleProgressAuditLogs` | JSON `Details`. |

**Backfill** (insert and update only, no deletes):
- Every course with modules gets version 1 = Published.
- The version's modules are listed in `ModuleNumber` order.
- Unpinned batches are pointed at version 1.
- `BatchModuleCompletions.Status` is derived from `IsCompleted`.

**Applied** to local `talentspheredb9` only, with your approval. It was not applied to the remote DB.

**Rollback:** `Down()` reverses every change. It has not been run.

## 4. API documentation

**Errors** come back as `{ success:false, code, message, details }` with 400 / 403 / 404 / 409.

**Access**
- Every route takes the organization and actor from the JWT.
- An id from another organization returns **404**.
- A same-org user without the right returns **403**.
- SuperAdmin gets 403 on these routes.

### Live classes (existing controller, extended)

| Route | Permission | Notes |
|---|---|---|
| POST, PUT `api/v1/live-classes[/{id}]` | LiveClass Add / Edit | Body adds `classType` (`Regular`/`Revision`) and an optional `topicId`. Validated server-side. |
| GET `api/v1/live-classes/module-options?batchId=&classType=` | LiveClass Add | `{ modules:[{ moduleId, sequenceNumber, moduleName, status, assignedMentorName, topics:[{ topicId, topicNumber, topicName, isMandatory, isCovered }] }], emptyReason }` |
| GET `api/v1/live-classes/{liveClassId}/completion-report` | LiveClass View | `{ canSubmit, cannotSubmitReason, classType, moduleStatus, topics, attendance, report }` |
| POST `api/v1/live-classes/{liveClassId}/completion-report` | LiveClass Edit | Body `{ status, topicIds, remarks }`. Codes: `MANDATORY_TOPICS_MISSING`, `TOPICS_REQUIRED`, `TOPICS_NOT_ALLOWED`, `CLASS_NOT_REPORTABLE`, `REPORT_ALREADY_SUBMITTED` (409), `CONCURRENT_UPDATE` (409). |

### Progress

| Route | Permission | Returns |
|---|---|---|
| GET `api/v1/progress/me` | Dashboard View | Student: `StudentProgressDto` (studentProgress, curriculumProgress, modules with myStatus/missingTopics, upcomingClasses). Mentor: `MentorProgressDto` (mentorProgress, counts, batches, upcomingClasses, pendingReports). |
| GET `api/v1/progress/batches/{batchId}` | Batches View | `BatchProgressDto`: curriculum, modules, per-student and per-mentor progress, averages. Mentors only for their batches. |
| GET `api/v1/progress/organization?courseId=` | Batches View | `OrganizationProgressDto`: averages, course → batch summaries, mentors. |

### Syllabus versions and batch administration

| Route | Permission |
|---|---|
| GET `api/v1/organization/courses/{courseId}/syllabus/versions` | Courses View |
| POST `…/syllabus/versions` (create a draft from the current syllabus; `OPEN_DRAFT_EXISTS`) | Courses Edit |
| PUT `…/syllabus/versions/{versionId}` `{ moduleIds, notes }` (draft only) | Courses Edit |
| POST `…/versions/{versionId}/submit` | Courses Edit |
| POST `…/versions/{versionId}/approve` (supersedes the previous Published version) | Courses Edit **+ org admin** |
| POST `…/courses/{courseId}/syllabus` (existing; now an upsert accepting `moduleId`, `topicId`, `lessonId`, `estimatedDurationMinutes`, `isMandatory`) | Courses Edit (was `[Authorize]` only) |
| PUT `api/v1/organization/batches/{batchId}/syllabus-version` `{ syllabusVersionId }` (Published only) | Batches Edit + org admin |
| PUT `…/batches/{batchId}/modules/{moduleId}/mentor` `{ mentorId }` | Batches Edit + org admin |
| POST `…/batches/{batchId}/close` `{ force, reason }` | Batches Edit + org admin |

## 5. Backend implementation

- **`Services/ModuleProgress/ModuleProgressService.cs`**: the central progress service.
  - Schedule validation, module options, report context and submission, student / mentor / batch / org progress, mentor assignment, batch close, student snapshots.
  - Report submit runs in one transaction via the execution strategy, in this order: completion row (concurrency token), report, topics, audit, student snapshots.
- **`Services/ModuleProgress/SyllabusVersionService.cs`**: draft → submit → approve. Admin-only approval and batch pinning. `EnsureInitialVersionAsync` makes the first save version 1: Published when an org admin saves it, PendingApproval otherwise.
- **`Services/ModuleProgress/ModuleProgressAccess.cs`**:
  - `ProgressActorResolver` derives the role, org, student and mentor from the token.
  - `ModuleProgressException`.
  - `ProgressTime.AsUtc`, which marks timestamps as UTC so the browser shows the correct local time.
- **`ModuleProgressExceptionFilter`**: turns `ModuleProgressException` into the error envelope.
- **`LiveClassService`**:
  - Every method takes the caller.
  - Lists are scoped: org; a student sees their batch; a mentor sees their classes, batches and modules.
  - Writes return 404 for another org and 403 for a same-org mentor who doesn't teach the class.
  - Scheduling rules are applied; reported classes are locked.
- **`CourseSyllabusRepository`**: non-destructive upsert and archive. Readers skip archived rows (`StudentSyllabusRepository`, `MentorDashboardRepository`).

## 6. Frontend implementation

| Screen | Change |
|---|---|
| Mentor scheduler (`MentorCalendar` + `ScheduleLiveClassDialog`), org form (`LiveClasses` + `LiveClassFormModal`), mentor create/edit (`MentorLiveClasses`) | Course → Batch → **Class type** → **Module** → **Topic**. Modules come from `module-options` for the batch and type. The server's `emptyReason` is shown. Batch, type and module changes reset the dependent fields. `classType` and `topicId` are sent. |
| `ClassReportDialog` (new) | Status radios, covered-topic checkboxes (mandatory / optional / "covered earlier"), a warning for missing mandatory topics, remarks (2000 characters), attendance summary, and the server's error. Read-only once submitted. Opened from `MentorLiveClasses` (table, live and completed cards, row menu) and the mentor dashboard. |
| Student **My Progress** (`StudentProgress.jsx`) | Rewritten on `GET /progress/me`. My progress vs. batch curriculum, per-module status, missed topics, upcoming classes. Loading, error with retry, not-in-a-batch and no-modules states. All mock and localStorage data removed. |
| Mentor dashboard | New **Module delivery** panel (`MentorTeachingProgress`): my %, completed / in-progress / not-started, per-batch bars, pending reports with a Report button. Hidden for demo sessions. |
| Org batch details | New **Curriculum Progress** tab (`BatchCurriculumProgress`): KPIs, module table with mentor reassignment, student and mentor progress bars, syllabus version selector, Close batch dialog (reason required for an early close). Admin-only controls are hidden from other staff. |
| Org dashboard | **Curriculum Progress** card (`CurriculumProgressCard`): org averages and the active batches with the least curriculum delivered. Hidden on 403. |
| `SyllabusBuilder` | Module duration (minutes) and a per-topic Mandatory checkbox. Saves now send `moduleId`/`topicId`/`lessonId`, so reordering keeps records. A **Syllabus versions** panel (`SyllabusVersionsPanel`): new draft, reorder and choose modules, submit, Approve (org admin). |

## 7. Automated test results

**Backend** (`dotnet test`): **647 / 647 passed.** Of these, 37 are in `ModuleProgressTests.cs`:
- normal, partial and multi-class completion;
- `MANDATORY_TOPICS_MISSING` with nothing saved; topic-less modules;
- completed-module exclusion vs. revision; schedule validation; the module mentor on scheduling;
- revision not counting; cancel and reschedule having no effect;
- no report before the start time; reported classes locked; `NotConducted`;
- duplicate report → 409; **concurrent reports → exactly one wins**; the concurrency token;
- independent batches; mentor reassignment; cross-org mentor rejected;
- absent students not credited; mentor completion alone not crediting students; Excused and LeftEarly not counting;
- the mentor's upcoming classes and pending reports;
- attendance counting active students only; UTC timestamps;
- mentors limited to their own classes; students limited to their own progress; **org isolation**; scoped live-class lists; the actor resolver;
- zero modules; 100% and batch close; early close needing a reason; the org overview;
- the version workflow; the non-destructive syllabus save; version 1 creation.

**Frontend** (`vitest run`): **1479 passed, 55 failed, 3 skipped (1537).**
- The phase-9 baseline before this work was **58 failed**.
- All 55 current failures are pre-existing, in unrelated modules (HR, enrollment, course codes, login and others). None is new.
- One notifications test failed once under full-suite load and passed when run on its own.
- New or updated tests for this feature, all passing:
  - `ModuleProgressScreens.test.jsx` (13): student page, mentor panel, report dialog, org batch panel, versions panel;
  - `MentorScheduleModuleCompletion.test.jsx` (rewritten);
  - updated scheduling tests: `LiveClassCreateRequest`, `LiveClassSyllabusModule`, `MentorScheduleAssignmentFilter`, `MentorScheduleLiveClassDialog`, `MentorScheduleClassOptions`;
  - `OrganizationSyllabusImport` (new payload fields and the versions panel);
  - `InstituteAdminDashboardApprovals` (mocks the new card's API).

## 8. Manual testing checklist and E2E evidence

**Run in the browser on 5149/5181, signed in as mentor MAHESH MAHI, batch "React.js 1" (version 1, 5 modules), on 2026-12-06:**

- [x] **Scheduler.** Course → batch loads the 5 modules from the server. Revision shows "No module has been started yet, so there is nothing to revise."
- [x] **Scheduled a Regular class** on module 1, topic 1 (LiveClass 2). The DB row stores `TopicId=1`, `ClassType=Regular`. **No progress rows were written.**
- [x] **Reported Fully completed with only topic 1.** Rejected: "The module cannot be marked fully completed: 1 mandatory topic(s) have not been covered yet (Environment Setup and JSX)".
- [x] **Reported Partially completed, topic 1.**
  - Report 1 saved; module 1 → InProgress (`ConcurrencyVersion` 1); batch pinned to version 1.
  - The dialog becomes read-only.
- [x] **The scheduler lists module 1 as "(in progress)".** Scheduled LiveClass 3 on topic 2.
  - The report dialog shows topic 1 as "covered earlier".
  - Reported Fully completed → module 1 **Completed** (`ConcurrencyVersion` 2).
- [x] **Students** 9, 12 and 13 stay **Pending** for module 1: none had recorded attendance. The deleted student has no snapshot.
- [x] **The scheduler now offers modules 2–5 for Regular and only "Module 1 (completed)" for Revision.**
- [x] **The mentor dashboard "Module delivery" panel** shows 20% (1/5), 0 in progress, 4 not started; React.js 1 at 1/5; Python 1 shows "—" because it has no approved syllabus; 0 pending reports.

**Fixed during the walkthrough:**
- The report time was shown in UTC as if it were local. Fixed with `ProgressTime.AsUtc`; the dialog now shows 2:29 PM local.
- The attendance summary counted a deleted student. It now counts the batch's active students only.
- The "Module: Pending" chip didn't refresh after submitting. Fixed.
- The mobile live-class card had no Report button. Added.

**Still to check by hand** (needs a student or org-admin sign-in in the browser pane, which I don't enter):
- [ ] **Student → My Progress** for student 9, 12 or 13: shows 0% mine vs. 20% curriculum, module 1 "Batch: Completed", missed topics.
- [ ] **Org admin → Batches → React.js 1 → Curriculum Progress:**
  - 20%, module table, reassign the mentor for module 2;
  - Close batch: the reason is required for an early close. Cancel without closing.
- [ ] **Org admin dashboard → Curriculum Progress** card lists React.js 1 at 1/5.
- [ ] **Org admin → Courses → React.js → Syllabus:**
  - versions panel shows v1 Approved;
  - "New draft from current syllabus" → Edit modules → Submit → Approve → v2 Approved, v1 Superseded, batch stays on v1.
- [ ] **Org admin → Live Classes:** create a class (Class type, Module after Batch, Topic).
- [ ] Desktop width (≥1280px) and dark-mode look of the new panels.

**Local test data created by the walkthrough** (left in place; tell me if you want it removed):
- LiveClasses 2 and 3 (both marked Live);
- ClassCompletionReports 1 and 2;
- the module 1 completion for batch 3;
- the version pin on batch 3;
- 15 `StudentModuleProgress` rows;
- audit rows.

## 9. Security validation report

| Check | Result | Evidence |
|---|---|---|
| Org isolation on every progress, report, version and assignment route | ✅ another org's id → 404 | `Organizations_never_see_or_change_each_others_data` |
| **Live-class cross-tenant fix** (update, delete, cancel, start, end by id) | ✅ 404 for another org; 403 for a same-org mentor who doesn't teach the class | `Live_class_lists_are_scoped…`, `Mentors_only_report_and_read_classes_they_teach` |
| Mentors limited to assigned batches and modules (schedule, report, read) | ✅ | `Live_class_service_uses_the_module_mentor…`, `Mentors_only…` |
| Students limited to their own progress | ✅ | `Students_only_see_their_own_progress` |
| Role, org, student and mentor ids from the JWT only | ✅ the resolver ignores request data | `Progress_actor_resolver_derives_role_and_organization_from_the_token` |
| No percentage accepted from the client | ✅ DTOs have no percentage or status-of-progress fields | `SubmitClassReportDto` = status, topicIds, remarks |
| Admin-only actions (approve, pin version, reassign mentor, close) | ✅ staff and mentors → 403; the UI hides them too | `Mentor_assignment_rejects…`, `Syllabus_versions_follow…` |
| Syllabus save permission | ✅ `[HasPermission("Courses","Edit")]`, students blocked (was `[Authorize]` only) | `CourseSyllabusController` |
| Duplicate and concurrent writes | ✅ unique index + concurrency token → 409, no partial state | `A_second_report…`, `Concurrent_reports…` |
| Audit trail | ✅ reports, status changes, version actions, reassignments, closes | `ModuleProgressAuditLogs` |
| SuperAdmin on org progress routes | ✅ 403 | resolver |

## 10. Modified files

**Backend (new)**
- `Controllers/ModuleProgressController.cs`
- `DTOs/ModuleProgress/ModuleProgressDtos.cs`
- `Models/ModuleProgress/ModuleProgressModels.cs`
- `Services/ModuleProgress/ModuleProgressAccess.cs`
- `Services/ModuleProgress/ModuleProgressService.cs`
- `Services/ModuleProgress/SyllabusVersionService.cs`
- `Services/ModuleProgress/ModuleProgressExceptionFilter.cs`
- `Migrations/20261206080547_AddModuleProgressTracking.cs` (+ `.Designer.cs`)
- `backend.Tests/ModuleProgressTests.cs`

**Backend (modified)**
- `Controllers/LiveClassesController.cs`
- `Controllers/CourseSyllabusController.cs`
- `Data/ApplicationDbContext.cs`
- `Migrations/ApplicationDbContextModelSnapshot.cs`
- Models: `Batch.cs`, `BatchModuleCompletion.cs`, `CourseModule.cs`, `CourseTopic.cs`, `LiveClass.cs`
- DTOs: `CourseSyllabus/CourseSyllabusDto.cs`, `CourseSyllabus/CreateCourseSyllabusDto.cs`, `LiveClass/CreateLiveClassDto.cs`, `LiveClass/LiveClassResponseDto.cs`
- Repositories: `CourseSyllabusRepository.cs`, `StudentSyllabusRepository.cs`, `MentorDashboardRepository.cs`
- Services: `ILiveClassService.cs`, `LiveClassService.cs`
- `Program.cs`

**Frontend (new)**
- `features/module-progress/services/moduleProgressApi.js`
- `features/module-progress/hooks/useScheduleModuleOptions.js`
- Components in `features/module-progress/components/`: `ClassReportDialog.jsx`, `ProgressBar.jsx`, `MentorTeachingProgress.jsx`, `BatchCurriculumProgress.jsx`, `SyllabusVersionsPanel.jsx`
- `features/organization/components/dashboard/CurriculumProgressCard.jsx`
- `tests/component/ModuleProgressScreens.test.jsx`

**Frontend (modified)**
- `api/endpoints.js`
- Live classes: `features/live-classes/api/liveClassApi.js`, `components/LiveClassFormModal.jsx`, `hooks/useLiveClasses.js`, `pages/LiveClasses.jsx`
- Mentor: `features/mentor/components/ScheduleLiveClassDialog.jsx`, `pages/MentorCalendar.jsx`, `pages/MentorLiveClasses.jsx`
- `features/organization/pages/InstituteAdminDashboard.jsx`
- `features/student/pages/StudentProgress.jsx`
- `pages/batches/BatchDetail.jsx`
- `pages/courses/SyllabusBuilder.jsx`
- `pages/dashboard/MentorDashboard.jsx`
- Tests: `InstituteAdminDashboardApprovals`, `LiveClassCreateRequest`, `LiveClassSyllabusModule`, `MentorScheduleAssignmentFilter`, `MentorScheduleClassOptions`, `MentorScheduleLiveClassDialog`, `MentorScheduleModuleCompletion`, `OrganizationSyllabusImport`

**Docs**
- `docs/KINI_MODULE_PROGRESS_REPORT.md`

## 11. Known limitations and findings

**Limitations of this phase**
- Assessments have no `ModuleId`, so assessment requirements are not part of module completion. Topic coverage and attendance are.
- Module weights are equal (as specified).
- A version waiting for approval can be approved but not sent back to draft; there is no "reject" action yet.
- `useStudentProgressAccess`, the gate that unlocks some student features at a progress threshold, still reads the old localStorage percentages. It was left unchanged because it is a separate feature.
- The mentor dashboard still has its older "Teaching progress" placeholder card next to the new "Module delivery" panel. It was left as is to avoid redesigning that screen.
- The frontend-only HR "syllabus assignments" demo is untouched.

**Pre-existing bugs found (not caused by this work and not fixed, because they are in other modules)**
1. **Saving attendance fails.**
   - `PUT /api/Attendance` returns **400**: "The Student field is required. The LiveClass field is required."
   - Cause: `AttendanceController` binds the EF `Attendance` entity directly, so model validation requires its navigation properties. The file is unchanged from the baseline commit.
   - Effect: mentors can't mark attendance from the class card, so students can't be credited from the UI until this is fixed. The backend progress logic itself is tested.
2. **Attendance rows include removed students.** Starting a class creates attendance rows for deleted students too, and the attendance dialog lists them. Progress and the report summary now ignore them.
3. `NotificationDropdown.test.jsx` has a timing-sensitive test that can fail under full-suite load.
