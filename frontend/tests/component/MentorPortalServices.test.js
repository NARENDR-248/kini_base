import { Blob as NativeBlob } from 'node:buffer'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import apiClient from '@shared/services/apiClient'
import { courseMaterialService, coursePdfErrorMessage, pdfFileName } from '@shared/services/courseMaterialService'
import { employeeProfileService } from '@shared/services/employeeProfileService'
import { getMentorDashboardBatches } from '@shared/services/mentorService'
import { indianMobileError, normalizeIndianMobile } from '@shared/utils/indianMobile'
import { passwordPolicyError } from '@shared/utils/passwordPolicy'
import { LIVE_CLASS_STATUS_TONE, liveClassStatusTone } from '@/features/mentor/utils/liveClassStatusTone'

vi.mock('@shared/services/apiClient', () => ({
  default: { get: vi.fn(), put: vi.fn(), post: vi.fn(), defaults: { baseURL: 'https://api.example.test/api' } },
}))

beforeEach(() => { vi.clearAllMocks(); vi.stubGlobal('Blob', NativeBlob) })
afterEach(() => vi.unstubAllGlobals())

const pdfResponse = (headers = {}) => ({ data: new Blob(['%PDF-1.7\nfile'], { type: 'application/pdf' }), headers })

describe('Issue 1 & 3 - course material / student resource download', () => {
  it('saves the PDF under the name the server gives it (original upload name)', async () => {
    apiClient.get.mockResolvedValueOnce(pdfResponse({ 'content-disposition': "attachment; filename=\"Week 1.pdf\"; filename*=UTF-8''Week%201%20Notes.pdf" }))
    const { blob, fileName } = await courseMaterialService.download({ courseId: 7, title: 'Java material' })
    expect(apiClient.get).toHaveBeenCalledWith('/api/v1/courses/7/pdf', expect.objectContaining({ params: { download: true }, responseType: 'blob' }))
    expect(fileName).toBe('Week 1 Notes.pdf')
    expect(blob.type).toBe('application/pdf')
  })

  it('falls back to the material title with a .pdf extension when no name is sent', async () => {
    apiClient.get.mockResolvedValueOnce(pdfResponse())
    const { fileName } = await courseMaterialService.download({ courseId: 7, title: 'React.js material' })
    expect(fileName).toBe('React.js material.pdf')
    expect(pdfFileName('notes.PDF')).toBe('notes.PDF')
  })

  it('lists a material under its original upload name taken from the stored file name', async () => {
    apiClient.get.mockResolvedValueOnce({ data: [{ courseId: 7, courseName: 'Java', pdfUrl: '/coursepdfs/0f3c--Week%201%20Notes.pdf' }, { courseId: 8, courseName: 'Go', pdfUrl: '/coursepdfs/abc.pdf' }] })
    const [withName, legacy] = await courseMaterialService.list()
    expect(withName.title).toBe('Week 1 Notes.pdf')
    expect(legacy.title).toBe('Go material')
  })

  it('reports why a file is unavailable instead of a generic failure', async () => {
    apiClient.get.mockRejectedValueOnce({ response: { status: 404, data: new Blob([JSON.stringify({ code: 'COURSE_PDF_FILE_MISSING', message: 'missing' })]) } })
    const error = await courseMaterialService.download({ courseId: 7 }).catch((caught) => caught)
    expect(coursePdfErrorMessage(error, 'fallback')).toMatch(/missing from file storage/i)
    expect(coursePdfErrorMessage({ response: { status: 404, data: { code: 'COURSE_NOT_FOUND' } } }, 'x')).toMatch(/not available in your organization/i)
    expect(coursePdfErrorMessage({ response: { status: 403, data: {} } }, 'x')).toMatch(/permission/i)
  })

  it('rejects a non-PDF body rather than saving a broken file', async () => {
    apiClient.get.mockResolvedValueOnce({ data: new Blob(['<html>404</html>']), headers: {} })
    await expect(courseMaterialService.download({ courseId: 7 })).rejects.toThrow('valid course PDF')
  })
})

