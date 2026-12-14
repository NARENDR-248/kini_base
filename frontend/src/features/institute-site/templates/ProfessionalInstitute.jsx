import { useMemo, useState } from "react";
import {
  ArrowRight, BookOpen, BrainCircuit, CalendarDays, ChevronLeft, ChevronRight, ClipboardList, Cloud, Code2, Coffee, CreditCard,
  Database, FlaskConical, GraduationCap, Layers, LayoutTemplate, Mail, MapPin, Menu, Phone, Quote, Search, Server, ShieldCheck,
  Terminal, UserCheck, Users, X,
} from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import { EnrollLink, LogoMark, PhotoCredit } from "./shared";
import { dateText, feeText, initials, SAMPLE_PHOTOS, toDate } from "./siteFormat";
import { CONTACT_ID, ContactUsSection, GetInTouchBand } from "./ContactSections";
import { TRACKS, tracksOf } from "./modernAcademyData";

/**
 * Template 2, "Professional Institute": a bright, clean layout in navy and gold. White header with course
 * search, a light hero with the institute's photo framed by a gold arc, an about band, course cards with
 * category chips, how admission works, upcoming batches, mentors, testimonials and a navy footer.
 * Every course, fee, batch, count, mentor, testimonial and contact detail comes from `site`; sections without
 * data are left out. No partner logos, ratings, review counts, videos or social links, because institutes
 * don't publish them here. Colours are var(--site-token, default) so an institute's Branding & Theme applies.
 */

const COURSES_SHOWN = 6;
const MENTORS_SHOWN = 4;
const FEW_SEATS = 5;
const C = {
  ink: "text-[color:var(--site-text-primary,#0B2149)]",
  muted: "text-[color:var(--site-text-secondary,#55627A)]",
  border: "border-[color:var(--site-border,#E3E8F1)]",
  navy: "bg-[color:var(--site-primary,#0E2D63)]",
  navyText: "text-[color:var(--site-primary,#0E2D63)]",
  gold: "bg-[color:var(--site-accent,#F5B731)]",
  goldText: "text-[color:var(--site-accent,#F5B731)]",
  soft: "bg-[color:var(--site-surface-secondary,#EEF3FA)]",
  card: "rounded-2xl border border-[color:var(--site-border,#E3E8F1)] bg-white shadow-[0_14px_34px_-24px_rgba(11,33,73,0.45)]",
};
const btnNavy = "inline-flex items-center justify-center gap-2 rounded-full bg-[color:var(--site-primary,#0E2D63)] px-6 py-3 text-sm font-bold text-white shadow-[0_12px_24px_-14px_rgba(14,45,99,0.9)] transition hover:bg-[color:var(--site-primary-hover,#0A214A)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[color:var(--site-primary,#0E2D63)]/40 focus-visible:ring-offset-2";
const btnOutline = "inline-flex items-center justify-center gap-2 rounded-full border-2 border-[color:var(--site-primary,#0E2D63)] px-6 py-2.5 text-sm font-bold text-[color:var(--site-primary,#0E2D63)] transition hover:bg-[color:var(--site-primary,#0E2D63)] hover:text-white focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[color:var(--site-primary,#0E2D63)]/40";
const pill = `inline-flex items-center gap-1.5 rounded-full border ${C.border} bg-white px-4 py-1.5 text-sm font-bold ${C.ink} transition hover:border-[color:var(--site-primary,#0E2D63)] hover:gap-2.5`;
const plural = (n, one, many) => `${n} ${n === 1 ? one : many}`;
const phoneHref = (phone) => `tel:${phone.replace(/[^\d+]/g, "")}`;
const todayStart = () => { const d = new Date(); d.setHours(0, 0, 0, 0); return d; };
const reducedMotion = () => window.matchMedia?.("(prefers-reduced-motion: reduce)").matches;
const scrollToId = (id) => document.getElementById(id)?.scrollIntoView({ behavior: reducedMotion() ? "auto" : "smooth", block: "start" });
const STEP_ICONS = [BookOpen, CreditCard, UserCheck, GraduationCap];

