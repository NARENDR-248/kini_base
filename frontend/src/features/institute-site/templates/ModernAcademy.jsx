import { useEffect, useMemo, useRef, useState } from "react";
import {
  ArrowRight, ArrowUp, Award, BarChart3, BookOpen, Briefcase, CalendarDays, ChevronLeft, ChevronRight, Clock, Cloud, Code2,
  BrainCircuit, Coffee, CreditCard, Database, FlaskConical, GraduationCap, Layers, LayoutTemplate, LogIn, Mail, MapPin, Menu,
  MonitorPlay, Phone, Quote, Route, Server, ShieldCheck, Star, Terminal, UserCheck, Users, X,
} from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import { EnrollLink, LogoMark, PhotoCredit } from "./shared";
import { dateText, feeText, SAMPLE_PHOTOS, toDate } from "./siteFormat";
import { CONTACT_ID, ContactUsSection, GetInTouchBand } from "./ContactSections";
import { buildTracks, technologies, TRACKS, tracksOf } from "./modernAcademyData";

/**
 * Template 1, "Modern Academy": deep indigo and yellow, one long page (hero with floating facts, why choose us,
 * featured courses with track tabs, stats band, programs, batches, testimonials and mentors, footer).
 * Every course, fee, batch, count, mentor, testimonial and contact detail comes from `site`. Sections whose
 * data doesn't exist are left out rather than filled with invented content: no ratings, partner logos,
 * student counts or placement figures, because institutes don't publish them here.
 * Colours are written as var(--site-token, default) so an institute's Branding & Theme still applies.
 */

const COURSES_SHOWN = 10;
const FEW_SEATS = 5;

// Default palette (used when the institute has no custom theme).
const C = {
  ink: "text-[color:var(--site-text-primary,#0F1846)]",
  muted: "text-[color:var(--site-text-secondary,#5B6485)]",
  border: "border-[color:var(--site-border,#E5E8F2)]",
  deep: "bg-[color:var(--site-header-background,#0B1250)]",
  royal: "bg-[color:var(--site-primary,#1A2180)]",
  accentText: "text-[color:var(--site-accent,#FFC21A)]",
  accentBg: "bg-[color:var(--site-accent,#FFC21A)]",
};
const btnYellow = "inline-flex items-center justify-center gap-2 rounded-xl bg-[color:var(--site-button-background,#FFC21A)] px-6 py-3 text-[15px] font-bold text-[color:var(--site-button-text,#0B1250)] shadow-[0_10px_24px_-12px_rgba(255,194,26,0.9)] transition hover:bg-[color:var(--site-button-hover,#FFD457)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[color:var(--site-accent,#FFC21A)]/60 focus-visible:ring-offset-2";
const btnGhost = "inline-flex items-center justify-center gap-2 rounded-xl border border-white/40 px-6 py-3 text-[15px] font-semibold text-white transition hover:border-white hover:bg-white/10 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white/60";
const glass = "rounded-2xl border border-white/15 bg-white/[0.08] text-white shadow-[0_24px_50px_-24px_rgba(0,0,0,0.6)] backdrop-blur-md";

const CATEGORY_ICON = { dev: Code2, data: Database, infra: Cloud };
// One icon per career track (see modernAcademyData.js TRACKS), so the program cards are told apart at a glance.
const TRACK_ICON = { "full-stack": Layers, frontend: LayoutTemplate, python: Terminal, java: Coffee, dotnet: Server, testing: FlaskConical, "data-ai": BrainCircuit, devops: Cloud, cyber: ShieldCheck };
const TRACK_TINT = ["#EEF0FF", "#FFF6DB", "#E9F7F1", "#FDEDEF", "#EAF4FF"];
const isOnline = (mode) => /online/i.test(mode || "");
const plural = (n, one, many) => `${n} ${n === 1 ? one : many}`;
const initialsOf = (name) => name.split(/\s+/).filter(Boolean).slice(0, 2).map((w) => w[0]).join("").toUpperCase();
const todayStart = () => { const d = new Date(); d.setHours(0, 0, 0, 0); return d; };
const reducedMotion = () => window.matchMedia?.("(prefers-reduced-motion: reduce)").matches;
const scrollToId = (id) => document.getElementById(id)?.scrollIntoView({ behavior: reducedMotion() ? "auto" : "smooth", block: "start" });
const phoneHref = (phone) => `tel:${phone.replace(/[^\d+]/g, "")}`;

const KEYFRAMES = `
@keyframes ma-float { 0%,100% { transform: translateY(0) } 50% { transform: translateY(-8px) } }
.ma-float { animation: ma-float 6s ease-in-out infinite }
.ma-float-slow { animation: ma-float 8s ease-in-out infinite }
.ma-reveal { opacity: 0; transform: translateY(16px); transition: opacity .6s ease, transform .6s ease }
.ma-reveal[data-shown="true"] { opacity: 1; transform: none }
@media (prefers-reduced-motion: reduce) { .ma-float, .ma-float-slow { animation: none } .ma-reveal { opacity: 1; transform: none; transition: none } }
`;

/** Fades content in once it scrolls into view. Visible at once without IntersectionObserver or with reduced motion. */
function Reveal({ as: Tag = "div", className = "", children, ...rest }) {
  const ref = useRef(null);
  const [shown, setShown] = useState(() => typeof IntersectionObserver === "undefined");
  useEffect(() => {
    if (shown || !ref.current) return undefined;
    const io = new IntersectionObserver(([e]) => { if (e.isIntersecting) { setShown(true); io.disconnect(); } }, { rootMargin: "0px 0px -8% 0px" });
    io.observe(ref.current);
    return () => io.disconnect();
  }, [shown]);
  return <Tag ref={ref} data-shown={shown} className={`ma-reveal ${className}`} {...rest}>{children}</Tag>;
}

/** Centered section title with the short accent rules either side, as in the design. */
function SectionTitle({ title, text, light = false }) {
  const rule = <span aria-hidden="true" className={`hidden h-px w-10 sm:block ${light ? "bg-white/40" : "bg-[color:var(--site-primary,#1A2180)]/40"}`} />;
  return (
    <Reveal className="text-center">
      <h2 className={`flex items-center justify-center gap-4 text-[1.75rem] font-extrabold tracking-tight sm:text-[2.1rem] ${light ? "text-white" : C.ink}`}>{rule}{title}{rule}</h2>
      {text && <p className={`mx-auto mt-3 max-w-[42rem] text-[15px] leading-relaxed sm:text-base ${light ? "text-white/70" : C.muted}`}>{text}</p>}
    </Reveal>
  );
}

const Wrap = ({ className = "", children }) => <div className={`mx-auto w-full max-w-7xl px-5 sm:px-8 ${className}`}>{children}</div>;

// ======================================================================================================

