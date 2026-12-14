import { useState } from "react";
import { BookOpen, CalendarDays, ChevronDown, Clock, GraduationCap, Mail, MapPin, MessageCircle, Phone, Users } from "lucide-react";
import { formatDate, formatFee, formatMode, initials } from "../assistantFormat";

const shell = "overflow-hidden rounded-2xl border border-slate-200 bg-white text-slate-800 shadow-sm";
const cardTitle = "flex items-center gap-2 border-b border-slate-100 px-3.5 py-2.5 text-xs font-bold uppercase tracking-wide text-slate-500";
const primaryButton = "inline-flex min-h-9 flex-1 items-center justify-center rounded-xl bg-[var(--pa-primary)] px-3 py-2 text-xs font-bold text-[var(--pa-on-primary)] transition hover:opacity-90 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--pa-primary)]";
const ghostButton = "inline-flex min-h-9 flex-1 items-center justify-center rounded-xl border border-slate-300 bg-white px-3 py-2 text-xs font-bold text-slate-700 transition hover:bg-slate-50 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--pa-primary)]";

function Meta({ icon: Icon, children }) {
  if (!children) return null;
  return <span className="inline-flex items-center gap-1 text-xs text-slate-600"><Icon className="h-3.5 w-3.5 shrink-0 text-slate-400" aria-hidden="true" />{children}</span>;
}

/** View Details and Apply go to the institute's existing course list and application page. */
function CourseActions({ course, links }) {
  const details = links?.details?.(course);
  return (
    <div className="flex gap-2">
      {details ? <a href={details} onClick={(e) => links.onDetails?.(e, course)} className={ghostButton}>View details</a> : null}
      <a href={links?.apply?.(course) ?? "#"} onClick={(e) => links?.onApply?.(e, course)} className={primaryButton}>Apply</a>
    </div>
  );
}

function CourseCard({ course, links }) {
  return (
    <li className="space-y-2.5 p-3.5">
      <div className="flex items-start justify-between gap-3">
        <h4 className="min-w-0 text-sm font-bold leading-5 text-slate-900">{course.title}</h4>
        <span className="shrink-0 rounded-lg bg-slate-100 px-2 py-1 text-xs font-bold text-slate-900">{formatFee(course.fee)}</span>
      </div>
      {course.description ? <p className="text-xs leading-5 text-slate-600">{course.description}</p> : null}
      <div className="flex flex-wrap gap-x-3 gap-y-1">
        <Meta icon={Clock}>{course.duration}</Meta>
        <Meta icon={GraduationCap}>{course.level}</Meta>
        <Meta icon={CalendarDays}>{course.nextBatchStart ? `Next batch ${formatDate(course.nextBatchStart)}` : null}</Meta>
      </div>
      <CourseActions course={course} links={links} />
    </li>
  );
}

function CoursesCard({ card, links }) {
  return (
    <section className={shell} aria-label={card.title || "Courses"}>
      <h3 className={cardTitle}><BookOpen className="h-3.5 w-3.5" aria-hidden="true" />{card.title || "Courses"}</h3>
      <ul className="divide-y divide-slate-100">{(card.courses || []).map((c) => <CourseCard key={c.id} course={c} links={links} />)}</ul>
      {card.note ? <p className="border-t border-slate-100 px-3.5 py-2 text-xs text-slate-500">{card.note}</p> : null}
    </section>
  );
}