const TRACK_ICON = { "full-stack": Layers, frontend: LayoutTemplate, python: Terminal, java: Coffee, dotnet: Server, testing: FlaskConical, "data-ai": BrainCircuit, devops: Cloud, cyber: ShieldCheck };
const TRACK_LABEL = { "full-stack": "Development", frontend: "Frontend", python: "Programming", java: "Programming", dotnet: "Development", testing: "Testing", "data-ai": "Data & AI", devops: "DevOps", cyber: "Security" };

/** A course's category, worked out from its own title and description (or the institute's category). */
function categoryOf(course) {
  const id = tracksOf(course)[0];
  const track = TRACKS.find((t) => t.id === id);
  return { label: course.category || TRACK_LABEL[id] || "Course", Icon: TRACK_ICON[id] ?? (track?.category === "data" ? Database : Code2) };
}

const Wrap = ({ className = "", children }) => <div className={`mx-auto w-full max-w-7xl px-5 sm:px-8 ${className}`}>{children}</div>;

/** Gold rule + small uppercase label above a heading, as in the design. */
function Eyebrow({ children, center = false }) {
  return (
    <p className={`flex items-center gap-3 text-xs font-extrabold uppercase tracking-[0.14em] ${C.ink} ${center ? "justify-center" : ""}`}>
      <span aria-hidden="true" className={`h-[3px] w-10 rounded-full ${C.gold}`} />{children}
    </p>
  );
}

function Heading({ id, children, className = "" }) {
  return <h2 id={id} className={`mt-4 text-[1.9rem] font-extrabold leading-tight tracking-tight sm:text-[2.4rem] ${C.ink} ${className}`}>{children}</h2>;
}

// ======================================================================================================

export default function ProfessionalInstitute({ site, links }) {
  const { institute: org, courses, mentors, highlights, admissions } = site;
  const testimonials = site.testimonials || [];
  // "Upcoming" = not started yet; the API already leaves out ended and full batches.
  const today = todayStart();
  const batches = site.batches.filter((b) => toDate(b.start) >= today);
  const [query, setQuery] = useState("");
  // The institute's own banner when it has one; otherwise a credited sample photo.
  const photo = site.banner ?? SAMPLE_PHOTOS.classroom;
  const aboutPhoto = site.banner ?? SAMPLE_PHOTOS.readingHall;
  const credits = site.banner ? [] : [SAMPLE_PHOTOS.classroom.credit, SAMPLE_PHOTOS.readingHall.credit];
  const contactHref = site.contact ? `#${CONTACT_ID}` : "#contact";

  const nav = [
    { href: "#top", label: "Home" },
    { href: "#courses", label: "Courses" },
    batches.length > 0 && { href: "#batches", label: "Batches" },
    mentors.length > 0 && { href: "#mentors", label: "Mentors" },
    { href: "#about", label: "About Us" },
    { href: contactHref, label: "Contact Us" },
  ].filter(Boolean);

  const search = (text) => { setQuery(text); requestAnimationFrame(() => scrollToId("courses")); };

  return (
    <div id="top" className={`min-h-screen bg-[color:var(--site-background,#F6F8FC)] font-sans ${C.ink} antialiased`}>
      <Header org={org} nav={nav} onSearch={search} />
      <Hero org={org} photo={photo} />
      <About org={org} courses={courses} batches={batches} mentors={mentors} highlights={highlights} photo={aboutPhoto} contactHref={contactHref} />
      <Courses courses={courses} query={query} setQuery={setQuery} links={links} />
      {admissions.length > 0 && <Process steps={admissions} />}
      {batches.length > 0 && <Batches batches={batches} courses={courses} links={links} />}
      {mentors.length > 0 && <Mentors mentors={mentors} />}
      {testimonials.length > 0 && <Testimonials testimonials={testimonials} />}
      <GetInTouchBand data={site.getInTouch} hasContact={Boolean(site.contact)} />
      <ContactUsSection contact={site.contact} links={links} />
      <Footer org={org} nav={nav} courses={courses} links={links} credits={credits} />
    </div>
  );
}

// ---------------------------------------------- Header & hero ----------------------------------------------

