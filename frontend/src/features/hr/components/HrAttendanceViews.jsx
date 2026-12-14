import { useSearchParams } from 'react-router-dom'
import useHrPermissions from '@features/hr/hooks/useHrPermissions'
import DailyAttendanceBoard from '@features/attendance-daily/DailyAttendanceBoard'
import MonthlyStatements from '@features/attendance-monthly/MonthlyStatements'
import CorrectionsQueue from '@features/attendance-corrections/CorrectionsQueue'

const VIEWS = [
  { value: 'records', label: 'Attendance records' },
  { value: 'daily', label: 'Daily board' },
  { value: 'monthly', label: 'Monthly statements' },
  { value: 'corrections', label: 'Corrections' },
]

/** HRMS Phase 1, Steps 5–6, and Phase 2: HR's team attendance page: records, the daily board, monthly statements and corrections. */
export default function HrAttendanceViews({ records }) {
  const [params, setParams] = useSearchParams()
  const { can } = useHrPermissions()
  const requested = params.get('view')
  const view = ['daily', 'monthly', 'corrections'].includes(requested) ? requested : 'records'
  const choose = (value) => {
    const next = new URLSearchParams(params)
    if (value === 'records') next.delete('view'); else next.set('view', value)
    setParams(next, { replace: true })
  }
  return (
    <>
      <div role="tablist" aria-label="Attendance view" className="mb-3 inline-flex max-w-full overflow-x-auto rounded-xl border border-slate-200 bg-white p-1 dark:border-slate-700 dark:bg-slate-900">
        {VIEWS.map(({ value, label }) => (
          <button key={value} type="button" role="tab" aria-selected={view === value} onClick={() => choose(value)}
            className={`shrink-0 whitespace-nowrap rounded-lg px-3.5 py-1.5 text-sm font-semibold transition ${view === value ? 'bg-[#0B1F4D] text-white' : 'text-slate-600 hover:bg-slate-50 dark:text-slate-300 dark:hover:bg-slate-800'}`}>
            {label}
          </button>
        ))}
      </div>
      {view === 'daily' ? <DailyAttendanceBoard canResolve={can('attendance', 'edit')} canRecompute={false} />
        : view === 'monthly' ? <MonthlyStatements canEdit={can('attendance', 'edit')} isAdmin={false} />
        : view === 'corrections' ? <CorrectionsQueue canDecide={can('attendance', 'edit')} />
        : records}
    </>
  )
}
