import { useId, useState } from "react";
import { Link } from "react-router-dom";
import {
  ArrowDownRight, ArrowRight, ArrowUpRight, BarChart3, BriefcaseBusiness, CalendarDays, CircleCheck, Filter, Hourglass,
  Layers, Minus, Search, Users,
} from "lucide-react";
import mentorInterviewService from "@shared/services/mentorInterviewService";
import { useInterviewData } from "../hooks/useInterviewData";
import { ErrorBlock, LoadingBlock, PracticeNote } from "../components/InterviewUi";
import { formatDate, formatScore, scoreBand } from "../utils/interview";
import { mentorStudentPath } from "../utils/paths";
import MentorInterviewShell from "./MentorInterviewShell";

const loadStudents = () => mentorInterviewService.students();

const AVATAR_COLORS = ["#8B5CF6", "#2563EB", "#EC4899", "#10B981", "#F97316", "#0EA5E9", "#A855F7", "#14B8A6"];
const avatarColor = (id) => {
  const key = String(id ?? "");
  let hash = 0;
  for (let i = 0; i < key.length; i += 1) hash = (hash * 31 + key.charCodeAt(i)) >>> 0;
  return AVATAR_COLORS[hash % AVATAR_COLORS.length];
};
const initialsOf = (name) => String(name ?? "").trim().split(/\s+/).filter(Boolean).slice(0, 2).map((part) => part[0]).join("").toUpperCase() || "?";

const STATUS_OPTIONS = [
  ["all", "All Status"],
  ["awaiting", "To review"],
  ["reviewed", "All reviewed"],
  ["none", "Nothing to review"],
];
const reviewStatus = (s) => (s.completed === 0 ? "none" : s.awaitingReview > 0 ? "awaiting" : "reviewed");

/** Mentor view: the students assigned to this mentor and how their practice interviews are going. */
export default function MentorInterviewStudents() {
  return (
    <MentorInterviewShell wide>
      <MentorInterviewStudentsPage />
    </MentorInterviewShell>
  );
}