function Brand({ org, light = false }) {
  return (
    <span className="flex min-w-0 items-center gap-3">
      <LogoMark institute={org} imgClassName={`h-11 w-auto max-w-[150px] rounded-lg object-contain ${light ? "bg-white p-1" : ""}`}
        className={`grid h-11 w-11 shrink-0 place-items-center rounded-xl text-sm font-extrabold ${light ? `bg-white ${C.navyText}` : `${C.navy} text-white`}`} />
      <span className={`truncate text-lg font-extrabold tracking-tight ${light ? "text-white" : C.ink}`}>{org.name}</span>
    </span>
  );
}

function SearchBox({ id, onSearch, className = "" }) {
  const [text, setText] = useState("");
  return (
    <form role="search" className={`relative ${className}`} onSubmit={(e) => { e.preventDefault(); onSearch(text.trim()); }}>
      <label htmlFor={id} className="sr-only">Search courses</label>
      <input id={id} value={text} onChange={(e) => setText(e.target.value)} placeholder="Search courses..." maxLength={60}
        className={`h-10 w-full rounded-full border ${C.border} bg-white pl-4 pr-10 text-sm outline-none transition focus:border-[color:var(--site-primary,#0E2D63)] focus:ring-2 focus:ring-[color:var(--site-primary,#0E2D63)]/15`} />
      <button type="submit" aria-label="Search" className={`absolute right-1 top-1 grid h-8 w-8 place-items-center rounded-full ${C.muted} hover:text-[color:var(--site-primary,#0E2D63)]`}><Search size={16} /></button>
    </form>
  );
}

function Header({ org, nav, onSearch }) {
  const [open, setOpen] = useState(false);
  return (
    // Sticky under the draft-preview bar when there is one (it sets --site-top).
    <header className={`sticky z-40 border-b ${C.border} bg-white/95 backdrop-blur`} style={{ top: "var(--site-top, 0px)" }}>
      <Wrap className="flex h-[72px] items-center gap-6">
        <a href="#top" className="min-w-0" aria-label={`${org.name} home`}><Brand org={org} /></a>
        <nav aria-label="Main" className="ml-auto hidden items-center gap-7 text-sm font-semibold lg:flex">
          {nav.map((n) => <a key={n.href} href={n.href} className="transition hover:text-[color:var(--site-accent,#C98A00)]">{n.label}</a>)}
        </nav>
        <SearchBox id="pi-search" onSearch={onSearch} className="hidden w-52 xl:block" />
        <a href={ROUTES.AUTH.LOGIN} className={`ml-auto hidden rounded-full ${C.navy} px-6 py-2.5 text-sm font-bold text-white transition hover:opacity-90 sm:inline-flex lg:ml-0`}>Login</a>
        <button type="button" onClick={() => setOpen((o) => !o)} aria-expanded={open} aria-controls="pi-menu" aria-label={open ? "Close menu" : "Open menu"}
          className={`ml-auto grid h-11 w-11 place-items-center rounded-xl border ${C.border} sm:ml-0 lg:hidden`}>
          {open ? <X size={20} /> : <Menu size={20} />}
        </button>
      </Wrap>
      {open && (
        <nav id="pi-menu" aria-label="Main" className={`border-t ${C.border} bg-white px-5 pb-6 pt-3 lg:hidden`}>
          <SearchBox id="pi-search-mobile" onSearch={(t) => { setOpen(false); onSearch(t); }} className="mb-3" />
          {nav.map((n) => <a key={n.href} href={n.href} onClick={() => setOpen(false)} className="block rounded-lg px-2 py-3 text-[15px] font-semibold hover:bg-slate-50">{n.label}</a>)}
          <a href={ROUTES.AUTH.LOGIN} className={`${btnNavy} mt-3 w-full`}>Login</a>
        </nav>
      )}
    </header>
  );
}

/** Dotted grid beside the hero photo. */
const Dots = ({ className = "" }) => (
  <span aria-hidden="true" className={`absolute grid grid-cols-6 gap-2.5 ${className}`}>
    {Array.from({ length: 24 }, (_, i) => <span key={i} className={`h-1.5 w-1.5 rounded-full ${C.gold} opacity-70`} />)}
  </span>
);