export default function ModernAcademy({ site, links }) {
  const { institute: org, courses, mentors, admissions } = site;
  const testimonials = site.testimonials || [];
  const today = todayStart();
  // "Upcoming" = not started yet; the API already leaves out ended and full batches.
  const batches = site.batches.filter((b) => toDate(b.start) >= today);
  const tracks = useMemo(() => buildTracks(courses), [courses]);
  const [track, setTrack] = useState(null); // course tab: null = all courses
  const [openCourse, setOpenCourse] = useState(null);

  // The institute's own banner when it has one; otherwise a credited photo of students studying.
  const photo = site.banner ?? SAMPLE_PHOTOS.readingHall;
  const photoCredit = site.banner ? null : SAMPLE_PHOTOS.readingHall.credit;
  const contactHref = site.contact ? `#${CONTACT_ID}` : "#contact";

  const batchesFor = (course) => batches.filter((b) => (b.courseId != null ? b.courseId === course.id : b.course === course.title));
  const showTrack = (id) => { setTrack(id); requestAnimationFrame(() => scrollToId("courses")); };

  const nav = [
    { href: "#top", label: "Home" },
    { href: "#courses", label: "Courses" },
    tracks.length > 0 && { href: "#programs", label: "Programs" },
    batches.length > 0 && { href: "#batches", label: "Batches" },
    { href: "#about", label: "About Us" },
    { href: contactHref, label: "Contact" },
  ].filter(Boolean);

  return (
    <div id="top" className={`min-h-screen bg-[color:var(--site-background,#F5F6FB)] font-sans ${C.ink} antialiased`}>
      <style>{KEYFRAMES}</style>
      <Header org={org} nav={nav} />
      <Hero org={org} courses={courses} batches={batches} mentors={mentors} photo={photo} contactHref={contactHref} />
      <FactStrip org={org} batches={batches} admissions={admissions} />
      <WhyChooseUs org={org} />
      <FeaturedCourses courses={courses} tracks={tracks} track={track} setTrack={setTrack} batchesFor={batchesFor} links={links} onOpen={setOpenCourse} />
      <StatsBand courses={courses} batches={batches} mentors={mentors} tracks={tracks} />
      <Programs org={org} tracks={tracks} showTrack={showTrack} />
      {batches.length > 0 && <Batches batches={batches} admissions={admissions} />}
      <Community org={org} testimonials={testimonials} mentors={mentors} />
      <GetInTouchBand data={site.getInTouch} hasContact={Boolean(site.contact)} />
      <ContactUsSection contact={site.contact} links={links} />
      <Footer org={org} courses={courses} tracks={tracks} nav={nav} links={links} showTrack={showTrack} photoCredit={photoCredit} />
      <FloatingContact org={org} />
      {openCourse && <CourseDialog course={openCourse} batches={batchesFor(openCourse)} links={links} onClose={() => setOpenCourse(null)} />}
    </div>
  );
}

// ---------------------------------------------- Header ----------------------------------------------

function Brand({ org, size = "h-11" }) {
  return (
    <span className="flex min-w-0 items-center gap-3">
      <LogoMark institute={org} className={`grid ${size} aspect-square shrink-0 place-items-center rounded-xl ${C.accentBg} text-sm font-extrabold text-[color:var(--site-button-text,#0B1250)]`} imgClassName={`${size} w-auto rounded-lg bg-white p-1`} />
      <span className="min-w-0 leading-tight">
        <span className="block truncate text-lg font-extrabold uppercase tracking-wide">{org.name}</span>
        {org.city && <span className={`block truncate text-[11px] font-bold uppercase tracking-[0.2em] ${C.accentText}`}>{org.city}</span>}
      </span>
    </span>
  );
}

function Header({ org, nav }) {
  const [open, setOpen] = useState(false);
  return (
    // Sticky under the draft-preview bar when there is one (it sets --site-top).
    <header className={`sticky z-40 border-b border-white/10 bg-[color:var(--site-header-background,#0B1250)]/95 text-white backdrop-blur`} style={{ top: "var(--site-top, 0px)" }}>
      <Wrap className="flex h-[76px] items-center gap-6">
        <a href="#top" className="min-w-0" aria-label={`${org.name} home`}><Brand org={org} /></a>
        <nav aria-label="Main" className="ml-auto hidden items-center gap-8 text-[15px] font-medium text-white/80 lg:flex">
          {nav.map((n, i) => (
            <a key={n.href} href={n.href} className={`relative py-2 transition hover:text-white ${i === 0 ? "text-white after:absolute after:inset-x-0 after:-bottom-0.5 after:h-0.5 after:rounded after:bg-[color:var(--site-accent,#FFC21A)]" : ""}`}>{n.label}</a>
          ))}
        </nav>
        <a href={ROUTES.AUTH.LOGIN} className="ml-auto hidden items-center gap-2 text-[15px] font-semibold text-white/85 hover:text-white sm:inline-flex lg:ml-0"><LogIn size={17} aria-hidden="true" /> Login</a>
        <a href="#courses" className="hidden items-center justify-center gap-2 whitespace-nowrap rounded-xl bg-[color:var(--site-button-background,#FFC21A)] px-5 py-2.5 text-[15px] font-bold text-[color:var(--site-button-text,#0B1250)] transition hover:bg-[color:var(--site-button-hover,#FFD457)] sm:inline-flex">Enroll Now <ArrowRight size={17} aria-hidden="true" /></a>
        <button type="button" onClick={() => setOpen((o) => !o)} aria-expanded={open} aria-controls="site-menu" aria-label={open ? "Close menu" : "Open menu"}
          className="ml-auto grid h-11 w-11 place-items-center rounded-xl border border-white/20 sm:ml-0 lg:hidden">
          {open ? <X size={20} /> : <Menu size={20} />}
        </button>
      </Wrap>
      {open && (
        <nav id="site-menu" aria-label="Main" className={`border-t border-white/10 ${C.deep} px-5 pb-6 pt-2 lg:hidden`}>
          {nav.map((n) => <a key={n.href} href={n.href} onClick={() => setOpen(false)} className="block rounded-lg px-2 py-3 text-[15px] font-medium text-white/85 hover:bg-white/5">{n.label}</a>)}
          <div className="mt-3 grid grid-cols-2 gap-3">
            <a href={ROUTES.AUTH.LOGIN} className={btnGhost}>Login</a>
            <a href="#courses" onClick={() => setOpen(false)} className={btnYellow}>Enroll Now</a>
          </div>
        </nav>
      )}
    </header>
  );
}

// ---------------------------------------------- Hero ----------------------------------------------

function FloatCard({ icon: Icon, value, label, className = "", slow = false, desktopOnly = false }) {
  return (
    <div className={`${slow ? "ma-float-slow" : "ma-float"} ${glass} absolute ${desktopOnly ? "hidden sm:flex" : "flex"} items-center gap-3 px-4 py-3 ${className}`}>
      <span className={`grid h-11 w-11 shrink-0 place-items-center rounded-xl ${C.accentBg} text-[color:var(--site-button-text,#0B1250)]`}><Icon size={20} aria-hidden="true" /></span>
      <span className="min-w-0">
        <span className="block truncate text-xl font-extrabold leading-tight">{value}</span>
        <span className="block truncate text-xs text-white/75">{label}</span>
      </span>
    </div>
  );
}