function MentorInterviewStudentsPage() {
  const { status, data, error, reload } = useInterviewData(loadStudents);
  const [query, setQuery] = useState("");
  const [batch, setBatch] = useState("all");
  const [review, setReview] = useState("all");
  const searchId = useId();

  if (status === "loading") return <LoadingBlock label="Loading your students' interviews…" rows={3} />;
  if (status === "error") return <ErrorBlock title="We couldn't load your students' interviews" message={error?.message} onRetry={reload} />;

  const students = data ?? [];
  const batches = [...new Set(students.map((s) => s.batchName).filter(Boolean))].sort((a, b) => a.localeCompare(b));
  const q = query.trim().toLowerCase();
  const shown = students
    .filter((s) => !q || s.name.toLowerCase().includes(q) || (s.batchName ?? "").toLowerCase().includes(q))
    .filter((s) => batch === "all" || s.batchName === batch)
    .filter((s) => review === "all" || reviewStatus(s) === review)
    .sort((a, b) => b.awaitingReview - a.awaitingReview || a.name.localeCompare(b.name));
  const completed = students.reduce((n, s) => n + s.completed, 0);
  const sessions = students.reduce((n, s) => n + (Number(s.sessions) || 0), 0);
  const awaiting = students.reduce((n, s) => n + s.awaitingReview, 0);
  const latest = students.map((s) => s.latestScore).filter((v) => v !== null && v !== undefined).map(Number);
  const avgLatest = latest.length ? Math.round((latest.reduce((a, b) => a + b, 0) / latest.length) * 10) / 10 : null;
  // Share of started interviews that were completed.
  const completionRate = sessions > 0 ? Math.round((completed / sessions) * 100) : null;
  const filtered = Boolean(q) || batch !== "all" || review !== "all";

  return (
    <div className="space-y-5">
      <header className="flex items-center gap-4">
        <span className="grid h-16 w-16 shrink-0 place-items-center rounded-2xl bg-[#E3EEFF] text-[#1668E3]" aria-hidden="true">
          <BriefcaseBusiness size={30} />
        </span>
        <div className="min-w-0">
          <h1 className="text-[28px] font-extrabold leading-tight text-[#0F2A4A]">Interview Coach</h1>
          <p className="mt-1 text-sm text-[#334155]">Practice interviews of the students assigned to you. Open a student to review their interviews and recommend what to practise next.</p>
        </div>
      </header>

      <dl className="grid grid-cols-1 gap-3.5 sm:grid-cols-2 xl:grid-cols-4">
        <Stat term="Assigned students" value={String(students.length)} icon={Users} tone="blue" />
        <Stat term="Completed interviews" value={String(completed)} icon={CircleCheck} tone="green"
          pill={completionRate === null ? null : { text: `${completionRate}%`, title: `${completed} of ${sessions} started interviews completed` }} />
        <Stat term="Awaiting your review" value={String(awaiting)} icon={Hourglass} tone="amber" />
        <Stat term="Average latest score" value={formatScore(avgLatest)} icon={BarChart3} tone="violet" suffix={avgLatest === null ? null : "/ 100"} />
      </dl>

      <section className="rounded-2xl bg-white p-4 shadow-[0_6px_24px_rgba(15,42,74,.07)] sm:p-5" aria-labelledby={`${searchId}-title`}>
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h2 id={`${searchId}-title`} className="text-[22px] font-extrabold text-[#0F2A4A]">Students</h2>
          {students.length > 0 && (
            <div className="flex flex-wrap items-center gap-3">
              <FilterSelect label="Filter by batch" icon={Layers} value={batch} onChange={setBatch}
                options={[["all", "All Batches"], ...batches.map((name) => [name, name])]} />
              <FilterSelect label="Filter by review status" icon={Filter} value={review} onChange={setReview} options={STATUS_OPTIONS} />
              <div className="relative">
                <label htmlFor={searchId} className="sr-only">Search students</label>
                <Search size={17} className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-[#0F2A4A]" aria-hidden="true" />
                <input
                  id={searchId}
                  type="search"
                  value={query}
                  onChange={(e) => setQuery(e.target.value)}
                  placeholder="Search by student name or batch..."
                  className="h-11 w-full rounded-xl border border-[#DCE4EE] bg-white pl-10 pr-3 text-sm text-[#0F2A4A] placeholder:text-[#475569] focus:border-[#1668E3] focus:outline-none sm:w-80"
                />
              </div>
            </div>
          )}
        </div>

        {students.length === 0 ? (
          <p className="py-10 text-center text-sm text-slate-500">No students are assigned to you yet.</p>
        ) : shown.length === 0 ? (
          <p className="py-10 text-center text-sm text-slate-500">{q && batch === "all" && review === "all" ? `No students match “${query}”.` : "No students match these filters."}</p>
        ) : (
          <>
            <div className="mt-4 hidden overflow-x-auto md:block">
              <table className="w-full min-w-[920px] text-left text-sm">
                <thead>
                  <tr className="bg-[#EEF3FA] text-[13px] text-[#0F2A4A]">
                    <th scope="col" className="rounded-l-xl px-4 py-3 font-bold">#</th>
                    <th scope="col" className="px-3 py-3 font-bold">Student</th>
                    <th scope="col" className="px-3 py-3 font-bold">Batch / Course</th>
                    <th scope="col" className="px-3 py-3 font-bold">Interviews</th>
                    <th scope="col" className="px-3 py-3 font-bold">Latest Score</th>
                    <th scope="col" className="px-3 py-3 font-bold">Change</th>
                    <th scope="col" className="px-3 py-3 font-bold">Last Interview</th>
                    <th scope="col" className="px-3 py-3 font-bold">Review Status</th>
                    <th scope="col" className="rounded-r-xl px-4 py-3 font-bold">Action</th>
                  </tr>
                </thead>
                <tbody>
                  {shown.map((s, index) => (
                    <tr key={s.studentId} className="border-b border-[#EEF2F7] last:border-b-0 even:bg-[#FAFBFD]">
                      <td className="px-4 py-2.5 font-bold text-[#0F2A4A]">{index + 1}</td>
                      <td className="px-3 py-2.5">
                        <div className="flex items-center gap-3">
                          <Avatar student={s} />
                          <span className="font-bold text-[#0F2A4A]">{s.name}</span>
                        </div>
                      </td>
                      <td className="px-3 py-2.5 text-[#334155]">{s.batchName || "No batch"}</td>
                      <td className="whitespace-nowrap px-3 py-2.5 text-[#0F2A4A]">
                        <span className="inline-flex items-center gap-1.5"><CalendarDays size={15} className="text-[#475569]" aria-hidden="true" />{s.completed} completed · {s.sessions} total</span>
                      </td>
                      <td className="px-3 py-2.5"><LatestScore score={s.latestScore} /></td>
                      <td className="px-3 py-2.5"><Change value={s.scoreChange} /></td>
                      <td className="whitespace-nowrap px-3 py-2.5 text-[#0F2A4A]">
                        {s.lastInterviewAt
                          ? <span className="inline-flex items-center gap-1.5"><CalendarDays size={15} className="text-[#475569]" aria-hidden="true" />{formatDate(s.lastInterviewAt)}</span>
                          : <span className="text-slate-400">—</span>}
                      </td>
                      <td className="px-3 py-2.5"><ReviewState awaiting={s.awaitingReview} completed={s.completed} /></td>
                      <td className="px-4 py-2.5">
                        <Link to={mentorStudentPath(s.studentId)} className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#1668E3] px-4 text-sm font-bold text-white transition hover:bg-[#125AC8]" aria-label={`Open ${s.name}'s interviews`}>
                          Open <ArrowRight size={15} aria-hidden="true" />
                        </Link>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <ul className="mt-4 space-y-3 md:hidden">
              {shown.map((s) => (
                <li key={s.studentId}>
                  <Link to={mentorStudentPath(s.studentId)} className="block rounded-xl border border-[#E2E8F0] p-4" aria-label={`Open ${s.name}'s interviews`}>
                    <div className="flex items-center gap-3">
                      <Avatar student={s} />
                      <div className="min-w-0 flex-1">
                        <p className="truncate font-bold text-[#0F2A4A]">{s.name}</p>
                        <p className="truncate text-xs text-[#475569]">{s.batchName || "No batch"} · {s.completed} completed</p>
                      </div>
                      <LatestScore score={s.latestScore} hideEmpty />
                    </div>
                    <div className="mt-3 flex flex-wrap items-center gap-3 text-xs">
                      <ReviewState awaiting={s.awaitingReview} completed={s.completed} />
                      <Change value={s.scoreChange} />
                    </div>
                  </Link>
                </li>
              ))}
            </ul>
            {filtered && <p className="mt-3 text-xs text-[#475569]">Showing {shown.length} of {students.length} students.</p>}
          </>
        )}
      </section>

      <PracticeNote text="Interview scores come from an automated rubric (and AI evaluation, where shown). They are practice feedback, not a validated measure of a student's job readiness or employability." />
    </div>
  );
}

const STAT_TONES = {
  blue: { card: "from-[#F1F6FF] to-white", icon: "bg-[#DCE9FD] text-[#1668E3]" },
  green: { card: "from-[#EEFAF3] to-white", icon: "bg-[#D5F3E1] text-[#12925A]" },
  amber: { card: "from-[#FFF8EA] to-white", icon: "bg-[#FDEBC8] text-[#D97706]" },
  violet: { card: "from-[#F5F1FF] to-white", icon: "bg-[#E6DEFB] text-[#6D4AD6]" },
};

function Stat({ term, value, icon: Icon, tone, pill, suffix }) {
  const tones = STAT_TONES[tone] ?? STAT_TONES.blue;
  return (
    <div className={`flex items-center gap-4 rounded-2xl border border-[#E2E8F0] bg-gradient-to-br px-5 py-4 shadow-[0_4px_16px_rgba(15,42,74,.06)] ${tones.card}`}>
      <span className={`grid h-14 w-14 shrink-0 place-items-center rounded-full ${tones.icon}`} aria-hidden="true"><Icon size={26} /></span>
      <span className="min-w-0 flex-1">
        <dt className="text-sm font-semibold capitalize text-[#0F2A4A]">{term}</dt>
        <span className="mt-0.5 flex items-baseline gap-1.5">
          <dd className="text-[28px] font-extrabold leading-tight text-[#0F2A4A]">{value}</dd>
          {suffix && <span className="text-[28px] font-extrabold leading-tight text-[#0F2A4A]">{suffix}</span>}
        </span>
      </span>
      {pill && <span title={pill.title} className="shrink-0 self-end rounded-lg bg-[#CFF3DD] px-2.5 py-1 text-xs font-bold text-[#0B7A47]">{pill.text}</span>}
    </div>
  );
}

function FilterSelect({ label, icon: Icon, value, onChange, options }) {
  return (
    <label className="relative block">
      <span className="sr-only">{label}</span>
      <Icon size={16} className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-[#0F2A4A]" aria-hidden="true" />
      <select
        value={value}
        onChange={(e) => onChange(e.target.value)}
        className="h-11 max-w-[220px] cursor-pointer rounded-xl border border-[#DCE4EE] bg-white pl-10 pr-9 text-sm font-bold text-[#0F2A4A] focus:border-[#1668E3] focus:outline-none"
      >
        {options.map(([id, text]) => <option key={id} value={id}>{text}</option>)}
      </select>
    </label>
  );
}

function Avatar({ student }) {
  return (
    <span className="grid h-9 w-9 shrink-0 place-items-center rounded-full text-xs font-bold text-white" style={{ backgroundColor: avatarColor(student.studentId) }} aria-hidden="true">
      {initialsOf(student.name)}
    </span>
  );
}

const SCORE_TONES = {
  emerald: "bg-[#D9F5E5] text-[#0B7A47]",
  amber: "bg-[#FDEBC8] text-[#9A5B00]",
  red: "bg-[#FDE2E2] text-[#C81E1E]",
  slate: "bg-slate-100 text-slate-700",
};

function LatestScore({ score, hideEmpty = false }) {
  if (score === null || score === undefined) return hideEmpty ? null : <span className="text-slate-400">—</span>;
  const band = scoreBand(Number(score));
  return (
    <span title={band.label} className={`inline-flex whitespace-nowrap rounded-full px-3 py-1 text-[13px] font-bold ${SCORE_TONES[band.tone] ?? SCORE_TONES.slate}`}>
      {formatScore(Number(score))} / 100
    </span>
  );
}

function Change({ value }) {
  if (value === null || value === undefined) return <span className="text-xs text-slate-400">—</span>;
  const v = Number(value);
  const Icon = v > 0 ? ArrowUpRight : v < 0 ? ArrowDownRight : Minus;
  const tone = v > 0 ? "text-emerald-700" : v < 0 ? "text-red-700" : "text-slate-500";
  return (
    <span className={`inline-flex items-center gap-0.5 text-sm font-semibold ${tone}`} title="Latest completed interview compared with the one before">
      <Icon size={14} aria-hidden="true" /> {v > 0 ? "+" : ""}{formatScore(v)}
    </span>
  );
}

function ReviewState({ awaiting, completed }) {
  if (completed === 0) return <span className="text-sm text-[#475569]">Nothing to review</span>;
  return awaiting > 0
    ? <span className="inline-flex whitespace-nowrap rounded-full bg-[#FDEBA9] px-3 py-1 text-[13px] font-bold text-[#8A5A00]">{awaiting} to review</span>
    : <span className="inline-flex whitespace-nowrap rounded-full bg-[#D9F5E5] px-3 py-1 text-[13px] font-bold text-[#0B7A47]">All reviewed</span>;
}