function Hero({ org, photo }) {
  const lead = org.ownTagline && org.tagline !== org.ownTagline
    ? org.tagline
    : "Build new skills, advance your career with industry-relevant courses.";
  return (
    <section aria-labelledby="pi-hero-title" className={`relative isolate overflow-hidden bg-gradient-to-b ${C.soft} to-[color:var(--site-background,#F6F8FC)]`}>
      <Wrap className="relative grid items-center gap-10 pb-24 pt-12 lg:grid-cols-[1.05fr_1fr] lg:pb-32 lg:pt-14">
        <div className="relative z-10">
          <Eyebrow>Learn • Upskill • Grow</Eyebrow>
          <h1 id="pi-hero-title" className="mt-5 max-w-[34rem] text-[2.6rem] font-extrabold leading-[1.06] tracking-tight sm:text-6xl lg:text-[4.1rem]">{org.tagline}</h1>
          <p className={`mt-6 max-w-[30rem] text-lg leading-relaxed ${C.muted}`}>{lead}</p>
          <div className="mt-9 flex flex-wrap gap-3">
            <a href="#courses" className={btnNavy}>Explore Courses <ArrowRight size={16} aria-hidden="true" /></a>
            <a href="#about" className={btnOutline}>About {org.shortName || org.name}</a>
          </div>
        </div>
        <div className="relative mx-auto aspect-square w-full max-w-[30rem]">
          <span aria-hidden="true" className="absolute inset-[4%] rounded-full bg-gradient-to-br from-[color:var(--site-accent,#F5B731)] to-[color:var(--site-accent-light,#FFD978)]" />
          <span aria-hidden="true" className="absolute -bottom-[6%] -right-[10%] h-[70%] w-[70%] rounded-full border-[18px] border-[color:var(--site-primary,#0E2D63)] border-l-transparent border-t-transparent" />
          <img src={photo.src} width={photo.width} height={photo.height} alt={photo.alt}
            className="absolute inset-[9%] h-[82%] w-[82%] rounded-full object-cover shadow-[0_30px_60px_-30px_rgba(11,33,73,0.65)] ring-8 ring-white" />
          <Dots className="right-0 top-[6%] hidden sm:grid" />
        </div>
      </Wrap>
      <svg aria-hidden="true" viewBox="0 0 1440 90" preserveAspectRatio="none" className="absolute inset-x-0 bottom-0 h-14 w-full text-white lg:h-20">
        <path fill="currentColor" d="M0 60c240-50 480-60 720-30s480 40 720-10v70H0z" />
      </svg>
    </section>
  );
}

// ---------------------------------------------- About ----------------------------------------------

function About({ org, courses, batches, mentors, highlights, photo, contactHref }) {
  // The institute's own highlights when it has them; otherwise plain facts from its courses, batches and mentors.
  const chips = highlights.length > 0
    ? highlights.slice(0, 3).map((h, i) => ({ text: h.title, Icon: [GraduationCap, CalendarDays, Users][i] }))
    : [
      courses.length > 0 && { text: `${plural(courses.length, "course", "courses")} to choose from`, Icon: GraduationCap },
      batches.length > 0 && { text: `${plural(batches.length, "upcoming batch", "upcoming batches")}`, Icon: CalendarDays },
      mentors.length > 0 && { text: `Learn from ${plural(mentors.length, "mentor", "mentors")}`, Icon: Users },
    ].filter(Boolean);
  return (
    <section id="about" aria-labelledby="pi-about-title" className="scroll-mt-24 bg-white py-16 lg:py-20">
      <Wrap className="grid items-center gap-12 lg:grid-cols-[0.8fr_1.2fr]">
        <div className="relative mx-auto aspect-square w-full max-w-[19rem]">
          <span aria-hidden="true" className={`absolute -left-[8%] top-[6%] h-[88%] w-[88%] rounded-full ${C.gold}`} />
          <img src={photo.src} width={photo.width} height={photo.height} alt={photo.alt} loading="lazy" className="absolute inset-0 h-full w-full rounded-full object-cover ring-8 ring-white" />
        </div>
        <div>
          <Eyebrow>{org.name}</Eyebrow>
          <Heading id="pi-about-title">Skills You Can Use From Day One</Heading>
          <p className={`mt-4 max-w-[40rem] whitespace-pre-line text-[15px] leading-relaxed sm:text-base ${C.muted}`}>
            {org.about || `Get hands-on training at ${org.name}, with clear fees, fixed start dates and mentors who guide you.`}
          </p>
          {chips.length > 0 && (
            <ul className="mt-7 grid gap-3 sm:grid-cols-3">
              {chips.map(({ text, Icon }) => (
                <li key={text} className={`flex items-center gap-3 ${C.card} px-4 py-3 text-sm font-semibold`}>
                  <span className={`grid h-9 w-9 shrink-0 place-items-center rounded-full bg-[color:var(--site-primary-light,#E7EDF8)] ${C.navyText}`}><Icon size={18} aria-hidden="true" /></span>{text}
                </li>
              ))}
            </ul>
          )}
          <div className="mt-8 flex flex-wrap items-center gap-3">
            <a href="#courses" className={btnNavy}>Explore Courses <ArrowRight size={16} aria-hidden="true" /></a>
            {org.phone
              ? <a href={phoneHref(org.phone)} className={btnOutline}><Phone size={16} aria-hidden="true" /> {org.phone}</a>
              : <a href={contactHref} className={btnOutline}>Contact Us</a>}
          </div>
        </div>
      </Wrap>
    </section>
  );
}

