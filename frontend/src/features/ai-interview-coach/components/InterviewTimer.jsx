import { useEffect, useState } from "react";
import PropTypes from "prop-types";
import { Clock } from "lucide-react";
import { formatClock, parseUtc } from "../utils/interview";

const secondsSince = (start, now) => (start ? Math.max(0, Math.floor((now - start.getTime()) / 1000)) : 0);

/**
 * Counts up from `since` (a UTC timestamp from the API, e.g. when the question was asked), so a reload
 * keeps the real elapsed time. It informs; it never ends the interview.
 */
export default function InterviewTimer({ since, label = "Time on this question", compact = false }) {
  const start = parseUtc(since);
  const [now, setNow] = useState(() => Date.now());

  useEffect(() => {
    const id = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(id);
  }, []);

  const elapsed = secondsSince(start, now);
  return (
    <div className={`inline-flex items-center gap-2 rounded-xl ${compact ? "" : "border border-slate-200 bg-white px-3 py-2"}`}>
      <Clock size={15} className="text-slate-400" aria-hidden="true" />
      <span className="text-xs text-slate-500">{label}</span>
      <time role="timer" aria-label={`${label}: ${formatClock(elapsed)}`} className="font-mono text-sm font-semibold tabular-nums text-[var(--ci-primary)]">
        {formatClock(elapsed)}
      </time>
    </div>
  );
}

InterviewTimer.propTypes = { since: PropTypes.string, label: PropTypes.string, compact: PropTypes.bool };

