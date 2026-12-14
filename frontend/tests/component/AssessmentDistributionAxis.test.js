import { describe, expect, it } from 'vitest'
import { distributionAxis } from '@/pages/assessments/assessmentResultsData'

describe('distributionAxis', () => {
  it('uses whole-number ticks that cover the largest count', () => {
    expect(distributionAxis([0, 0, 0, 1, 0])).toEqual({ max: 1, ticks: [1, 0] })
    expect(distributionAxis([3, 0, 2, 4, 1])).toEqual({ max: 4, ticks: [4, 3, 2, 1, 0] })
    expect(distributionAxis([0, 15, 7, 2, 0])).toEqual({ max: 16, ticks: [16, 12, 8, 4, 0] })
    expect(distributionAxis([50, 9, 0, 0, 0])).toEqual({ max: 52, ticks: [52, 39, 26, 13, 0] })
  })
  it('keeps a 0–1 axis when nobody has a score', () => {
    expect(distributionAxis([0, 0, 0, 0, 0])).toEqual({ max: 1, ticks: [1, 0] })
  })
})