// ---------------------------------------------- Courses ----------------------------------------------

function CourseImage({ course }) {
  const { Icon } = categoryOf(course);
  return course.posterUrl
    ? <img src={course.posterUrl} alt="" loading="lazy" className="h-full w-full object-cover transition duration-500 group-hover:scale-105 motion-reduce:group-hover:scale-100" />
    : (
      <div className={`relative grid h-full w-full place-items-center overflow-hidden ${C.navy}`}>
        <span aria-hidden="true" className="absolute inset-0" style={{ background: "radial-gradient(70% 90% at 70% 15%, rgba(120,160,255,0.5), transparent 70%)" }} />
        <span aria-hidden="true" className="absolute inset-0 opacity-[0.14]" style={{ backgroundImage: "radial-gradient(circle at 1px 1px, #fff 1px, transparent 0)", backgroundSize: "16px 16px" }} />
        <Icon size={38} className={`relative ${C.goldText}`} aria-hidden="true" />
      </div>
    );
}

function Courses({ courses, query, setQuery, links }) {
  const [all, setAll] = useState(false);
  const filtered = useMemo(() => {
    const q = query.toLowerCase();
    return q ? courses.filter((c) => [c.title, c.category, c.level, c.description].some((v) => v && v.toLowerCase().includes(q))) : courses;
  }, [courses, query]);
  const shown = all || query ? filtered : filtered.slice(0, COURSES_SHOWN);
  return (
    <section id="courses" aria-labelledby="pi-courses-title" className="scroll-mt-24 py-16 lg:py-20">
      <Wrap>
        <div className="flex flex-wrap items-end justify-between gap-5">
          <div><Eyebrow>Our Courses</Eyebrow><Heading id="pi-courses-title">Courses That Build<br className="hidden sm:block" /> Real Skills</Heading></div>
          {!query && courses.length > COURSES_SHOWN && (
            <button type="button" onClick={() => setAll((v) => !v)} aria-expanded={all} className={btnNavy}>
              {all ? "Show Fewer Courses" : <>View All Courses ({courses.length}) <ArrowRight size={16} aria-hidden="true" /></>}
            </button>
          )}
        </div>
        {query && (
          <p role="status" className={`mt-6 flex flex-wrap items-center gap-3 text-sm ${C.muted}`}>
            {plural(filtered.length, "course", "courses")} matching “{query}”.
            <button type="button" onClick={() => setQuery("")} className={`font-bold underline underline-offset-2 ${C.navyText}`}>Clear search</button>
          </p>
        )}
        {courses.length === 0
          ? <p className={`mt-10 ${C.card} p-8 ${C.muted}`}>New courses will be announced soon.</p>
          : (
            <div className="mt-10 grid gap-6 sm:grid-cols-2 lg:grid-cols-3">
              {shown.map((c) => {
                const { label, Icon } = categoryOf(c);
                return (
                  <article key={c.id} className={`group flex flex-col overflow-hidden ${C.card} transition hover:-translate-y-1 hover:shadow-[0_22px_40px_-24px_rgba(11,33,73,0.55)] motion-reduce:hover:translate-y-0`}>
                    <div className="relative aspect-[16/7] overflow-hidden">
                      <CourseImage course={c} />
                      <span className="absolute bottom-3 left-3 inline-flex items-center gap-2 rounded-full bg-[color:var(--site-primary,#0E2D63)]/90 py-1 pl-1 pr-3 text-xs font-bold text-white backdrop-blur">
                        <span className={`grid h-6 w-6 place-items-center rounded-full bg-white ${C.navyText}`}><Icon size={13} aria-hidden="true" /></span>{label}
                      </span>
                    </div>
                    <div className="flex flex-1 flex-col p-5">
                      <h3 className="text-lg font-extrabold leading-snug">{c.title}</h3>
                      {(c.duration || c.level) && <p className={`mt-1 text-xs font-semibold ${C.muted}`}>{[c.duration, c.level].filter(Boolean).join(" · ")}</p>}
                      {c.description && <p className={`mt-2 line-clamp-2 text-sm leading-relaxed ${C.muted}`}>{c.description}</p>}
                      <div className="mt-auto flex items-center justify-between gap-3 pt-5">
                        <span className="text-lg font-extrabold tabular-nums">{feeText(c.fee)}</span>
                        <EnrollLink course={c} links={links} className={pill}>Apply <ArrowRight size={15} aria-hidden="true" /></EnrollLink>
                      </div>
                    </div>
                  </article>
                );
              })}
            </div>
          )}
        {query && filtered.length === 0 && courses.length > 0 && <p className={`mt-8 ${C.card} p-8 text-center ${C.muted}`}>No course matches your search.</p>}
      </Wrap>
    </section>
  );
}