function Hero({ org, courses, batches, mentors, photo, contactHref }) {
  const next = batches[0];
  const seats = batches.reduce((n, b) => n + (b.seatsLeft || 0), 0);
  const badge = next ? `Admissions open · next batch ${dateText(next.start)}` : org.city ? `Training institute in ${org.city}` : "Admissions open";
  return (
    <section className={`relative overflow-hidden ${C.deep} text-white`}>
      <div aria-hidden="true" className="pointer-events-none absolute inset-0" style={{ background: "radial-gradient(60% 70% at 78% 40%, rgba(80,96,255,0.35), transparent 70%), radial-gradient(40% 50% at 10% 90%, rgba(60,70,220,0.35), transparent 70%)" }} />
      <div aria-hidden="true" className="pointer-events-none absolute inset-0 opacity-[0.08]" style={{ backgroundImage: "radial-gradient(circle at 1px 1px, #fff 1px, transparent 0)", backgroundSize: "26px 26px" }} />
      <svg aria-hidden="true" className="pointer-events-none absolute inset-x-0 bottom-0 h-48 w-full opacity-30" viewBox="0 0 1440 200" preserveAspectRatio="none" fill="none">
        {[0, 18, 36, 54].map((o) => <path key={o} d={`M0 ${140 - o} C 360 ${60 - o}, 720 ${200 - o}, 1080 ${110 - o} S 1440 ${90 - o}, 1440 ${90 - o}`} stroke="#7C8CFF" strokeWidth="1" />)}
      </svg>
      <Wrap className="relative grid items-center gap-14 pb-28 pt-14 lg:grid-cols-[1.05fr_1fr] lg:gap-8 lg:pb-32 lg:pt-16">
        <Reveal>
          <p className="inline-flex max-w-full items-center gap-2 rounded-full border border-[color:var(--site-accent,#FFC21A)]/60 bg-white/5 px-4 py-1.5 text-xs font-semibold text-white sm:text-sm">
            <Star size={14} className={`shrink-0 fill-current ${C.accentText}`} aria-hidden="true" /><span className="truncate">{badge}</span>
          </p>
          <h1 className="mt-7 text-[2.5rem] font-extrabold leading-[1.08] tracking-tight sm:text-6xl lg:text-[4rem]">
            {org.ownTagline || <>Empowering Skills.<br /><span className={C.accentText}>Building Future</span><br />Leaders.</>}
          </h1>
          <p className="mt-6 max-w-[36rem] text-base leading-relaxed text-white/75 sm:text-lg">
            {org.ownTagline && org.tagline !== org.ownTagline ? org.tagline : `Industry-focused training programs at ${org.name} to equip you with the skills, experience and confidence to excel in your career.`}
          </p>
          <div className="mt-9 flex flex-col gap-3 sm:flex-row">
            <a href="#courses" className={btnYellow}>Explore Courses <ArrowRight size={18} aria-hidden="true" /></a>
            <a href={contactHref} className={btnGhost}>Talk to Us <ArrowRight size={18} aria-hidden="true" /></a>
          </div>
          {mentors.length > 0 && (
            <div className="mt-9 flex items-center gap-4">
              <span className="flex -space-x-3" aria-hidden="true">
                {mentors.slice(0, 4).map((m, i) => (
                  <span key={`${m.name}-${i}`} className="grid h-10 w-10 place-items-center rounded-full border-2 border-[color:var(--site-header-background,#0B1250)] bg-white text-xs font-bold text-[color:var(--site-primary,#1A2180)]">{initialsOf(m.name)}</span>
                ))}
              </span>
              <p className="text-sm leading-snug"><span className="block font-bold">{plural(mentors.length, "mentor", "mentors")}</span><span className="text-white/65">guide every batch</span></p>
            </div>
          )}
        </Reveal>

        <div className="relative mx-auto w-full max-w-[500px] pb-6 sm:pb-0">
          <div aria-hidden="true" className="absolute inset-[6%] rounded-full blur-3xl" style={{ background: "rgba(255,194,26,0.35)" }} />
          <div aria-hidden="true" className={`absolute inset-[4%] rounded-full ${C.accentBg}`} />
          <div className="relative mx-auto aspect-square w-[84%] overflow-hidden rounded-full border-[8px] border-[color:var(--site-accent,#FFC21A)] shadow-[0_30px_70px_-30px_rgba(0,0,0,0.8)]">
            <img src={photo.src} width={photo.width} height={photo.height} alt={photo.alt} className="h-full w-full object-cover" />
          </div>
          {courses.length > 0 && <FloatCard icon={BookOpen} value={courses.length} label={courses.length === 1 ? "Program open" : "Programs open"} className="-left-2 top-[6%] sm:-left-10" />}
          {mentors.length > 0 && <FloatCard icon={UserCheck} value={mentors.length} label={mentors.length === 1 ? "Expert mentor" : "Expert mentors"} slow desktopOnly className="-right-2 top-[30%] sm:-right-8" />}
          {next && (
            <div className={`ma-float-slow ${glass} absolute -left-1 bottom-[4%] max-w-[240px] px-4 py-3 sm:-left-8`}>
              <p className="flex items-center gap-2 text-[11px] font-bold uppercase tracking-wider text-white/70">
                {isOnline(next.mode) && <span className="h-2 w-2 rounded-full bg-emerald-400" aria-hidden="true" />}Next batch{next.mode ? ` · ${next.mode}` : ""}
              </p>
              <p className="mt-1 truncate font-bold">{next.course}</p>
              <p className="mt-0.5 flex items-center gap-1.5 text-sm text-white/75"><CalendarDays size={14} aria-hidden="true" /> {dateText(next.start)}</p>
            </div>
          )}
          {seats > 0 && <FloatCard icon={Users} value={seats} label="Open seats" desktopOnly className="-right-1 bottom-[10%] sm:-right-6" />}
        </div>
      </Wrap>
    </section>
  );
}

