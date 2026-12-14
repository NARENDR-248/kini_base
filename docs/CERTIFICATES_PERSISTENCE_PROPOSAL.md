# Certificates — persistence proposal (not implemented)

Status: proposal only. Nothing below exists yet. The Certificates page (`frontend/src/hooks/useCertificates.js`)
still runs on hardcoded demo records (`people`, `approved`, `issued`, `revoked` arrays) held in React state, so
issuing or revoking a certificate is lost on reload and nothing can be verified. The only persistent certificate
data today is the organization's authorized signatory (`Organizations.CertificateSignatory*`, added in
migration `20261205062615_AddCertificateSignatory`).

## 1. Goals

- One certificate record per student + course (+ batch) per organization, stored in the database.
- Lifecycle: Pending review → Approved → Issued → Revoked (revoked keeps the row, never deletes).
- Unique, unguessable certificate number per organization, and a public verification code.
- The signatory name/title/signature printed at issue time is frozen on the certificate, so later signatory
  changes never alter already-issued certificates.
- Every issue, revoke, download and verification is recorded (who, when, from where).
- Strict tenant isolation: organization always comes from `ITenantContext`, never from the request.

## 2. Tables

### `Certificates`
| Column | Type | Notes |
|---|---|---|
| CertificateId | int PK | |
| OrganizationId | int FK → Organizations | from the token only; every query filters on it |
| StudentId | int FK → Students | |
| CourseId | int FK → Courses | |
| BatchId | int? FK → Batches | null for self-paced |
| EnrollmentId | int? FK → StudentEnrollments | links to the exact enrollment |
| CertificateNumber | varchar(40) | e.g. `KINI-2026-000123`; **unique (OrganizationId, CertificateNumber)** |
| VerificationCode | char(32) | random (crypto RNG), **unique globally**, used by the public verify page |
| Status | varchar(20) | `PendingReview`, `Approved`, `Issued`, `Revoked` |
| CompletionPercent | decimal(5,2) | snapshot at approval |
| AttendancePercent | decimal(5,2)? | snapshot at approval |
| AssessmentScore | decimal(5,2)? | snapshot at approval |
| ApprovedAt / ApprovedByUserId | datetime? / int? | |
| IssuedAt / IssuedByUserId | datetime? / int? | |
| RevokedAt / RevokedByUserId / RevokeReason | datetime? / int? / varchar(500) | |
| StudentNameSnapshot, CourseNameSnapshot, OrganizationNameSnapshot | varchar | frozen at issue |
| SignatoryNameSnapshot, SignatoryTitleSnapshot | varchar(120)? | frozen at issue |
| SignatureSnapshotPath | varchar(300)? | copy of the signature under `App_Data/certificatesignatures/{orgId}/issued/…` (private storage, same `IPrivateFileStorage`) |
| CreatedAt / UpdatedAt | datetime | |

Unique index **(OrganizationId, StudentId, CourseId, BatchId)** prevents duplicate certificates for the same
enrollment. A reissue after revoke creates a new row and new number; the revoked row stays for history.

### `CertificateEvents` (append-only audit and download history)
| Column | Type | Notes |
|---|---|---|
| CertificateEventId | bigint PK | |
| OrganizationId | int | |
| CertificateId | int FK | |
| Action | varchar(40) | `Approved`, `Issued`, `Revoked`, `Downloaded`, `Verified`, `ReviewRejected` |
| ActorType | varchar(20) | `OrgAdmin`, `Student`, `Public` |
| ActorId | int? | |
| Details | varchar(500)? | no personal data beyond what is needed |
| IpAddress | varchar(45)? | |
| CreatedAt | datetime | index (OrganizationId, CertificateId, CreatedAt) |

This follows the `PlatformAuditLog` shape already used by Super Admin (append-only, stable action codes, no secrets).

Certificate numbers come from a per-organization counter row (`CertificateNumberSequences(OrganizationId PK,
NextValue)`) updated inside the issuing transaction, so numbers never collide under concurrent issue.

## 3. API (reusing the existing `api/v1/organization/...` convention)

Organization admin (`Roles = OrganizationAdmin, Organization`, tenant from token):
- `GET  api/v1/organization/certificates?status=&search=&page=&limit=` — list + counts (eligible, pending, issued this month, revoked)
- `GET  api/v1/organization/certificates/{id}`
- `POST api/v1/organization/certificates/{id}/approve` / `.../reject`
- `POST api/v1/organization/certificates/{id}/issue`
- `POST api/v1/organization/certificates/issue-eligible` — server decides what is eligible; returns issued ids
- `POST api/v1/organization/certificates/{id}/revoke` `{ reason }`
- `GET  api/v1/organization/certificates/{id}/pdf` — server-rendered PDF, logs `Downloaded`
- `GET  api/v1/organization/certificates/{id}/events`

Student (own certificates only, student id from token):
- `GET api/v1/student/certificates`, `GET api/v1/student/certificates/{id}/pdf`

Public (anonymous, rate limited):
- `GET api/v1/certificates/verify/{verificationCode}` — returns only name, course, organization, issue date and
  status (Valid / Revoked); logs `Verified`.

The existing `api/v1/organization/certificate-signatory` endpoints stay as they are; issue reads from them.
No other certificate endpoints exist today, so none of these duplicate an existing API.

## 4. Eligibility (replaces the demo `isReadyToIssue`)

Computed server-side from existing data: active `StudentEnrollments`, `BatchModuleCompletion` progress,
`Attendance` percentage and `StudentAssessments` scores, against per-organization thresholds (initially fixed
defaults; can later move to organization settings). A nightly or on-demand job creates `PendingReview` rows
for enrollments that reach completion, so the list never has to be hardcoded.

## 5. PDF generation

Move PDF rendering to the server (so the frozen snapshot, number and verification QR/URL are authoritative and
the client cannot alter them). Until then the current client-side jsPDF layout can be fed from the API record.

## 6. Migration plan

1. Migration `AddCertificates`: create `Certificates`, `CertificateEvents`, `CertificateNumberSequences` with
   the indexes above. Additive only; no existing table changes. Review generated SQL, back up the DB, apply
   locally via reviewed SQL (not `dotnet ef database update`, which targets the remote DB from `appsettings.json`).
2. No data migration: the demo records are not real and must **not** be imported.
3. Backend: `CertificateService` + `OrganizationCertificatesController`, `StudentCertificatesController`,
   `CertificateVerificationController`; xunit tests for tenant isolation, number uniqueness under concurrency,
   issue/revoke rules, snapshot freezing and the public verify response.
4. Frontend: replace the demo arrays in `useCertificates.js` with a `certificateService` (same pattern as
   `certificateSignatoryService.js`); keep the current page, menu and preview components.
5. Remove the demo arrays only after the API-backed page is verified in the browser.

## 7. Open decisions for the product owner

- Eligibility thresholds (completion %, attendance %, minimum score) and whether manual review is always required.
- Certificate number format.
- Whether students can download their own certificate or only the organization can.
- Whether a public verification page should be added to the organization's public website.