// ---------------------------------------------- Process ----------------------------------------------

function Process({ steps }) {
  const all = [...steps, { title: "Start learning", text: "Access your course and begin your journey." }];
  return (
    <section aria-labelledby="pi-process-title" className="pb-16 lg:pb-20">
      <Wrap>
        <div className={`rounded-3xl ${C.soft} px-6 py-12 sm:px-10`}>
          <Eyebrow center>Admission Process</Eyebrow>
          <Heading id="pi-process-title" className="text-center">How Admission Works</Heading>
          <ol className="mt-10 grid gap-8 sm:grid-cols-2 lg:grid-cols-4">
            {all.map((s, i) => {
              const Icon = STEP_ICONS[i] ?? ClipboardList;
              return (
                <li key={s.title} className="relative text-center">
                  {i < all.length - 1 && <ChevronRight size={20} aria-hidden="true" className={`absolute -right-4 top-3 hidden ${C.navyText} lg:block`} />}
                  <span className="mx-auto flex w-fit items-center gap-2">
                    <span className={`grid h-10 w-10 place-items-center rounded-full ${C.navy} text-sm font-extrabold text-white`}>{i + 1}</span>
                    <Icon size={22} className={C.navyText} aria-hidden="true" />
                  </span>
                  <p className="mt-4 text-lg font-extrabold">{s.title}</p>
                  <p className={`mx-auto mt-1 max-w-[15rem] text-sm leading-relaxed ${C.muted}`}>{s.text}</p>
                </li>
              );
            })}
          </ol>
        </div>
      </Wrap>
    </section>
  );
}

// ---------------------------------------------- Batches ----------------------------------------------

