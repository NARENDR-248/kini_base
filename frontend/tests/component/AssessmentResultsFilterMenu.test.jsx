import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import apiClient from '@shared/services/apiClient'
import AssessmentResults from '@/pages/assessments/AssessmentResults'

vi.mock('@shared/services/apiClient', () => ({ default: { get: vi.fn() } }))
const student = { studentId: 5, studentName: 'Test Student', email: 'test@example.test', score: 0, percentage: 12.5, attempts: 0, status: 'Unavailable', result: null }
const results = { assessmentId: 8, assessmentTitle: 'API title', courseName: 'API course', batchName: 'API batch', totalMarks: 5, passingMarks: 1, totalStudents: 1, pageNumber: 1, pageSize: 10, totalPages: 1, students: [student] }

let onClose
beforeEach(() => { vi.clearAllMocks(); onClose = vi.fn(); apiClient.get.mockResolvedValue({ data: results }) })
afterEach(cleanup)

const mount = async () => {
  render(<AssessmentResults assessment={{ id: 8 }} onClose={onClose} />)
  await screen.findByText('API title', {}, { timeout: 5000 })
  return screen.getByRole('button', { name: 'Filter' })
}
const filterMenu = () => screen.queryByRole('menu', { name: 'Filter students by result' })

it('Issue 6: the Filter button toggles its menu open and closed', async () => {
  const button = await mount()
  fireEvent.click(button)
  expect(filterMenu()).toBeInTheDocument()
  expect(button).toHaveAttribute('aria-expanded', 'true')
  fireEvent.pointerDown(button)
  fireEvent.click(button)
  expect(filterMenu()).not.toBeInTheDocument()
  expect(button).toHaveAttribute('aria-expanded', 'false')
})

it('Issue 6: an outside click closes the menu; a click inside it does not', async () => {
  const button = await mount()
  fireEvent.click(button)
  fireEvent.pointerDown(screen.getByRole('menuitemradio', { name: 'Passed' }))
  expect(filterMenu()).toBeInTheDocument()
  fireEvent.pointerDown(screen.getByText('API title'))
  expect(filterMenu()).not.toBeInTheDocument()
})

it('Issue 6: Escape closes the menu, returns focus to the button and leaves the results dialog open', async () => {
  const button = await mount()
  fireEvent.click(button)
  fireEvent.keyDown(document.activeElement ?? document.body, { key: 'Escape' })
  expect(filterMenu()).not.toBeInTheDocument()
  expect(button).toHaveFocus()
  expect(onClose).not.toHaveBeenCalled()
  fireEvent.keyDown(document.body, { key: 'Escape' })
  expect(onClose).toHaveBeenCalledTimes(1)
})

it('Issue 6: opening a row menu closes the filter menu and the reverse', async () => {
  const button = await mount()
  fireEvent.click(button)
  const rowButton = screen.getByRole('button', { name: 'More actions for Test Student' })
  fireEvent.pointerDown(rowButton)
  fireEvent.click(rowButton)
  expect(filterMenu()).not.toBeInTheDocument()
  expect(screen.getByRole('menuitem', { name: 'View Performance' })).toBeInTheDocument()
  fireEvent.pointerDown(button)
  fireEvent.click(button)
  expect(filterMenu()).toBeInTheDocument()
  expect(screen.queryByRole('menuitem', { name: 'View Performance' })).not.toBeInTheDocument()
})

it('Issue 6: choosing a filter applies it and closes the menu', async () => {
  const button = await mount()
  fireEvent.click(button)
  fireEvent.click(screen.getByRole('menuitemradio', { name: 'Passed' }))
  expect(filterMenu()).not.toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Filter (1)' })).toBeInTheDocument()
})