describe('Issue 2 - mentor batch list is never cut off by paging', () => {
  it('reads every page of batches and keeps the server distinct-student total', async () => {
    const page = (n, ids) => ({ data: { data: { totalPages: 2, totalRecords: 3, totalStudents: 5, batches: ids.map((batchId) => ({ batchId })) } } })
    apiClient.get.mockImplementation(async (_url, config) => (config.params.page === 1 ? page(1, [1, 2]) : page(2, [3])))
    const payload = await getMentorDashboardBatches()
    expect(apiClient.get).toHaveBeenCalledWith('/api/mentor/dashboard/batches', expect.objectContaining({ params: { page: 1, pageSize: 100 } }))
    expect(apiClient.get).toHaveBeenCalledWith('/api/mentor/dashboard/batches', expect.objectContaining({ params: { page: 2, pageSize: 100 } }))
    expect(payload.batches.map((batch) => batch.batchId)).toEqual([1, 2, 3])
    expect(payload.totalStudents).toBe(5)
  })
})

describe('Issue 4 - one status colour map', () => {
  it('gives each status a single tone, whatever its spelling', () => {
    expect(liveClassStatusTone('Upcoming')).toBe(LIVE_CLASS_STATUS_TONE.upcoming)
    expect(liveClassStatusTone(' upcoming ')).toBe(LIVE_CLASS_STATUS_TONE.upcoming)
    expect(liveClassStatusTone('unknown')).toBe(LIVE_CLASS_STATUS_TONE.all)
    expect(new Set(Object.values(LIVE_CLASS_STATUS_TONE)).size).toBe(Object.keys(LIVE_CLASS_STATUS_TONE).length)
  })
})

describe('Issue 7 - Indian mobile number', () => {
  it.each([
    ['9876543210', ''],
    [' 98765 43210 ', ''],
    ['', ''],
    ['5876543210', 'Mobile number must start with 6, 7, 8 or 9.'],
    ['98765432', 'Mobile number must be exactly 10 digits.'],
    ['98765432101', 'Mobile number must be exactly 10 digits.'],
    ['98765abc10', 'Mobile number can contain digits only.'],
    ['+919876543210', 'Mobile number can contain digits only.'],
  ])('%j -> %j', (value, message) => expect(indianMobileError(value)).toBe(message))

  it('requires a number only when asked to', () => expect(indianMobileError('', { required: true })).toBe('Mobile number is required.'))

  it('sends the edited mobile as PhoneNumber, without spaces, over the stale loaded value', async () => {
    apiClient.put.mockResolvedValueOnce({ data: {} })
    await employeeProfileService.updatePersonal({ firstName: 'A', phoneNumber: '9000000000', phone: '98765 43210' })
    const body = apiClient.put.mock.calls[0][1]
    expect(body.phoneNumber).toBe('9876543210')
    expect(body).not.toHaveProperty('phone')
    expect(normalizeIndianMobile(' 9 8 7 ')).toBe('987')
  })
})

describe('Issues 9 & 10 - password policy mirrors the server', () => {
  const base = { current: 'Old-pass1', next: 'New-pass1', confirm: 'New-pass1' }
  it('accepts a policy-compliant change', () => expect(passwordPolicyError(base)).toBe(''))
  it.each([
    [{ ...base, current: '' }, /current password/i],
    [{ ...base, next: 'short1!', confirm: 'short1!' }, /8 characters/],
    [{ ...base, next: 'nouppercase1!', confirm: 'nouppercase1!' }, /uppercase/],
    [{ ...base, next: 'NOLOWERCASE1!', confirm: 'NOLOWERCASE1!' }, /lowercase/],
    [{ ...base, next: 'No-digits!', confirm: 'No-digits!' }, /number/],
    [{ ...base, next: 'NoSpecial12', confirm: 'NoSpecial12' }, /special/],
    [{ ...base, next: 'Old-pass1', confirm: 'Old-pass1' }, /different/],
    [{ ...base, confirm: 'Other-pass1' }, /do not match/],
  ])('rejects %j', (input, message) => expect(passwordPolicyError(input)).toMatch(message))
})
