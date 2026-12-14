import { Blob as NativeBlob } from 'node:buffer'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { act, cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import apiClient from '@shared/services/apiClient'
import { courseMaterialService } from '@shared/services/courseMaterialService'
import { employeesOnLeaveToday, isLeaveActiveToday, leaveEmployeeRecordId, localDateKey } from '@features/hr/utils/activeLeave'
import CertificateActionsMenu from '@/pages/certificates/CertificateActionsMenu'
import { certificateMenuItems } from '@/pages/certificates/certificateActions'
import CertificatePreview from '@/pages/certificates/CertificatePreview'

vi.mock('@shared/services/apiClient', () => ({ default: { get: vi.fn(), put: vi.fn(), post: vi.fn(), delete: vi.fn(), defaults: { baseURL: 'https://api.example.test/api' } } }))
const signatoryApi = vi.hoisted(() => ({ loadCertificateSignatory: vi.fn() }))
vi.mock('@shared/services/certificateSignatoryService', () => ({ ...signatoryApi, certificateSignatoryService: {} }))

beforeEach(() => { vi.clearAllMocks() })
afterEach(() => { cleanup(); vi.useRealTimers(); vi.unstubAllGlobals() })

// ---------------- Bug 7: one "on leave today" rule ----------------
describe('on leave today (Employees and Mentors share this rule)', () => {
  const today = new Date(2026, 11, 5)
  const rows = [
    { employeeId: 'EMP-001', status: 'Approved', fromDate: '2026-12-04', toDate: '2026-12-06' },
    { employeeId: 'EMP-001', status: 'Approved', fromDate: '2026-12-05', toDate: '2026-12-05' },   // same person twice
    { employeeId: 'EMP-002', status: 'Pending', fromDate: '2026-12-05', toDate: '2026-12-05' },
    { employeeId: 'EMP-003', status: 'Approved', fromDate: '2026-11-18', toDate: '2026-11-19' },   // past leave
    { employeeId: '7', status: 'approved', fromDate: '2026-12-05T00:00:00', toDate: '2026-12-05T00:00:00' },
  ]

  it('counts unique employees with approved leave covering today', () => {
    expect([...employeesOnLeaveToday(rows, today)].sort()).toEqual([1, 7])
  })

  it('reads the HR API employee id format and the leave window', () => {
    expect(leaveEmployeeRecordId({ employeeId: 'EMP-012' })).toBe(12)
    expect(leaveEmployeeRecordId({ EmployeeId: 3 })).toBe(3)
    expect(leaveEmployeeRecordId({ employeeId: 'Mahesh' })).toBeNull()
    expect(isLeaveActiveToday(rows[0], localDateKey(today))).toBe(true)
    expect(isLeaveActiveToday(rows[3], localDateKey(today))).toBe(false)
  })
})

// ---------------- Bug 8: real reason for a missing course PDF ----------------
describe('course PDF errors', () => {
  beforeEach(() => vi.stubGlobal('Blob', NativeBlob))

  it('shows the server reason instead of a generic "record not found" and does not fall back to the static file', async () => {
    const body = new Blob([JSON.stringify({ code: 'COURSE_PDF_FILE_MISSING', message: "This course's PDF file is missing on the server. Upload the PDF again." })], { type: 'application/json' })
    apiClient.get.mockRejectedValueOnce({ response: { status: 404, data: body } })
    const error = await courseMaterialService.file({ coursePdf: true, courseId: 7, resourceUrl: '/coursepdfs/x.pdf' }).catch((e) => e)
    expect(error.response.data.message).toMatch(/missing on the server/)
    expect(apiClient.get).toHaveBeenCalledTimes(1)
  })
})

// ---------------- Bug 3: certificate row actions ----------------
describe('certificate actions menu', () => {
  const issued = { id: 1, name: 'Asha Rao', status: 'Issued', certificateNo: 'CERT-1' }

  it('offers actions that fit each status', () => {
    expect(certificateMenuItems({ status: 'Pending Review' }).map((i) => i.key)).toEqual(['review'])
    expect(certificateMenuItems({ status: 'Approved' }).map((i) => i.key)).toEqual(['preview', 'issue'])
    expect(certificateMenuItems(issued).map((i) => i.key)).toEqual(['preview', 'copy', 'revoke'])
    expect(certificateMenuItems({ status: 'Revoked' }).map((i) => i.key)).toEqual(['preview'])
  })

  it('opens, runs the chosen action, and closes on outside click or Escape but not on a click inside', () => {
    const onAction = vi.fn()
    render(<CertificateActionsMenu record={issued} onAction={onAction} />)
    const trigger = screen.getByRole('button', { name: 'More actions for Asha Rao' })

    fireEvent.click(trigger)
    const menu = screen.getByRole('menu')
    fireEvent.mouseDown(menu)
    expect(screen.getByRole('menu')).toBeTruthy()
    fireEvent.click(within(menu).getByRole('menuitem', { name: /Revoke certificate/ }))
    expect(onAction).toHaveBeenCalledWith('revoke', issued)
    expect(screen.queryByRole('menu')).toBeNull()

    fireEvent.click(trigger)
    fireEvent.mouseDown(document.body)
    expect(screen.queryByRole('menu')).toBeNull()

    fireEvent.click(trigger)
    fireEvent.keyDown(document, { key: 'Escape' })
    expect(screen.queryByRole('menu')).toBeNull()
    expect(trigger.getAttribute('aria-expanded')).toBe('false')
  })
})

// ---------------- Bug 2: organization signatory on the certificate ----------------
describe('certificate signatory', () => {
  const record = { id: 9, name: 'Asha Rao', course: 'React', status: 'Issued', certificateNo: 'CERT-9', issuedDate: 'December 5, 2026' }
  const props = { record, onClose: vi.fn(), onIssue: vi.fn(), onRevoke: vi.fn(), notify: vi.fn() }

  it("prints the organization's own name, signatory and signature", () => {
    const signatory = { organizationName: 'Alpha Institute', name: 'Dr. Anita Rao', title: 'Director', signatureUrl: 'data:image/png;base64,iVBORw0KGgo=' }
    render(<CertificatePreview {...props} signatory={signatory} />)
    const block = screen.getByTestId('certificate-signatory')
    expect(within(block).getByText('Dr. Anita Rao')).toBeTruthy()
    expect(within(block).getByText('Director')).toBeTruthy()
    expect(within(block).getByRole('img').getAttribute('src')).toBe(signatory.signatureUrl)
    expect(screen.getByText('Alpha Institute')).toBeTruthy()
    expect(screen.queryByText('Rahul Sharma')).toBeNull()
    expect(screen.getByRole('button', { name: /Download PDF/ }).disabled).toBe(false)
  })

  it('blocks the download and asks for a signatory when none is set', () => {
    const onEditSignatory = vi.fn()
    render(<CertificatePreview {...props} signatory={{ organizationName: 'Alpha Institute', name: '', title: '', signatureUrl: null }} onEditSignatory={onEditSignatory} />)
    expect(screen.getByRole('button', { name: /Download PDF/ }).disabled).toBe(true)
    fireEvent.click(screen.getByRole('button', { name: 'Set signatory' }))
    expect(onEditSignatory).toHaveBeenCalled()
  })

  it('starts in the revoke dialog when opened from the menu', () => {
    render(<CertificatePreview {...props} signatory={null} initialAction="revoke" />)
    expect(screen.getByRole('dialog', { name: 'Revoke this certificate?' })).toBeTruthy()
  })
})

// ---------------- Bug 1: eligible count and visible notifications ----------------
describe('Issue all eligible', () => {
  it('shows the real eligible count and its notifications above the certificate dialogs', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    signatoryApi.loadCertificateSignatory.mockResolvedValue({ organizationName: 'Alpha', name: 'A', title: '', signatureUrl: 'data:image/png;base64,x' })
    const { default: CertificatesPage } = await import('@/pages/certificates/CertificatesPage')
    render(<CertificatesPage />)
    await act(async () => { await vi.advanceTimersByTimeAsync(400) })

    const button = await screen.findByRole('button', { name: /Issue all eligible/ })
    const count = Number(within(button).getByLabelText(/eligible/).textContent)
    expect(count).toBeGreaterThan(0)
    expect(screen.getByText(`${count} certificates are ready to issue.`)).toBeTruthy()

    fireEvent.click(button)
    await act(async () => { await vi.advanceTimersByTimeAsync(200 * (count + 1)) })
    await waitFor(() => expect(screen.getByText(`${count} certificates issued`)).toBeTruthy())
    const layer = screen.getByText(`${count} certificates issued`).closest('[class*="z-[1100]"]')
    expect(layer).toBeTruthy()   // above the preview (z 1000) and revoke (z 1010) dialogs
    expect(within(button).getByLabelText('0 eligible')).toBeTruthy()
  })
})