/** White strip over the hero's lower edge: plain facts about studying here (no partner logos, which aren't published). */
function FactStrip({ org, batches, admissions }) {
  const modes = [...new Set(batches.map((b) => b.mode).filter(Boolean))];
  const facts = [
    modes.length > 0 && { Icon: MonitorPlay, title: modes.join(" & "), text: "Learning modes" },
    org.city && { Icon: MapPin, title: org.city, text: "Campus" },
    admissions.length > 0 && { Icon: ShieldCheck, title: "Apply online", text: "No account needed" },
    admissions.length > 0 && { Icon: CreditCard, title: "Pay by UPI", text: "Straight to the institute" },
    batches.length > 0 && { Icon: CalendarDays, title: plural(batches.length, "batch", "batches"), text: "Starting soon" },
  ].filter(Boolean).slice(0, 5);
  if (facts.length === 0) return null;
  return (
    <Wrap className="relative z-10 -mt-14">
      <Reveal as="ul" className={`grid gap-y-5 rounded-2xl border ${C.border} bg-white px-6 py-5 shadow-[0_24px_50px_-30px_rgba(11,18,80,0.45)] sm:grid-cols-2 lg:flex lg:items-center lg:justify-between lg:divide-x lg:divide-[color:var(--site-border,#E5E8F2)] lg:px-2`}>
        {facts.map((f) => (
          <li key={f.text} className="flex items-center gap-3 lg:flex-1 lg:justify-center lg:px-5">
            <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-[color:var(--site-primary,#1A2180)]/[0.08] text-[color:var(--site-primary,#1A2180)]"><f.Icon size={19} aria-hidden="true" /></span>
            <span className="min-w-0 leading-tight"><span className="block truncate font-bold">{f.title}</span><span className={`block truncate text-[13px] ${C.muted}`}>{f.text}</span></span>
          </li>
        ))}
      </Reveal>
    </Wrap>
  );
}

// ---------------------------------------------- Why choose us ----------------------------------------------

const BENEFITS = [
  { title: "Expert Trainers", text: "Learn from instructors who explain the why, not just the how.", Icon: GraduationCap },
  { title: "Skill Assessments", text: "Check what you've learned as you go, with feedback.", Icon: Award },
  { title: "Hands-on Projects", text: "Practise every concept on practical, real-world work.", Icon: Code2 },
  { title: "Career Preparation", text: "Resume, portfolio and interview preparation.", Icon: Briefcase },
  { title: "Mentor Guidance", text: "Get help when you're stuck and feedback on your progress.", Icon: UserCheck },
  { title: "Flexible Learning", text: "Choose the batch and learning mode that fits your day.", Icon: Clock },
];

function WhyChooseUs({ org }) {
  return (
    <section id="about" className="scroll-mt-24 pb-16 pt-16 lg:pb-20 lg:pt-20">
      <Wrap>
        <SectionTitle title="Why Choose Us?" text={org.about || `What learning at ${org.name} looks like.`} />
        <div className="mt-10 grid grid-cols-2 gap-4 md:grid-cols-3 xl:grid-cols-6">
          {BENEFITS.map((b, i) => (
            <Reveal key={b.title} className={`flex flex-col items-center rounded-2xl border ${C.border} bg-white px-4 py-6 text-center shadow-[0_14px_30px_-26px_rgba(11,18,80,0.6)] transition hover:-translate-y-1 hover:shadow-[0_24px_40px_-26px_rgba(11,18,80,0.6)] motion-reduce:hover:translate-y-0`} style={{ transitionDelay: `${(i % 6) * 60}ms` }}>
              <span className={`grid h-14 w-14 place-items-center rounded-full ${i % 2 === 0 ? `${C.royal} text-white` : `${C.accentBg} text-[color:var(--site-button-text,#0B1250)]`}`}><b.Icon size={24} aria-hidden="true" /></span>
              <p className="mt-4 font-bold">{b.title}</p>
              <p className={`mt-1.5 text-[13px] leading-relaxed ${C.muted}`}>{b.text}</p>
            </Reveal>
          ))}
        </div>
      </Wrap>
    </section>
  );
}

// ---------------------------------------------- Featured courses ----------------------------------------------

function CourseMedia({ course, className = "" }) {
  const category = TRACKS.find((t) => t.id === tracksOf(course)[0]);
  const Icon = TRACK_ICON[category?.id] ?? CATEGORY_ICON[category?.category ?? "dev"];
  return course.posterUrl
    ? <img src={course.posterUrl} alt="" loading="lazy" className={`h-full w-full object-cover ${className}`} />
    : (
      <div className={`relative grid h-full w-full place-items-center overflow-hidden ${C.deep} ${className}`}>
        <div aria-hidden="true" className="absolute inset-0" style={{ background: "radial-gradient(70% 90% at 75% 20%, rgba(90,110,255,0.55), transparent 70%)" }} />
        <div aria-hidden="true" className="absolute inset-0 opacity-[0.12]" style={{ backgroundImage: "radial-gradient(circle at 1px 1px, #fff 1px, transparent 0)", backgroundSize: "16px 16px" }} />
        <span className="relative flex flex-col items-center gap-2 px-4 text-center">
          <Icon size={34} className={C.accentText} aria-hidden="true" />
          {category && <span className="text-[11px] font-bold uppercase tracking-[0.16em] text-white/70">{category.title}</span>}
        </span>
      </div>
    );
}

/** A label from real batch data only: few seats left, or admissions open. */
function courseBadge(list) {
  if (list.some((b) => b.seatsLeft <= FEW_SEATS)) return { text: "Few seats", className: "bg-[#E8590C] text-white" };
  if (list.length > 0) return { text: "Admissions open", className: "bg-emerald-500 text-white" };
  return null;
}

function FeaturedCourses({ courses, tracks, track, setTrack, batchesFor, links, onOpen }) {
  const [all, setAll] = useState(false);
  const tabs = tracks.slice(0, 6);
  const list = track ? courses.filter((c) => tracksOf(c).includes(track)) : courses;
  const shown = all ? list : list.slice(0, COURSES_SHOWN);
  const tab = (on) => `whitespace-nowrap rounded-lg border px-4 py-2 text-[13px] font-semibold transition ${on ? `border-transparent ${C.royal} text-white` : `${C.border} bg-white ${C.muted} hover:border-[color:var(--site-primary,#1A2180)]/40 hover:text-[color:var(--site-text-primary,#0F1846)]`}`;

  return (
    <section id="courses" className="scroll-mt-24 pb-16 lg:pb-20">
      <Wrap>
        <Reveal className="flex flex-wrap items-center gap-x-6 gap-y-4">
          <h2 className="flex items-center gap-4 text-[1.75rem] font-extrabold tracking-tight sm:text-[2.1rem]">Featured Courses<span aria-hidden="true" className="hidden h-px w-12 bg-[color:var(--site-primary,#1A2180)]/40 sm:block" /></h2>
          {tabs.length > 0 && (
            <div role="group" aria-label="Filter courses by track" className="order-last -mx-1 flex w-full gap-2 overflow-x-auto px-1 pb-1 [scrollbar-width:none] lg:order-none lg:w-auto lg:min-w-0 lg:flex-1 [&::-webkit-scrollbar]:hidden">
              <button type="button" aria-pressed={!track} onClick={() => setTrack(null)} className={tab(!track)}>All Courses</button>
              {tabs.map((t) => <button key={t.id} type="button" aria-pressed={track === t.id} onClick={() => setTrack(t.id)} className={tab(track === t.id)}>{t.title}</button>)}
            </div>
          )}
          {list.length > COURSES_SHOWN && (
            <button type="button" onClick={() => setAll((v) => !v)} aria-expanded={all} className="ml-auto inline-flex items-center gap-1.5 text-sm font-bold text-[color:var(--site-link-color,#1A2180)] hover:underline">
              {all ? "Show fewer" : <>View All Courses ({list.length}) <ArrowRight size={16} aria-hidden="true" /></>}
            </button>
          )}
        </Reveal>

        {courses.length === 0
          ? <p className={`mt-8 rounded-2xl border ${C.border} bg-white p-8 ${C.muted}`}>New courses will be announced soon.</p>
          : list.length === 0
            ? <p className={`mt-8 rounded-2xl border ${C.border} bg-white p-8 ${C.muted}`}>No course in this track yet. <button type="button" onClick={() => setTrack(null)} className="font-semibold text-[color:var(--site-link-color,#1A2180)] underline">See all courses</button></p>
            : (
              <div className="mt-8 grid gap-5 sm:grid-cols-2 lg:grid-cols-4 xl:grid-cols-5">
                {shown.map((c) => {
                  const own = batchesFor(c);
                  const badge = courseBadge(own);
                  return (
                    <article key={c.id} className={`group flex h-full flex-col overflow-hidden rounded-2xl border ${C.border} bg-white shadow-[0_14px_30px_-26px_rgba(11,18,80,0.6)] transition duration-300 hover:-translate-y-1 hover:shadow-[0_26px_44px_-28px_rgba(11,18,80,0.7)] motion-reduce:hover:translate-y-0`}>
                      <button type="button" onClick={() => onOpen(c)} className="relative block aspect-[16/10] overflow-hidden text-left" aria-label={`${c.title}: view details`}>
                        <CourseMedia course={c} className="transition duration-500 group-hover:scale-[1.04] motion-reduce:group-hover:scale-100" />
                        {badge && <span className={`absolute left-3 top-3 rounded-md px-2.5 py-1 text-[10px] font-extrabold uppercase tracking-wider ${badge.className}`}>{badge.text}</span>}
                      </button>
                      <div className="flex flex-1 flex-col p-4">
                        <h3 className="text-[15px] font-bold leading-snug"><button type="button" onClick={() => onOpen(c)} className="text-left hover:text-[color:var(--site-link-color,#1A2180)]">{c.title}</button></h3>
                        <ul className={`mt-3 flex flex-wrap gap-x-3 gap-y-1.5 text-[12.5px] ${C.muted}`}>
                          {c.duration && <li className="flex items-center gap-1.5"><Clock size={13} className="shrink-0" aria-hidden="true" />{c.duration}</li>}
                          {c.level && <li className="flex items-center gap-1.5"><BarChart3 size={13} className="shrink-0" aria-hidden="true" />{c.level}</li>}
                          {own.length > 0 && <li className="flex w-full min-w-0 items-center gap-1.5"><CalendarDays size={13} className="shrink-0" aria-hidden="true" /><span className="truncate">Next batch {dateText(own[0].start)}</span></li>}
                        </ul>
                        <div className="min-h-3 flex-1" aria-hidden="true" />
                        <p className="mt-3 text-lg font-extrabold tabular-nums">{feeText(c.fee)}</p>
                        <EnrollLink course={c} links={links} className={`${btnYellow} mt-3 w-full px-4 py-2.5 text-sm`}>Enroll Now <ArrowRight size={16} aria-hidden="true" /></EnrollLink>
                      </div>
                    </article>
                  );
                })}
              </div>
            )}
      </Wrap>
    </section>
  );
}

function CourseDialog({ course, batches, links, onClose }) {
  const ref = useRef(null);
  // Open once. No close() on cleanup: it would fire "close" (and onClose) during StrictMode's
  // double effect run; the element is removed with the component anyway.
  useEffect(() => {
    const d = ref.current;
    if (d && !d.open) d.showModal?.();
  }, []);
  const tech = technologies(course, 8);
  return (
    <dialog ref={ref} onClose={onClose} onClick={(e) => { if (e.target === ref.current) onClose(); }} aria-labelledby="course-dialog-title"
      className={`m-auto w-[min(640px,calc(100vw-2rem))] overflow-hidden rounded-[24px] border-0 p-0 ${C.ink} shadow-2xl backdrop:bg-[color:var(--site-header-background,#0B1250)]/60`}>
      <div className="relative aspect-[21/9]"><CourseMedia course={course} /></div>
      <button type="button" onClick={onClose} aria-label="Close" className={`absolute right-4 top-4 grid h-10 w-10 place-items-center rounded-full bg-white/90 ${C.ink} hover:bg-white`}><X size={18} /></button>
      <div className="max-h-[50vh] overflow-y-auto p-6 sm:p-8">
        <div className="flex flex-wrap gap-2 text-xs font-semibold">
          {course.level && <span className="rounded-full bg-[color:var(--site-accent,#FFC21A)]/20 px-3 py-1 text-[#7A5600]">{course.level}</span>}
          {course.duration && <span className={`inline-flex items-center gap-1.5 rounded-full bg-[color:var(--site-background,#F5F6FB)] px-3 py-1 ${C.muted}`}><Clock size={13} aria-hidden="true" /> {course.duration}</span>}
        </div>
        <h3 id="course-dialog-title" className="mt-3 text-2xl font-bold">{course.title}</h3>
        {course.description && <p className={`mt-3 whitespace-pre-line text-[15px] leading-relaxed ${C.muted}`}>{course.description}</p>}
        {tech.length > 0 && <ul className="mt-4 flex flex-wrap gap-1.5">{tech.map((t) => <li key={t} className={`rounded-md border ${C.border} px-2 py-0.5 text-xs font-medium`}>{t}</li>)}</ul>}
        <p className={`mt-6 text-sm font-bold uppercase tracking-[0.14em] ${C.muted}`}>Upcoming batches</p>
        {batches.length === 0
          ? <p className={`mt-2 text-[15px] ${C.muted}`}>New batches will be announced soon. You can still apply now.</p>
          : <ul className={`mt-2 divide-y divide-[color:var(--site-border,#E5E8F2)] rounded-xl border ${C.border}`}>
              {batches.map((b) => (
                <li key={b.id} className="flex flex-wrap items-center justify-between gap-2 px-4 py-3 text-[15px]">
                  <span><strong>{dateText(b.start)}</strong>{b.mode && <span className={C.muted}> · {b.mode}</span>}{b.timing && <span className={`block text-sm ${C.muted}`}>{b.timing}</span>}</span>
                  <span className={`text-sm font-semibold ${b.seatsLeft <= FEW_SEATS ? "text-[#b45309]" : ""}`}>{plural(b.seatsLeft, "seat", "seats")} left</span>
                </li>
              ))}
            </ul>}
      </div>
      <div className={`flex flex-wrap items-center justify-between gap-4 border-t ${C.border} bg-[color:var(--site-background,#F5F6FB)] px-6 py-5 sm:px-8`}>
        <p><span className={`block text-xs font-medium uppercase tracking-wider ${C.muted}`}>Course fee</span><span className="text-2xl font-bold tabular-nums">{feeText(course.fee)}</span></p>
        <EnrollLink course={course} links={links} className={btnYellow}>Enroll Now <ArrowRight size={17} aria-hidden="true" /></EnrollLink>
      </div>
    </dialog>
  );
}

// ---------------------------------------------- Stats band ----------------------------------------------

function StatsBand({ courses, batches, mentors, tracks }) {
  // Only numbers the site really has. Student counts and placement figures aren't published, so none are shown.
  const seats = batches.reduce((n, b) => n + (b.seatsLeft || 0), 0);
  const items = [
    courses.length > 0 && { value: courses.length, label: courses.length === 1 ? "Course available" : "Courses available", Icon: BookOpen },
    batches.length > 0 && { value: batches.length, label: batches.length === 1 ? "Upcoming batch" : "Upcoming batches", Icon: CalendarDays },
    mentors.length > 0 && { value: mentors.length, label: mentors.length === 1 ? "Expert mentor" : "Expert mentors", Icon: GraduationCap },
    seats > 0 && { value: seats, label: "Open seats", Icon: Users },
    tracks.length > 0 && { value: tracks.length, label: tracks.length === 1 ? "Career track" : "Career tracks", Icon: Route },
  ].filter(Boolean).slice(0, 4);
  if (items.length === 0) return null;
  return (
    <section aria-label="At a glance" className={`relative overflow-hidden ${C.royal} text-white`}>
      <div aria-hidden="true" className="pointer-events-none absolute inset-0" style={{ background: "radial-gradient(50% 120% at 85% 50%, rgba(120,140,255,0.35), transparent 70%)" }} />
      <Wrap className="relative">
        <dl className={`grid gap-y-8 py-10 ${items.length >= 4 ? "grid-cols-2 lg:grid-cols-4" : items.length === 3 ? "sm:grid-cols-3" : items.length === 2 ? "grid-cols-2" : ""} lg:divide-x lg:divide-white/15`}>
          {items.map((s) => (
            <Reveal key={s.label} className="flex items-center justify-center gap-4 px-4">
              <s.Icon size={38} className="shrink-0 text-white/90" strokeWidth={1.6} aria-hidden="true" />
              <div className="flex flex-col-reverse">
                <dt className="text-sm text-white/75">{s.label}</dt>
                <dd className={`text-3xl font-extrabold tabular-nums sm:text-[2.2rem] ${C.accentText}`}>{s.value}</dd>
              </div>
            </Reveal>
          ))}
        </dl>
      </Wrap>
    </section>
  );
}

// ---------------------------------------------- Programs (career tracks) ----------------------------------------------

function Programs({ org, tracks, showTrack }) {
  const shown = tracks.slice(0, 5);
  return (
    <section id="programs" className="scroll-mt-24 py-16 lg:py-20">
      <Wrap>
        {shown.length > 0 && <SectionTitle title="Our Programs" text="Each program groups the courses that lead toward one career." />}
        <div className={`grid gap-5 ${shown.length > 0 ? "mt-10 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-[repeat(5,minmax(0,1fr))_1.25fr]" : ""}`}>
          {shown.map((t, i) => {
            const Icon = TRACK_ICON[t.id] ?? CATEGORY_ICON[t.category] ?? Layers;
            return (
              <Reveal key={t.id} className={`flex flex-col overflow-hidden rounded-2xl border ${C.border} bg-white shadow-[0_14px_30px_-26px_rgba(11,18,80,0.6)]`} style={{ transitionDelay: `${i * 60}ms` }}>
                <div className="relative grid h-28 place-items-center overflow-hidden" style={{ background: TRACK_TINT[i % TRACK_TINT.length] }}>
                  <span aria-hidden="true" className="absolute -right-6 -top-6 h-20 w-20 rounded-full bg-white/60" />
                  <span aria-hidden="true" className="absolute -bottom-8 left-4 h-16 w-16 rounded-full border-[6px] border-white/70" />
                  <span className={`relative grid h-14 w-14 place-items-center rounded-2xl ${C.royal} text-white shadow-lg`}><Icon size={26} aria-hidden="true" /></span>
                </div>
                <div className="flex flex-1 flex-col p-4 text-center">
                  <h3 className="font-bold">{t.title}</h3>
                  <p className={`mt-1.5 text-[13px] leading-relaxed ${C.muted}`}>{t.text}</p>
                  <p className={`mt-2 text-xs font-semibold ${C.muted}`}>{plural(t.courses.length, "course", "courses")}{t.duration ? ` · ${t.duration}` : ""}</p>
                  <div className="min-h-3 flex-1" aria-hidden="true" />
                  <button type="button" onClick={() => showTrack(t.id)} className="mx-auto mt-3 inline-flex items-center gap-1.5 text-sm font-bold text-[color:var(--site-link-color,#1A2180)] transition-all hover:gap-2.5">View courses <ArrowRight size={15} aria-hidden="true" /></button>
                </div>
              </Reveal>
            );
          })}
          <JourneyCard org={org} wide={shown.length === 0} />
        </div>
      </Wrap>
    </section>
  );
}

function JourneyCard({ org, wide }) {
  return (
    <Reveal className={`relative flex flex-col justify-center overflow-hidden rounded-2xl ${C.deep} p-6 text-white sm:col-span-2 lg:col-span-3 xl:col-span-1 ${wide ? "sm:p-10" : ""}`}>
      <div aria-hidden="true" className="absolute -right-12 -top-12 h-40 w-40 rounded-full bg-[color:var(--site-primary,#1A2180)]" />
      <div aria-hidden="true" className="absolute -bottom-10 -left-10 h-28 w-28 rounded-full border-[10px] border-[color:var(--site-accent,#FFC21A)]/30" />
      <div className="relative">
        <h3 className="text-xl font-extrabold">Ready to Start Your Journey?</h3>
        <p className="mt-2 text-sm leading-relaxed text-white/70">Pick a course, apply online and start learning at {org.name}.</p>
        <a href="#courses" className={`${btnYellow} mt-5 w-full`}>Enroll Now <ArrowRight size={17} aria-hidden="true" /></a>
        {org.phone && (
          <a href={phoneHref(org.phone)} className="mt-5 flex items-center gap-3 border-t border-white/15 pt-4">
            <span className="grid h-10 w-10 shrink-0 place-items-center rounded-full bg-white/10"><Phone size={18} aria-hidden="true" /></span>
            <span><span className="block text-xs text-white/60">Or call us</span><span className="block whitespace-nowrap font-bold">{org.phone}</span></span>
          </a>
        )}
      </div>
    </Reveal>
  );
}

// ---------------------------------------------- Upcoming batches ----------------------------------------------

function Batches({ batches, admissions }) {
  return (
    <section id="batches" className="scroll-mt-24 bg-white py-16 lg:py-20">
      <Wrap>
        <SectionTitle title="Upcoming Batches" text="Pick a start date that suits you. Seats are limited in every batch." />
        <Reveal className={`mt-10 overflow-hidden rounded-2xl border ${C.border}`}>
          <div className={`hidden grid-cols-[1.5fr_1fr_1.4fr_0.9fr_1fr] gap-4 ${C.royal} px-6 py-4 text-xs font-semibold uppercase tracking-wider text-white/85 md:grid`}>
            <span>Course Name</span><span>Start Date</span><span>Batch Name</span><span>Mode</span><span>Available Seats</span>
          </div>
          <ul className="divide-y divide-[color:var(--site-border,#E5E8F2)]">
            {batches.map((b) => {
              const few = b.seatsLeft <= FEW_SEATS;
              return (
                <li key={b.id} className="px-5 py-5 transition hover:bg-[color:var(--site-background,#F5F6FB)] md:grid md:grid-cols-[1.5fr_1fr_1.4fr_0.9fr_1fr] md:items-center md:gap-4 md:px-6">
                  <div className="flex items-start justify-between gap-3 md:contents">
                    <span className="font-semibold">{b.course}</span>
                    <span className="hidden text-[15px] md:block">{dateText(b.start)}</span>
                    <span className={`hidden text-[15px] md:block ${C.muted}`}>{b.timing || "—"}</span>
                    <span className={`hidden text-[15px] md:block ${C.muted}`}>{b.mode || "—"}</span>
                    <span className={`inline-flex shrink-0 items-center gap-2 whitespace-nowrap text-[15px] font-semibold ${few ? "text-[#b45309]" : ""}`}>
                      <span className={`h-2 w-2 shrink-0 rounded-full ${few ? "bg-[#E8590C]" : "bg-emerald-500"}`} aria-hidden="true" />
                      {plural(b.seatsLeft, "seat", "seats")}
                      {few && <span className="rounded-full bg-[#E8590C]/15 px-2 py-0.5 text-[11px] font-bold uppercase tracking-wide text-[#b45309]">Few left</span>}
                    </span>
                  </div>
                  <p className={`mt-2 flex flex-wrap items-center gap-x-2 gap-y-1 text-sm ${C.muted} md:hidden`}>
                    <CalendarDays size={14} aria-hidden="true" /> <span className={C.ink}>{dateText(b.start)}</span>
                    {b.mode && <><span aria-hidden="true">·</span> {b.mode}</>}
                  </p>
                  {b.timing && <p className={`mt-1 text-sm ${C.muted} md:hidden`}>{b.timing}</p>}
                </li>
              );
            })}
          </ul>
        </Reveal>
        {/* How applying works (guest enrolment); the institute can hide this. */}
        {admissions.length > 0 && (
          <Reveal className="mt-8 grid gap-4 rounded-2xl bg-[color:var(--site-background,#F5F6FB)] p-6 md:grid-cols-3">
            {["Choose your course and batch", "Apply and pay. No account needed", "Get confirmed and receive your student login"].map((t, i) => (
              <p key={t} className="flex items-center gap-3 text-[15px] font-medium"><span className={`grid h-8 w-8 shrink-0 place-items-center rounded-full ${C.accentBg} text-sm font-bold text-[color:var(--site-button-text,#0B1250)]`}>{i + 1}</span>{t}</p>
            ))}
          </Reveal>
        )}
      </Wrap>
    </section>
  );
}

// ---------------------------------------------- Testimonials, mentors, stay updated ----------------------------------------------

function Testimonials({ testimonials }) {
  const [index, setIndex] = useState(0);
  const t = testimonials[index % testimonials.length];
  const go = (step) => setIndex((i) => (i + step + testimonials.length) % testimonials.length);
  return (
    <Reveal as="section" aria-labelledby="testimonials-title" className={`flex flex-col rounded-2xl border ${C.border} bg-white p-6 shadow-[0_14px_30px_-26px_rgba(11,18,80,0.6)]`}>
      <div className="flex items-center justify-between gap-3">
        <h2 id="testimonials-title" className="text-lg font-extrabold">What Our Students Say</h2>
        {testimonials.length > 1 && (
          <div className="flex gap-2">
            <button type="button" onClick={() => go(-1)} aria-label="Previous testimonial" className={`grid h-8 w-8 place-items-center rounded-full border ${C.border} hover:bg-[color:var(--site-background,#F5F6FB)]`}><ChevronLeft size={16} /></button>
            <button type="button" onClick={() => go(1)} aria-label="Next testimonial" className={`grid h-8 w-8 place-items-center rounded-full border ${C.border} hover:bg-[color:var(--site-background,#F5F6FB)]`}><ChevronRight size={16} /></button>
          </div>
        )}
      </div>
      <figure className="mt-5 flex flex-1 gap-5" aria-live="polite">
        <span className={`hidden h-20 w-20 shrink-0 place-items-center rounded-full ${C.royal} text-xl font-bold text-white ring-4 ring-[color:var(--site-accent,#FFC21A)]/40 sm:grid`}>{initialsOf(t.name)}</span>
        <div className="flex min-w-0 flex-1 flex-col">
          <Quote className={`h-6 w-6 ${C.accentText}`} aria-hidden="true" />
          <blockquote className="mt-2 flex-1 text-[15px] leading-relaxed">{t.quote}</blockquote>
          <figcaption className="mt-4"><span className="block font-bold">{t.name}</span>{t.detail && <span className={`block text-sm ${C.muted}`}>{t.detail}</span>}</figcaption>
        </div>
      </figure>
      {testimonials.length > 1 && (
        <div className="mt-5 flex justify-center gap-1.5" aria-hidden="true">
          {testimonials.map((x, i) => <span key={`${x.name}-${i}`} className={`h-1.5 rounded-full transition-all ${i === index % testimonials.length ? `w-5 ${C.royal}` : "w-1.5 bg-[color:var(--site-border,#E5E8F2)]"}`} />)}
        </div>
      )}
    </Reveal>
  );
}

function MentorList({ mentors }) {
  return (
    <Reveal as="section" id="mentors" aria-labelledby="mentors-title" className={`scroll-mt-24 rounded-2xl border ${C.border} bg-white p-6 shadow-[0_14px_30px_-26px_rgba(11,18,80,0.6)]`}>
      <h2 id="mentors-title" className="text-lg font-extrabold">Meet Our Mentors</h2>
      <ul className="mt-5 space-y-4">
        {mentors.slice(0, 4).map((m, i) => (
          <li key={`${m.name}-${i}`} className="flex gap-3">
            <span className={`grid h-11 w-11 shrink-0 place-items-center rounded-full ${C.accentBg} text-sm font-bold text-[color:var(--site-button-text,#0B1250)]`}>{initialsOf(m.name)}</span>
            <span className="min-w-0">
              <span className="block font-bold">{m.name}</span>
              {m.role && <span className="block text-sm font-semibold text-[color:var(--site-link-color,#1A2180)]">{m.role}</span>}
              {m.experience && <span className={`line-clamp-2 block text-[13px] ${C.muted}`}>{m.experience}</span>}
            </span>
          </li>
        ))}
      </ul>
      {mentors.length > 4 && <p className={`mt-4 text-sm ${C.muted}`}>and {plural(mentors.length - 4, "more mentor", "more mentors")}</p>}
    </Reveal>
  );
}

function StayUpdated({ org }) {
  // There is no newsletter API, so there's no sign-up form: visitors write to the institute instead.
  const mail = `mailto:${org.email}?subject=${encodeURIComponent(`Please keep me updated about courses at ${org.name}`)}`;
  return (
    <Reveal as="section" aria-labelledby="updates-title" className={`relative overflow-hidden rounded-2xl ${C.deep} p-6 text-white`}>
      <div aria-hidden="true" className="absolute -right-10 -top-10 h-32 w-32 rounded-full bg-[color:var(--site-primary,#1A2180)]" />
      <div className="relative">
        <span className={`grid h-11 w-11 place-items-center rounded-xl ${C.accentBg} text-[color:var(--site-button-text,#0B1250)]`}><Mail size={20} aria-hidden="true" /></span>
        <h2 id="updates-title" className="mt-4 text-lg font-extrabold">Stay Updated</h2>
        <p className="mt-2 text-sm leading-relaxed text-white/70">Ask us to keep you posted about new courses and upcoming batches.</p>
        <a href={mail} className={`${btnYellow} mt-5 w-full px-4 py-2.5 text-sm`}>Email us <ArrowRight size={16} aria-hidden="true" /></a>
        <p className="mt-3 break-all text-xs text-white/55">{org.email}</p>
      </div>
    </Reveal>
  );
}

function Community({ org, testimonials, mentors }) {
  const parts = [
    testimonials.length > 0 && <Testimonials key="t" testimonials={testimonials} />,
    mentors.length > 0 && <MentorList key="m" mentors={mentors} />,
    org.email && <StayUpdated key="s" org={org} />,
  ].filter(Boolean);
  if (parts.length === 0) return null;
  const cols = parts.length === 3 ? "lg:grid-cols-[1.35fr_1fr_0.8fr]" : parts.length === 2 ? "lg:grid-cols-[1.4fr_1fr]" : "lg:max-w-[48rem]";
  return (
    <section className="py-16 lg:py-20">
      <Wrap className={`grid items-stretch gap-5 ${cols}`}>{parts}</Wrap>
    </section>
  );
}

// ---------------------------------------------- Footer & floating contact ----------------------------------------------

function FooterColumn({ title, children }) {
  return (
    <div>
      <p className="text-sm font-bold uppercase tracking-[0.14em] text-white">{title}</p>
      <div className="mt-4 text-[14px]">{children}</div>
    </div>
  );
}

function Footer({ org, courses, tracks, nav, links, showTrack, photoCredit }) {
  return (
    <footer id="contact" className="scroll-mt-24 bg-[color:var(--site-footer-background,#0B1250)] text-white">
      <Wrap className="grid gap-10 py-14 sm:grid-cols-2 lg:grid-cols-[1.5fr_0.8fr_1fr_1fr_1.3fr]">
        <div>
          <Brand org={org} />
          <p className="mt-5 max-w-[24rem] text-[14px] leading-relaxed text-white/65">{org.ownTagline || org.tagline}</p>
          <a href="#courses" className={`${btnYellow} mt-6 px-5 py-2.5 text-sm`}>Enroll Now <ArrowRight size={16} aria-hidden="true" /></a>
        </div>
        <FooterColumn title="Quick Links">
          <ul className="space-y-2.5">{nav.map((n) => <li key={n.href}><a href={n.href} className="text-white/70 hover:text-white">{n.label}</a></li>)}</ul>
        </FooterColumn>
        <FooterColumn title="Courses">
          {courses.length > 0
            ? <ul className="space-y-2.5">{courses.slice(0, 6).map((c) => <li key={c.id}><EnrollLink course={c} links={links} className="text-white/70 hover:text-white">{c.title}</EnrollLink></li>)}</ul>
            : <p className="text-white/55">Coming soon.</p>}
        </FooterColumn>
        <FooterColumn title="Programs">
          {tracks.length > 0
            ? <ul className="space-y-2.5">{tracks.slice(0, 6).map((t) => <li key={t.id}><button type="button" onClick={() => showTrack(t.id)} className="text-left text-white/70 hover:text-white">{t.title}</button></li>)}</ul>
            : <p className="text-white/55">See our courses.</p>}
        </FooterColumn>
        <FooterColumn title="Contact">
          {org.address || org.phone || org.email ? (
            <ul className="space-y-3.5 text-white/80">
              {org.phone && <li><a href={phoneHref(org.phone)} className="flex items-center gap-3 hover:text-white"><Phone size={17} className={`shrink-0 ${C.accentText}`} aria-hidden="true" /> {org.phone}</a></li>}
              {org.email && <li><a href={`mailto:${org.email}`} className="flex items-center gap-3 break-all hover:text-white"><Mail size={17} className={`shrink-0 ${C.accentText}`} aria-hidden="true" /> {org.email}</a></li>}
              {org.address && <li className="flex items-start gap-3"><MapPin size={17} className={`mt-0.5 shrink-0 ${C.accentText}`} aria-hidden="true" /> {org.address}</li>}
            </ul>
          ) : <p className="text-white/55">Contact details will be added soon.</p>}
        </FooterColumn>
      </Wrap>
      <div className="border-t border-white/10">
        <Wrap className="flex flex-wrap items-center justify-between gap-2 pb-36 pt-5 text-[13px] text-white/50 sm:pb-5 sm:pl-24">
          <p>© {new Date().getFullYear()} {org.name}. All rights reserved.</p>
          <p>Website by Kini EduHub</p>
          <a href="#top" className="inline-flex items-center gap-2 font-semibold text-white/75 hover:text-white">Back to top <span className={`grid h-8 w-8 place-items-center rounded-full ${C.accentBg} text-[color:var(--site-button-text,#0B1250)]`}><ArrowUp size={16} aria-hidden="true" /></span></a>
          {photoCredit && <PhotoCredit credit={photoCredit} className="w-full text-xs text-white/35" />}
        </Wrap>
      </div>
    </footer>
  );
}

function FloatingContact({ org }) {
  // Appears once the visitor has scrolled past the hero, so it never covers the first screen's buttons.
  const [show, setShow] = useState(false);
  useEffect(() => {
    const onScroll = () => setShow(window.scrollY > window.innerHeight * 0.8);
    onScroll();
    window.addEventListener("scroll", onScroll, { passive: true });
    return () => window.removeEventListener("scroll", onScroll);
  }, []);
  if ((!org.phone && !org.email) || !show) return null;
  const item = "grid h-12 w-12 place-items-center rounded-full shadow-[0_12px_30px_-10px_rgba(11,18,80,0.7)] transition hover:-translate-y-0.5 motion-reduce:hover:translate-y-0";
  return (
    <div className="fixed bottom-5 left-5 z-30 flex flex-col gap-3">
      {org.phone && <a href={phoneHref(org.phone)} aria-label={`Call ${org.name}`} title="Call us" className={`${item} ${C.accentBg} text-[color:var(--site-button-text,#0B1250)]`}><Phone size={20} aria-hidden="true" /></a>}
      {org.email && <a href={`mailto:${org.email}`} aria-label={`Email ${org.name}`} title="Email us" className={`${item} ${C.royal} text-white`}><Mail size={20} aria-hidden="true" /></a>}
    </div>
  );
}

