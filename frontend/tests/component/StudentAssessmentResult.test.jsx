import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cleanup, render, screen, within } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import assessmentService from '@/services/assessmentService'
import AssessmentResult from '@/pages/student/assessments/AssessmentResult'

vi.mock('@/services/assessmentService', () => ({
  default: { getResult: vi.fn(), getAvailableAssessments: vi.fn() },
}))

// GET /api/StudentAssessment/result/{id}: five questions of five marks, pass at 18 of 25.
const apiResult = (score, percentage, result, correctAnswers, wrongAnswers, skippedCount = 0) => ({
  studentAssessmentId: 53,
  score,
  percentage,
  result,
  totalQuestions: 5,
  correctAnswers,
  wrongAnswers,
  answeredCount: correctAnswers + wrongAnswers,
  skippedCount,
  totalMarks: 25,
  passingMarks: 18,
  wasAutoSubmitted: false,
})

// What the exam page passes along when it navigates here after submitting.
const fromExam = { studentAssessmentId: 53, assessmentTitle: 'React basics', totalQuestions: 5, answeredCount: 5, skippedCount: 0, markedCount: 1 }

const mount = async (state) => {
  render(
    <MemoryRouter initialEntries={[{ pathname: '/student/assessments/5/results', state }]}>
      <Routes>
        <Route path="/student/assessments/:id/results" element={<AssessmentResult />} />
      </Routes>
    </MemoryRouter>,
  )
  await screen.findByText('Assessment Result', {}, { timeout: 5000 })
}

// The value shown on the card with this label.
const card = (label) => {
  const el = screen.getByText(label)
  return within(el.closest('.kpi') ?? el.parentElement.parentElement)
}

beforeEach(() => { vi.clearAllMocks() })
afterEach(cleanup)

describe('Student assessment result page', () => {
  it('shows five correct answers as 25/25, 5 correct, 0 wrong', async () => {
    assessmentService.getResult.mockResolvedValue(apiResult(25, 100, 'Pass', 5, 0))
    await mount(fromExam)

    expect(assessmentService.getResult).toHaveBeenCalledWith(53)
    expect(screen.getByText('100%')).toBeInTheDocument()
    expect(card('Score').getByText('25/25')).toBeInTheDocument()
    expect(card('Correct Answers').getByText('5')).toBeInTheDocument()
    expect(card('Wrong Answers').getByText('0')).toBeInTheDocument()
    expect(card('Skipped').getByText('0')).toBeInTheDocument()
    expect(card('Answered').getByText('5/5')).toBeInTheDocument()
    expect(card('Marked').getByText('1')).toBeInTheDocument()
    expect(screen.getByText('Pass')).toBeInTheDocument()
    expect(screen.getByText('Pass mark: 18 of 25 marks')).toBeInTheDocument()
  })

  it.each([
    ['all incorrect', apiResult(0, 0, 'Fail', 0, 5), ['0/25', '0', '5', '0', '5/5', 'Fail']],
    ['four correct, one wrong', apiResult(20, 80, 'Pass', 4, 1), ['20/25', '4', '1', '0', '5/5', 'Pass']],
    ['three correct, one wrong, one skipped', apiResult(15, 60, 'Fail', 3, 1, 1), ['15/25', '3', '1', '1', '4/5', 'Fail']],
    ['all skipped', apiResult(0, 0, 'Fail', 0, 0, 5), ['0/25', '0', '0', '5', '0/5', 'Fail']],
  ])('%s', async (_name, payload, [score, correct, wrong, skipped, answered, badge]) => {
    assessmentService.getResult.mockResolvedValue(payload)
    // Navigation state that disagrees with the server must not win.
    await mount({ ...fromExam, answeredCount: 5, skippedCount: 0 })

    expect(card('Score').getByText(score)).toBeInTheDocument()
    expect(card('Correct Answers').getByText(correct)).toBeInTheDocument()
    expect(card('Wrong Answers').getByText(wrong)).toBeInTheDocument()
    expect(card('Skipped').getByText(skipped)).toBeInTheDocument()
    expect(card('Answered').getByText(answered)).toBeInTheDocument()
    expect(screen.getByText(badge)).toBeInTheDocument()
  })

  it('shows the full result when only the attempt id arrives (auto-submit, already submitted)', async () => {
    assessmentService.getResult.mockResolvedValue(apiResult(25, 100, 'Pass', 5, 0))
    await mount({ studentAssessmentId: 53 })

    expect(card('Score').getByText('25/25')).toBeInTheDocument()
    expect(card('Answered').getByText('5/5')).toBeInTheDocument()
    expect(screen.queryByText('Marked')).not.toBeInTheDocument()
  })

  it('finds the attempt on a direct visit without navigation state', async () => {
    assessmentService.getAvailableAssessments.mockResolvedValue([
      { assessmentId: 4, alreadySubmitted: true, studentAssessmentId: 40 },
      { assessmentId: 5, alreadySubmitted: true, studentAssessmentId: 53 },
    ])
    assessmentService.getResult.mockResolvedValue(apiResult(20, 80, 'Pass', 4, 1))
    await mount(undefined)

    expect(assessmentService.getResult).toHaveBeenCalledWith(53)
    expect(card('Score').getByText('20/25')).toBeInTheDocument()
  })

  it('offers a retake only after a fail, and answer review only when answers are provided', async () => {
    assessmentService.getResult.mockResolvedValue(apiResult(25, 100, 'Pass', 5, 0))
    await mount(fromExam)
    expect(screen.queryByRole('button', { name: /Retake Assessment/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /View Answers/ })).not.toBeInTheDocument()
    cleanup()

    assessmentService.getResult.mockResolvedValue(apiResult(0, 0, 'Fail', 0, 5))
    await mount(fromExam)
    expect(screen.getByRole('button', { name: /Retake Assessment/ })).toBeInTheDocument()
  })

  it('still shows the score when the server does not send total marks', async () => {
    const older = apiResult(15, 60, 'Fail', 3, 1)
    for (const key of ['totalMarks', 'passingMarks', 'answeredCount', 'skippedCount']) delete older[key]
    assessmentService.getResult.mockResolvedValue(older)
    await mount(fromExam)

    expect(card('Score').getByText('15')).toBeInTheDocument()
    expect(card('Answered').getByText('4/5')).toBeInTheDocument()
    expect(card('Skipped').getByText('1')).toBeInTheDocument()
    expect(screen.queryByText(/Pass mark/)).not.toBeInTheDocument()
  })
})
