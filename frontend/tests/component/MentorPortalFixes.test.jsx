import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import toast from 'react-hot-toast'
import ProfilePage from '../../src/pages/profile/ProfilePage'
import MentorRecordedSessions from '../../src/features/mentor/pages/MentorRecordedSessions'
import { employeeProfileService } from '../../src/shared/services/employeeProfileService'
import { changePassword } from '../../src/shared/services/authApi'
import { recordedSessionService } from '../../src/features/mentor/services/mentorCrudService'

vi.mock('react-hot-toast', () => ({ default: Object.assign(vi.fn(), { success: vi.fn(), error: vi.fn(), loading: vi.fn() }) }))
const authState = vi.hoisted(() => ({ user: { userId: 42, email: 'mentor@example.test', firstName: 'Nara', lastName: 'Nandan', role: 'Mentor' }, updateUser: vi.fn() }))
vi.mock('../../src/shared/hooks/useAuth', () => ({ useAuth: () => authState }))
vi.mock('../../src/shared/components/EmployeeProfileWizard', () => ({ default: () => null }))
vi.mock('../../src/features/mentor/components/MentorPageHeader', () => ({ default: ({ title, actions }) => <header><h1>{title}</h1>{actions}</header> }))
vi.mock('../../src/shared/services/authApi', () => ({ changePassword: vi.fn() }))
vi.mock('../../src/shared/services/employeeProfileService', () => ({
  employeeProfileService: {
    getProfile: vi.fn(async () => ({ employeeId: 1, firstName: 'Nara', lastName: 'Nandan', phoneNumber: '9876543210' })),
    getDepartments: vi.fn(async () => []),
    getDocumentTypes: vi.fn(async () => []),
    updatePersonal: vi.fn(async () => ({})),
  },
}))
vi.mock('../../src/shared/services/profilePhotoService', async (importOriginal) => ({
  ...(await importOriginal()),
  canLoadImage: vi.fn(async () => false),
  profilePhotoService: { get: vi.fn(async () => ({})), upload: vi.fn(), remove: vi.fn() },
}))
vi.mock('../../src/features/mentor/services/mentorCrudService', () => ({
  recordedSessionService: { create: vi.fn(), update: vi.fn(), remove: vi.fn() },
}))

beforeEach(() => {
  vi.clearAllMocks()
  URL.createObjectURL = vi.fn(() => 'blob:preview')
  URL.revokeObjectURL = vi.fn()
})
afterEach(cleanup)

const openSecurity = async () => {
  render(<ProfilePage />)
  fireEvent.click(await screen.findByRole('button', { name: 'Security', exact: true }))
}
const fillPassword = (current, next, confirm = next) => {
  fireEvent.change(screen.getByLabelText('Current password', { exact: true }), { target: { value: current } })
  fireEvent.change(screen.getByLabelText('New password', { exact: true }), { target: { value: next } })
  fireEvent.change(screen.getByLabelText('Confirm new password', { exact: true }), { target: { value: confirm } })
}

describe('Issues 9 & 10 - Settings > Security changes the password on the server', () => {
  it('shows the server rejection for a wrong current password and never a success', async () => {
    changePassword.mockRejectedValueOnce({ response: { status: 400, data: { success: false, message: 'Old password is incorrect.' } } })
    await openSecurity()
    fillPassword('Wrong-pass1', 'New-pass1')
    fireEvent.click(screen.getByRole('button', { name: 'Update password' }))
    await waitFor(() => expect(toast.error).toHaveBeenCalledWith('Old password is incorrect.'))
    expect(toast.success).not.toHaveBeenCalled()
    expect(screen.getByLabelText('Current password', { exact: true })).toHaveValue('Wrong-pass1')
  })

  it('reports success only after the API saved it, sending the signed-in user and all three fields', async () => {
    let resolve
    changePassword.mockReturnValueOnce(new Promise((done) => { resolve = done }))
    await openSecurity()
    fillPassword('Old-pass1', 'New-pass1')
    fireEvent.click(screen.getByRole('button', { name: 'Update password' }))
    expect(changePassword).toHaveBeenCalledWith({ userId: 42, email: 'mentor@example.test', oldPassword: 'Old-pass1', newPassword: 'New-pass1', confirmPassword: 'New-pass1' })
    expect(await screen.findByRole('button', { name: 'Updating password...' })).toBeDisabled()
    expect(toast.success).not.toHaveBeenCalled()
    await act(async () => resolve({ success: true }))
    await waitFor(() => expect(toast.success).toHaveBeenCalledWith(expect.stringMatching(/Password updated/)))
    expect(screen.getByLabelText('Current password', { exact: true })).toHaveValue('')
  })

  it('does not call the API for a password that breaks the policy', async () => {
    await openSecurity()
    fillPassword('Old-pass1', 'weakpass')
    fireEvent.click(screen.getByRole('button', { name: 'Update password' }))
    expect(changePassword).not.toHaveBeenCalled()
    expect(toast.error).toHaveBeenCalledWith(expect.stringMatching(/uppercase/))
    expect(toast.success).not.toHaveBeenCalled()
  })
})