function FeesCard({ card, links }) {
  return (
    <section className={shell} aria-label={card.title || "Fees and duration"}>
      <h3 className={cardTitle}><Clock className="h-3.5 w-3.5" aria-hidden="true" />{card.title || "Fees & duration"}</h3>
      <table className="w-full text-left text-xs">
        <thead className="text-slate-500"><tr><th scope="col" className="px-3.5 py-2 font-semibold">Course</th><th scope="col" className="px-2 py-2 font-semibold">Duration</th><th scope="col" className="px-3.5 py-2 text-right font-semibold">Fee</th></tr></thead>
        <tbody className="divide-y divide-slate-100">
          {(card.courses || []).map((c) => (
            <tr key={c.id}>
              <th scope="row" className="px-3.5 py-2.5 font-semibold text-slate-900">
                {c.title}
                <a href={links?.apply?.(c) ?? "#"} onClick={(e) => links?.onApply?.(e, c)} className="mt-0.5 block text-[11px] font-bold text-[var(--pa-primary)] underline-offset-2 hover:underline">Apply</a>
              </th>
              <td className="px-2 py-2.5 align-top text-slate-600">{c.duration || "—"}</td>
              <td className="px-3.5 py-2.5 text-right align-top font-bold text-slate-900">{formatFee(c.fee)}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {card.note ? <p className="border-t border-slate-100 px-3.5 py-2 text-xs text-slate-500">{card.note}</p> : null}
    </section>
  );
}

function ComparisonCard({ card, links }) {
  const courses = card.courses || [];
  const rows = [
    ["Fee", (c) => formatFee(c.fee)],
    ["Duration", (c) => c.duration || "—"],
    ["Level", (c) => c.level || "—"],
    ["Next batch", (c) => (c.nextBatchStart ? formatDate(c.nextBatchStart) : "—")],
    ["Modules", (c) => (c.moduleCount != null ? String(c.moduleCount) : "—")],
  ];
  return (
    <section className={shell} aria-label={card.title || "Course comparison"}>
      <h3 className={cardTitle}><BookOpen className="h-3.5 w-3.5" aria-hidden="true" />{card.title || "Course comparison"}</h3>
      <div className="overflow-x-auto">
        <table className="w-full min-w-[20rem] text-left text-xs">
          <thead><tr><td className="px-3.5 py-2" />{courses.map((c) => <th key={c.id} scope="col" className="px-2 py-2 font-bold text-slate-900">{c.title}</th>)}</tr></thead>
          <tbody className="divide-y divide-slate-100">
            {rows.map(([label, value]) => (
              <tr key={label}><th scope="row" className="px-3.5 py-2 font-semibold text-slate-500">{label}</th>{courses.map((c) => <td key={c.id} className="px-2 py-2 text-slate-800">{value(c)}</td>)}</tr>
            ))}
            <tr><td className="px-3.5 py-2" />{courses.map((c) => (
              <td key={c.id} className="px-2 py-2"><a href={links?.apply?.(c) ?? "#"} onClick={(e) => links?.onApply?.(e, c)} className={primaryButton}>Apply</a></td>
            ))}</tr>
          </tbody>
        </table>
      </div>
    </section>
  );
}

function SyllabusCard({ card, links }) {
  const [open, setOpen] = useState(0);
  const course = card.courses?.[0];
  return (
    <section className={shell} aria-label={card.title || "Syllabus"}>
      <h3 className={cardTitle}><BookOpen className="h-3.5 w-3.5" aria-hidden="true" />{card.title || "Syllabus"}</h3>
      <ol className="divide-y divide-slate-100">
        {(card.modules || []).map((m, i) => {
          const expanded = open === i;
          const hasTopics = m.topics?.length > 0;
          return (
            <li key={`${i}-${m.name}`}>
              <button type="button" disabled={!hasTopics} aria-expanded={hasTopics ? expanded : undefined} onClick={() => setOpen(expanded ? -1 : i)}
                className="flex w-full items-center gap-2.5 px-3.5 py-2.5 text-left text-sm font-semibold text-slate-900 focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-[var(--pa-primary)]">
                <span className="grid h-6 w-6 shrink-0 place-items-center rounded-full bg-slate-100 text-[11px] font-bold text-slate-600">{i + 1}</span>
                <span className="min-w-0 flex-1">{m.name}</span>
                {hasTopics ? <ChevronDown className={`h-4 w-4 shrink-0 text-slate-400 transition-transform ${expanded ? "rotate-180" : ""}`} aria-hidden="true" /> : null}
              </button>
              {hasTopics && expanded ? <ul className="list-disc space-y-1 pb-3 pl-14 pr-3.5 text-xs leading-5 text-slate-600">{m.topics.map((t) => <li key={t}>{t}</li>)}</ul> : null}
            </li>
          );
        })}
      </ol>
      {course ? <div className="border-t border-slate-100 p-3.5"><CourseActions course={course} links={links} /></div> : null}
    </section>
  );
}

function MentorsCard({ card }) {
  return (
    <section className={shell} aria-label={card.title || "Mentors"}>
      <h3 className={cardTitle}><Users className="h-3.5 w-3.5" aria-hidden="true" />{card.title || "Mentors"}</h3>
      <ul className="divide-y divide-slate-100">
        {(card.mentors || []).map((m) => (
          <li key={m.name} className="flex gap-3 p-3.5">
            <span className="grid h-10 w-10 shrink-0 place-items-center rounded-full bg-[var(--pa-primary)] text-xs font-bold text-[var(--pa-on-primary)]" aria-hidden="true">{initials(m.name)}</span>
            <div className="min-w-0">
              <p className="text-sm font-bold text-slate-900">{m.name}</p>
              {m.title ? <p className="text-xs font-semibold text-slate-600">{m.title}</p> : null}
              {m.bio ? <p className="mt-1 text-xs leading-5 text-slate-600">{m.bio}</p> : null}
            </div>
          </li>
        ))}
      </ul>
    </section>
  );
}

function BatchesCard({ card, links }) {
  return (
    <section className={shell} aria-label={card.title || "Upcoming batches"}>
      <h3 className={cardTitle}><CalendarDays className="h-3.5 w-3.5" aria-hidden="true" />{card.title || "Upcoming batches"}</h3>
      <ul className="divide-y divide-slate-100">
        {(card.batches || []).map((b) => (
          <li key={b.id} className="flex items-center gap-3 p-3.5">
            <div className="min-w-0 flex-1">
              <p className="text-sm font-bold text-slate-900">{b.course}</p>
              <p className="text-xs text-slate-600">{b.name}</p>
              <p className="mt-1 flex flex-wrap gap-x-3 gap-y-1">
                <Meta icon={CalendarDays}>{`Starts ${formatDate(b.start)}`}</Meta>
                <Meta icon={MapPin}>{formatMode(b.mode)}</Meta>
                <Meta icon={Users}>{`${b.seatsLeft} seat${b.seatsLeft === 1 ? "" : "s"} left`}</Meta>
              </p>
            </div>
            <a href={links?.apply?.({ id: b.courseId, title: b.course }) ?? "#"} onClick={(e) => links?.onApply?.(e, { id: b.courseId, title: b.course })}
              className={`${primaryButton} max-w-20 flex-none`}>Apply</a>
          </li>
        ))}
      </ul>
    </section>
  );
}

const telHref = (phone) => `tel:${String(phone).replace(/[^\d+]/g, "")}`;

function ContactCard({ card }) {
  const c = card.contact || {};
  const empty = !c.phone && !c.email && !c.address && !c.whatsApp;
  return (
    <section className={shell} aria-label={card.title || "Contact"}>
      <h3 className={cardTitle}><Phone className="h-3.5 w-3.5" aria-hidden="true" />{card.title || "Contact"}</h3>
      <ul className="space-y-2 p-3.5 text-sm">
        {c.phone ? <li><a className="inline-flex items-center gap-2 font-semibold text-slate-900 hover:underline" href={telHref(c.phone)}><Phone className="h-4 w-4 text-slate-400" aria-hidden="true" />{c.phone}</a></li> : null}
        {c.whatsApp ? <li><a className="inline-flex items-center gap-2 font-semibold text-slate-900 hover:underline" href={`https://wa.me/${encodeURIComponent(c.whatsApp)}`} target="_blank" rel="noopener noreferrer"><MessageCircle className="h-4 w-4 text-slate-400" aria-hidden="true" />WhatsApp</a></li> : null}
        {c.email ? <li><a className="inline-flex items-center gap-2 break-all font-semibold text-slate-900 hover:underline" href={`mailto:${c.email}`}><Mail className="h-4 w-4 shrink-0 text-slate-400" aria-hidden="true" />{c.email}</a></li> : null}
        {c.address ? <li className="flex items-start gap-2 text-slate-700"><MapPin className="mt-0.5 h-4 w-4 shrink-0 text-slate-400" aria-hidden="true" />{c.address}</li> : null}
        {empty ? <li className="text-slate-600">This institute hasn&apos;t published its contact details here.</li> : null}
      </ul>
    </section>
  );
}

function CounselorCard({ onOpen }) {
  return (
    <section className={`${shell} flex items-center gap-3 p-3.5`} aria-label="Talk to a counselor">
      <span className="grid h-10 w-10 shrink-0 place-items-center rounded-full bg-[var(--pa-accent)] text-[var(--pa-on-accent)]" aria-hidden="true"><Phone className="h-4 w-4" /></span>
      <p className="min-w-0 flex-1 text-sm text-slate-700"><span className="block font-bold text-slate-900">Talk to a counselor</span>Leave your details for a call back.</p>
      <button type="button" onClick={onOpen} className={`${primaryButton} flex-none`}>Request a call</button>
    </section>
  );
}

const CARDS = { courses: CoursesCard, fees: FeesCard, comparison: ComparisonCard, syllabus: SyllabusCard, mentors: MentorsCard, batches: BatchesCard, contact: ContactCard };

/** Cards under an answer. Their content comes from the server (the institute's published data), never from the model. */
export default function AssistantCards({ cards, links, onCounselor }) {
  if (!cards?.length) return null;
  return (
    <div className="space-y-2.5">
      {cards.map((card, index) => {
        if (card.type === "counselor") return <CounselorCard key={index} onOpen={onCounselor} />;
        const Card = CARDS[card.type];
        return Card ? <Card key={index} card={card} links={links} /> : null;
      })}
    </div>
  );
}