function Batches({ batches, courses, links }) {
  const courseFor = (b) => courses.find((c) => (b.courseId != null ? c.id === b.courseId : c.title === b.course));
  return (
    <section id="batches" aria-labelledby="pi-batches-title" className="scroll-mt-24 bg-white py-16 lg:py-20">
      <Wrap>
        <Eyebrow>Admissions Open</Eyebrow>
        <Heading id="pi-batches-title">Upcoming Batches</Heading>
        <ul className="mt-10 grid gap-5 sm:grid-cols-2 lg:grid-cols-3">
          {batches.slice(0, 6).map((b) => {
            const course = courseFor(b);
            const d = toDate(b.start);
            return (
              <li key={b.id} className={`flex items-center gap-4 ${C.card} p-4`}>
                <span className={`grid h-16 w-16 shrink-0 place-items-center rounded-xl ${C.navy} text-center text-white`}>
                  <span><span className="block text-2xl font-extrabold leading-none">{d.getDate()}</span>
                    <span className={`text-[11px] font-bold uppercase ${C.goldText}`}>{d.toLocaleDateString("en-IN", { month: "short" })}</span></span>
                </span>
                <span className="min-w-0 flex-1">
                  <span className="block truncate font-extrabold">{b.course}</span>
                  <span className={`block text-sm ${C.muted}`}>{[b.mode, `Starts ${dateText(b.start)}`].filter(Boolean).join(" · ")}</span>
                  <span className="mt-1.5 flex items-center justify-between gap-2">
                    <span className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${b.seatsLeft <= FEW_SEATS ? "bg-amber-100 text-amber-800" : "bg-[color:var(--site-primary-light,#E7EDF8)]"}`}>{plural(b.seatsLeft, "seat", "seats")} left</span>
                    {course && <EnrollLink course={course} links={links} className={`text-sm font-bold ${C.navyText} hover:underline`}>Apply</EnrollLink>}
                  </span>
                </span>
              </li>
            );
          })}
        </ul>
        {batches.length > 6 && <p className={`mt-6 text-sm ${C.muted}`}>and {plural(batches.length - 6, "more batch", "more batches")}. Ask us for details.</p>}
      </Wrap>
    </section>
  );
}

// ---------------------------------------------- Mentors & testimonials ----------------------------------------------

function Mentors({ mentors }) {
  const [all, setAll] = useState(false);
  const shown = all ? mentors : mentors.slice(0, MENTORS_SHOWN);
  return (
    <section id="mentors" aria-labelledby="pi-mentors-title" className="scroll-mt-24 py-16 lg:py-20">
      <Wrap>
        <div className="flex flex-wrap items-end justify-between gap-5">
          <div><Eyebrow>Our Mentors</Eyebrow><Heading id="pi-mentors-title">Meet Our Mentors</Heading></div>
          {mentors.length > MENTORS_SHOWN && (
            <button type="button" onClick={() => setAll((v) => !v)} aria-expanded={all} className={btnOutline}>
              {all ? "Show Fewer" : <>View All Mentors ({mentors.length}) <ArrowRight size={16} aria-hidden="true" /></>}
            </button>
          )}
        </div>
        <ul className="mt-10 grid gap-5 sm:grid-cols-2 lg:grid-cols-4">
          {shown.map((m, i) => (
            <li key={`${m.name}-${i}`} className={`flex items-center gap-4 ${C.card} p-5`}>
              <span aria-hidden="true" className={`grid h-16 w-16 shrink-0 place-items-center rounded-full ${C.navy} text-lg font-extrabold text-white ring-4 ring-[color:var(--site-accent,#F5B731)]/40`}>{initials(m.name)}</span>
              <span className="min-w-0">
                <span className="block truncate font-extrabold">{m.name}</span>
                {m.role && <span className={`block truncate text-sm ${C.muted}`}>{m.role}</span>}
                {m.experience && <span className={`mt-1 block text-xs font-semibold ${C.navyText}`}>{m.experience}</span>}
              </span>
            </li>
          ))}
        </ul>
      </Wrap>
    </section>
  );
}

function Testimonials({ testimonials }) {
  const perPage = 2;
  const pages = Math.ceil(testimonials.length / perPage);
  const [page, setPage] = useState(0);
  const shown = testimonials.slice(page * perPage, page * perPage + perPage);
  return (
    <section id="testimonials" aria-labelledby="pi-voices-title" className="bg-white py-16 lg:py-20">
      <Wrap>
        <Eyebrow center>Testimonials</Eyebrow>
        <Heading id="pi-voices-title" className="text-center">What Our Students Say</Heading>
        <div className="mt-10 grid gap-6 md:grid-cols-2" aria-live="polite">
          {shown.map((t, i) => (
            <figure key={`${t.name}-${page}-${i}`} className={`relative ${C.card} p-7`}>
              <Quote size={40} className={`absolute right-6 top-6 ${C.goldText} opacity-40`} aria-hidden="true" />
              <figcaption className="flex items-center gap-3">
                <span className={`grid h-12 w-12 shrink-0 place-items-center rounded-full ${C.navy} font-bold text-white`}>{initials(t.name)}</span>
                <span><span className="block font-bold">{t.name}</span>{t.detail && <span className={`block text-sm ${C.muted}`}>{t.detail}</span>}</span>
              </figcaption>
              <blockquote className={`mt-5 text-[15px] leading-relaxed ${C.muted}`}>{t.quote}</blockquote>
            </figure>
          ))}
        </div>
        {pages > 1 && (
          <div className="mt-8 flex items-center justify-center gap-3">
            <button type="button" onClick={() => setPage((p) => (p - 1 + pages) % pages)} aria-label="Previous testimonials" className={`grid h-10 w-10 place-items-center rounded-full border ${C.border} bg-white hover:border-[color:var(--site-primary,#0E2D63)]`}><ChevronLeft size={18} /></button>
            <button type="button" onClick={() => setPage((p) => (p + 1) % pages)} aria-label="Next testimonials" className={`grid h-10 w-10 place-items-center rounded-full ${C.navy} text-white`}><ChevronRight size={18} /></button>
          </div>
        )}
      </Wrap>
    </section>
  );
}

// ---------------------------------------------- Footer ----------------------------------------------

function Footer({ org, nav, courses, links, credits }) {
  const title = "text-sm font-extrabold text-white";
  return (
    <footer id="contact" className="relative scroll-mt-24 overflow-hidden bg-[color:var(--site-footer-background,#0B2149)] text-sm text-white/75">
      <svg aria-hidden="true" viewBox="0 0 400 200" className="pointer-events-none absolute -right-16 top-0 hidden h-40 w-80 lg:block">
        <path d="M400 10 C 330 110, 230 150, 120 175" fill="none" stroke="var(--site-accent,#F5B731)" strokeWidth="22" strokeLinecap="round" />
      </svg>
      <Wrap className="relative grid gap-10 py-14 sm:grid-cols-2 lg:grid-cols-[1.4fr_0.8fr_1fr_1.3fr]">
        <div>
          <Brand org={org} light />
          <p className="mt-5 max-w-[22rem] text-[15px] font-semibold leading-relaxed text-white/85">{org.ownTagline || org.tagline}</p>
        </div>
        <div>
          <p className={title}>Quick Links</p>
          <ul className="mt-4 space-y-2.5">{nav.map((n) => <li key={n.href}><a href={n.href} className="hover:text-white">{n.label}</a></li>)}</ul>
        </div>
        <div>
          <p className={title}>Courses</p>
          {courses.length > 0
            ? <ul className="mt-4 space-y-2.5">{courses.slice(0, 6).map((c) => <li key={c.id}><EnrollLink course={c} links={links} className="hover:text-white">{c.title}</EnrollLink></li>)}</ul>
            : <p className="mt-4 text-white/55">Coming soon.</p>}
        </div>
        <div>
          <p className={title}>Contact Us</p>
          {org.address || org.phone || org.email ? (
            <ul className="mt-4 space-y-3.5">
              {org.phone && <li><a href={phoneHref(org.phone)} className="flex items-center gap-3 hover:text-white"><Phone size={16} className="shrink-0 text-white" aria-hidden="true" /> {org.phone}</a></li>}
              {org.email && <li><a href={`mailto:${org.email}`} className="flex items-center gap-3 break-all hover:text-white"><Mail size={16} className="shrink-0 text-white" aria-hidden="true" /> {org.email}</a></li>}
              {org.address && <li className="flex items-start gap-3"><MapPin size={16} className="mt-0.5 shrink-0 text-white" aria-hidden="true" /> {org.address}</li>}
            </ul>
          ) : <p className="mt-4 text-white/55">Contact details will be added soon.</p>}
        </div>
      </Wrap>
      <div className="relative border-t border-white/10">
        <Wrap className="flex flex-wrap items-center justify-between gap-2 py-5 text-xs text-white/55">
          <p>© {new Date().getFullYear()} {org.name}. All rights reserved.</p>
          <p>Website by Kini EduHub</p>
          {credits.map((c) => <PhotoCredit key={c} credit={c} className="w-full text-white/40" />)}
        </Wrap>
      </div>
    </footer>
  );
}