describe('Issue 7 - Personal Info mobile number', () => {
  const editMobile = async (value) => {
    render(<ProfilePage />)
    fireEvent.click(await screen.findByRole('button', { name: 'Personal Info' }))
    fireEvent.click(await screen.findByRole('button', { name: 'Edit profile' }))
    const input = screen.getByLabelText('Mobile number')
    expect(input).toHaveValue('9876543210')
    fireEvent.change(input, { target: { value } })
    fireEvent.click(screen.getByRole('button', { name: 'Save changes' }))
  }

  it.each(['12345', '98765432101', '5876543210', '98765abcde'])('rejects %j without saving', async (value) => {
    await editMobile(value)
    expect(employeeProfileService.updatePersonal).not.toHaveBeenCalled()
    expect(toast.error).toHaveBeenCalled()
    expect(screen.getByRole('alert')).toHaveTextContent(/mobile number/i)
  })

  it('trims spaces and saves a valid number', async () => {
    await editMobile(' 91234 56789 ')
    await waitFor(() => expect(employeeProfileService.updatePersonal).toHaveBeenCalledWith(expect.objectContaining({ phone: '9123456789' })))
    await waitFor(() => expect(toast.success).toHaveBeenCalledWith('Profile updated successfully.'))
  })
})

describe('Issue 8 - Teaching Preferences auto-notify switch', () => {
  it('is a labelled switch beside its label that still toggles', async () => {
    render(<ProfilePage />)
    fireEvent.click(await screen.findByRole('button', { name: 'Teaching Preferences' }))
    const toggle = screen.getByRole('switch', { name: 'Auto-notify students when marks are published' })
    expect(toggle).toHaveAttribute('aria-checked', 'true')
    expect(toggle.className).toMatch(/shrink-0/)
    fireEvent.click(toggle)
    expect(toggle).toHaveAttribute('aria-checked', 'false')
    fireEvent.click(screen.getByText('Auto-notify students when marks are published'))
    expect(toggle).toHaveAttribute('aria-checked', 'true')
  })
})

describe('Issue 5 - Upload Recording dialog', () => {
  const openDialog = async () => {
    const view = render(<MentorRecordedSessions />)
    fireEvent.click(screen.getByRole('button', { name: /Upload Recording/ }))
    await screen.findByRole('dialog')
    return view
  }
  const backdrop = () => document.querySelector('.fixed.inset-0 > .absolute.inset-0')

  it('stays open when the backdrop is clicked', async () => {
    await openDialog()
    fireEvent.click(backdrop())
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('asks before discarding a chosen file, from Cancel and from Escape', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false)
    const { container } = await openDialog()
    const file = new File(['video'], 'lecture.mp4', { type: 'video/mp4' })
    fireEvent.change(container.ownerDocument.querySelector('input[type="file"]'), { target: { files: [file] } })
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(confirm).toHaveBeenCalledWith(expect.stringContaining('lecture.mp4'))
    expect(screen.getByRole('dialog')).toBeInTheDocument()
    fireEvent.keyDown(document, { key: 'Escape' })
    expect(confirm).toHaveBeenCalledTimes(2)
    expect(screen.getByRole('dialog')).toBeInTheDocument()
    confirm.mockReturnValue(true)
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    confirm.mockRestore()
  })

  it('closes an untouched dialog with Cancel without asking', async () => {
    const confirm = vi.spyOn(window, 'confirm')
    await openDialog()
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(confirm).not.toHaveBeenCalled()
    confirm.mockRestore()
  })

  it('cannot be closed while the upload is in progress', async () => {
    recordedSessionService.create.mockReturnValueOnce(new Promise(() => {}))
    const { container } = await openDialog()
    fireEvent.change(screen.getByPlaceholderText('e.g. React Hooks Deep Dive'), { target: { value: 'Week 1' } })
    fireEvent.change(container.ownerDocument.querySelector('input[type="file"]'), { target: { files: [new File(['v'], 'w1.mp4', { type: 'video/mp4' })] } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))
    await screen.findByRole('button', { name: 'Saving...' })
    fireEvent.keyDown(document, { key: 'Escape' })
    expect(toast.error).toHaveBeenCalledWith(expect.stringMatching(/in progress/))
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })
})
