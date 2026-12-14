import { useState } from "react";
import {
  ArrowRight, Award, BookOpen, CalendarDays, Check, ChevronLeft, ChevronRight, Clock, CreditCard, GraduationCap, LogIn,
  Mail, MapPin, Menu, Monitor, Phone, Quote, UserCheck, Users, X,
} from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import { EnrollLink, LogoMark, PhotoCredit } from "./shared";
import { dateText, feeText, initials, placeLine, SAMPLE_PHOTOS, toDate } from "./siteFormat";
import { CONTACT_ID, ContactUsSection, GetInTouchBand } from "./ContactSections";

/**
 * Template 3, "Tech Academy": a bold IT-company look in charcoal and amber (info bar, photo hero with stat boxes,
 * about collage, dark course cards, amber ticker, why-choose-us steps, batches, fee cards, testimonials).
 * Every course, fee, batch, count, mentor, testimonial and contact detail comes from `site`; sections without
 * data are left out. No partner logos, star ratings, project or client counts, or news: institutes don't publish them here.
 * Colours are written as var(--site-token, default) so an institute's Branding & Theme still applies.
 */

const COURSES_SHOWN = 6;
const PER_PAGE = 2;
const STAT_COLS = ["", "max-w-[16rem]", "max-w-[32rem] sm:grid-cols-2", "max-w-[46rem] sm:grid-cols-3"];
const C = {
  ink: "text-[color:var(--site-text-primary,#1E1F24)]",
  muted: "text-[color:var(--site-text-secondary,#62646C)]",
  border: "border-[color:var(--site-border,#E6E6EA)]",
  amberBg: "bg-[color:var(--site-accent,#F9A51A)]",
  amberText: "text-[color:var(--site-accent,#F9A51A)]",
  dark: "bg-[color:var(--site-header-background,#1E1F24)]",
  soft: "bg-[color:var(--site-surface-secondary,#F5F5F7)]",
};
const btnAmber = "inline-flex items-center justify-center gap-2 bg-[color:var(--site-button-background,#F9A51A)] px-7 py-3.5 text-sm font-bold uppercase tracking-wide text-[color:var(--site-button-text,#1E1F24)] transition hover:bg-[color:var(--site-button-hover,#FFB938)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[color:var(--site-accent,#F9A51A)]/60 focus-visible:ring-offset-2";
const btnGhost = "inline-flex items-center justify-center gap-2 border-2 border-white/70 px-7 py-3 text-sm font-bold uppercase tracking-wide text-white transition hover:bg-white hover:text-[color:var(--site-text-primary,#1E1F24)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white/70";
const plural = (n, one, many) => `${n} ${n === 1 ? one : many}`;
const phoneHref = (phone) => `tel:${phone.replace(/[^\d+]/g, "")}`;
const todayStart = () => { const d = new Date(); d.setHours(0, 0, 0, 0); return d; };
const courseOf = (batch, courses) => courses.find((c) => c.id === batch.courseId) ?? courses.find((c) => c.title === batch.course);
const STEP_ICONS = [BookOpen, CreditCard, UserCheck, GraduationCap];
const KEYFRAMES = `
@keyframes ta-marquee { from { transform: translateX(0) } to { transform: translateX(-50%) } }
.ta-marquee { animation: ta-marquee 45s linear infinite }
@media (prefers-reduced-motion: reduce) { .ta-marquee { animation: none } }
`;

const Wrap = ({ className = "", children }) => <div className={`mx-auto w-full max-w-6xl px-5 sm:px-8 ${className}`}>{children}</div>;

function Eyebrow({ children, light = false }) {
  return (
    <p className={`flex items-center gap-2.5 text-xs font-bold uppercase tracking-[0.2em] ${light ? "text-white/85" : C.amberText}`}>
      <span aria-hidden="true" className={`h-2.5 w-2.5 rotate-45 ${C.amberBg}`} />{children}
    </p>
  );
}

function Heading({ children, light = false, className = "" }) {
  return <h2 className={`mt-3 text-[1.75rem] font-extrabold uppercase leading-tight tracking-tight sm:text-[2.3rem] ${light ? "text-white" : C.ink} ${className}`}>{children}</h2>;
}

// ======================================================================================================

export default function TechAcademy({ site, links }) {
  const { institute: org, courses, mentors, highlights, admissions } = site;
  const testimonials = site.testimonials || [];
  // "Upcoming" = not started yet; the API already leaves out ended and full batches.
  const today = todayStart();
  const batches = site.batches.filter((b) => toDate(b.start) >= today);
  // The institute's own banner when it has one; otherwise credited sample photos.
  const photo = site.banner ?? SAMPLE_PHOTOS.classroom;
  const aboutPhoto = site.banner ?? SAMPLE_PHOTOS.readingHall;
  const sidePhoto = site.banner ?? SAMPLE_PHOTOS.campus;
  const credits = site.banner ? [] : [SAMPLE_PHOTOS.classroom.credit, SAMPLE_PHOTOS.readingHall.credit, SAMPLE_PHOTOS.campus.credit];
  const contactHref = site.contact ? `#${CONTACT_ID}` : "#contact";

  const nav = [
    { href: "#top", label: "Home" },
    { href: "#about", label: "About" },
    { href: "#courses", label: "Courses" },
    batches.length > 0 && { href: "#batches", label: "Batches" },
    courses.length > 0 && { href: "#fees", label: "Fees" },
    { href: contactHref, label: "Contact" },
  ].filter(Boolean);

  return (
    <div id="top" className={`min-h-screen bg-[color:var(--site-background,#FFFFFF)] font-sans ${C.ink} antialiased`}>
      <style>{KEYFRAMES}</style>
      <TopBar org={org} />
      <Header org={org} nav={nav} />
      <Hero org={org} photo={photo} courses={courses} batches={batches} mentors={mentors} contactHref={contactHref} />
      <About org={org} courses={courses} batches={batches} highlights={highlights} photo={aboutPhoto} side={sidePhoto} />
      <Courses courses={courses} links={links} />
      {courses.length > 0 && <Ticker courses={courses} />}
      {admissions.length > 0 && <WhyUs steps={admissions} photo={sidePhoto} />}
      {batches.length > 0 && <Batches batches={batches} courses={courses} links={links} />}
      {courses.length > 0 && <Fees courses={courses} batches={batches} links={links} />}
      {mentors.length > 0 && <Mentors mentors={mentors} />}
      {testimonials.length > 0 && <Testimonials testimonials={testimonials} />}
      <GetInTouchBand data={site.getInTouch} hasContact={Boolean(site.contact)} />
      <ContactUsSection contact={site.contact} links={links} />
      <Footer org={org} nav={nav} courses={courses} credits={credits} />
    </div>
  );
}

// ---------------------------------------------- Top bar, header & hero ----------------------------------------------

function TopBar({ org }) {
  if (!org.address && !org.email && !org.phone) return null;
  return (
    <div className={`hidden ${C.dark} text-[13px] text-white/75 md:block`}>
      <Wrap className="flex h-11 items-center gap-7">
        {org.address && <p className="flex min-w-0 items-center gap-2"><MapPin size={15} className={`shrink-0 ${C.amberText}`} aria-hidden="true" /><span className="truncate">{org.address}</span></p>}
        {org.email && <a href={`mailto:${org.email}`} className="flex items-center gap-2 hover:text-white"><Mail size={15} className={C.amberText} aria-hidden="true" />{org.email}</a>}
        {org.phone && <a href={phoneHref(org.phone)} className="ml-auto flex items-center gap-2 font-semibold text-white"><Phone size={15} className={C.amberText} aria-hidden="true" />{org.phone}</a>}
      </Wrap>
    </div>
  );
}

function Header({ org, nav }) {
  const [open, setOpen] = useState(false);
  return (
    // Sticky under the draft-preview bar when there is one (it sets --site-top).
    <header className={`sticky z-40 border-b ${C.border} bg-white shadow-sm`} style={{ top: "var(--site-top, 0px)" }}>
      <div className="mx-auto flex h-[76px] w-full max-w-6xl items-stretch sm:pr-8">
        {/* The amber logo block with a slanted edge, as in the reference. */}
        <a href="#top" aria-label={`${org.name} home`}
          className={`flex min-w-0 max-w-[70%] items-center gap-3 ${C.amberBg} pl-5 pr-10 text-[color:var(--site-button-text,#1E1F24)] sm:pl-8 [clip-path:polygon(0_0,100%_0,calc(100%-24px)_100%,0_100%)]`}>
          <LogoMark institute={org} className="grid h-10 w-10 shrink-0 place-items-center bg-[color:var(--site-header-background,#1E1F24)] text-sm font-extrabold text-white" imgClassName="h-10 w-auto bg-white p-1" />
          <span className="truncate text-lg font-extrabold uppercase tracking-tight">{org.shortName || org.name}</span>
        </a>
        <nav aria-label="Main" className="ml-auto hidden items-center gap-7 text-sm font-semibold uppercase tracking-wide lg:flex">
          {nav.map((n) => <a key={n.href} href={n.href} className="transition hover:text-[color:var(--site-accent,#F9A51A)]">{n.label}</a>)}
        </nav>
        <div className="ml-auto flex items-center gap-4 pr-5 sm:pr-0 lg:ml-8">
          <a href={ROUTES.AUTH.LOGIN} className="hidden items-center gap-2 text-sm font-semibold hover:text-[color:var(--site-accent,#F9A51A)] sm:inline-flex"><LogIn size={16} aria-hidden="true" /> Login</a>
          <a href="#courses" className="hidden items-center justify-center gap-2 whitespace-nowrap bg-[color:var(--site-header-background,#1E1F24)] px-5 py-3 text-sm font-bold uppercase tracking-wide text-white transition hover:bg-[color:var(--site-accent,#F9A51A)] hover:text-[color:var(--site-button-text,#1E1F24)] sm:inline-flex">Apply Now <ArrowRight size={16} aria-hidden="true" /></a>
          <button type="button" onClick={() => setOpen((o) => !o)} aria-expanded={open} aria-controls="ta-menu" aria-label={open ? "Close menu" : "Open menu"}
            className={`grid h-11 w-11 place-items-center border ${C.border} lg:hidden`}>
            {open ? <X size={20} aria-hidden="true" /> : <Menu size={20} aria-hidden="true" />}
          </button>
        </div>
      </div>
      {open && (
        <nav id="ta-menu" aria-label="Mobile" className={`border-t ${C.border} bg-white lg:hidden`}>
          <Wrap className="flex flex-col py-3">
            {nav.map((n) => <a key={n.href} href={n.href} onClick={() => setOpen(false)} className={`border-b ${C.border} py-3 text-sm font-semibold uppercase tracking-wide last:border-0`}>{n.label}</a>)}
            <a href={ROUTES.AUTH.LOGIN} className="flex items-center gap-2 py-3 text-sm font-semibold sm:hidden"><LogIn size={16} aria-hidden="true" /> Login</a>
            <a href="#courses" onClick={() => setOpen(false)} className={`${btnAmber} mt-2 sm:hidden`}>Apply Now</a>
          </Wrap>
        </nav>
      )}
    </header>
  );
}

function Hero({ org, photo, courses, batches, mentors, contactHref }) {
  const seats = batches.reduce((sum, b) => sum + (Number(b.seatsLeft) || 0), 0);
  const stats = [
    { value: courses.length, label: courses.length === 1 ? "Course offered" : "Courses offered" },
    batches.length > 0 && { value: batches.length, label: batches.length === 1 ? "Upcoming batch" : "Upcoming batches" },
    seats > 0 && { value: seats, label: "Open seats" },
    mentors.length > 0 && { value: mentors.length, label: mentors.length === 1 ? "Mentor" : "Mentors" },
  ].filter(Boolean).slice(0, 3);
  const since = placeLine(org, "since");
  return (
    <section className="relative">
      <div className="relative isolate overflow-hidden bg-[color:var(--site-header-background,#1E1F24)]">
        <img src={photo.src} width={photo.width} height={photo.height} alt="" className="absolute inset-0 -z-10 h-full w-full object-cover opacity-35" />
        <div aria-hidden="true" className="absolute inset-0 -z-10 bg-gradient-to-r from-[#141519] via-[#141519]/85 to-transparent" />
        <Wrap className="pb-36 pt-20 sm:pb-40 sm:pt-28 lg:pb-44">
          <div className="max-w-[44rem]">
            {since && <Eyebrow light>{since}</Eyebrow>}
            <h1 className="mt-5 text-[2.3rem] font-extrabold uppercase leading-[1.08] tracking-tight text-white sm:text-[3.4rem] lg:text-[4rem]">{org.tagline}</h1>
            {org.about && <p className="mt-6 max-w-[36rem] text-base leading-relaxed text-white/75 sm:text-lg">{org.about}</p>}
            <div className="mt-9 flex flex-wrap gap-4">
              <a href="#courses" className={btnAmber}>Explore Courses <ArrowRight size={17} aria-hidden="true" /></a>
              <a href={contactHref} className={btnGhost}>Contact Us</a>
            </div>
          </div>
        </Wrap>
      </div>
      {/* Amber stat boxes overlapping the bottom of the hero (real counts only). */}
      <Wrap className="relative -mt-24 sm:-mt-20">
        <div role="region" aria-label="At a glance" className={`ml-auto grid grid-cols-1 gap-px bg-[color:var(--site-button-text,#1E1F24)]/10 shadow-xl shadow-black/20 ${STAT_COLS[stats.length]}`}>
          {stats.map((s) => (
            <div key={s.label} className={`${C.amberBg} flex items-center gap-4 px-6 py-6 text-[color:var(--site-button-text,#1E1F24)] sm:flex-col sm:items-start sm:gap-1 sm:py-8`}>
              <span className="text-4xl font-extrabold leading-none">{s.value}</span>
              <span className="text-sm font-semibold uppercase tracking-wide">{s.label}</span>
            </div>
          ))}
        </div>
      </Wrap>
    </section>
  );
}

// ---------------------------------------------- About ----------------------------------------------

function About({ org, courses, batches, highlights, photo, side }) {
  const next = batches[0];
  const features = [
    { icon: Monitor, title: plural(courses.length, "career course", "career courses"), text: courses.length ? `From ${courses[0].title}${courses.length > 1 ? ` to ${courses[courses.length - 1].title}` : ""}.` : "New courses are on the way." },
    next ? { icon: CalendarDays, title: `Next batch ${dateText(next.start)}`, text: [next.course, next.timing, next.mode].filter(Boolean).join(" · ") }
      : { icon: CalendarDays, title: "Batches announced soon", text: "Get in touch to hear when the next batch opens." },
  ];
  const checks = highlights.length > 0 ? highlights.map((h) => h.title) : courses.slice(0, 4).map((c) => c.title);
  return (
    <section id="about" className="scroll-mt-24 py-20 sm:py-28">
      <Wrap className="grid items-center gap-14 lg:grid-cols-2 lg:gap-16">
        <div className="relative mx-auto w-full max-w-[34rem] pb-10 pl-6 pt-6 lg:mx-0">
          <div aria-hidden="true" className={`absolute left-0 top-0 h-2/3 w-2/3 ${C.amberBg}`} />
          <img src={photo.src} width={photo.width} height={photo.height} alt={photo.alt} loading="lazy" className="relative aspect-[4/3] w-[85%] object-cover shadow-lg" />
          <img src={side.src} width={side.width} height={side.height} alt="" loading="lazy" className="absolute bottom-0 right-0 aspect-square w-[45%] border-[6px] border-white object-cover shadow-xl" />
          {org.phone && (
            <a href={phoneHref(org.phone)} className={`absolute bottom-2 left-0 flex items-center gap-3 ${C.dark} px-5 py-4 text-white shadow-xl`}>
              <span className={`grid h-10 w-10 place-items-center ${C.amberBg} text-[color:var(--site-button-text,#1E1F24)]`}><Phone size={18} aria-hidden="true" /></span>
              <span className="text-left"><span className="block text-xs uppercase tracking-wide text-white/60">Call anytime</span><span className="block font-bold">{org.phone}</span></span>
            </a>
          )}
        </div>
        <div>
          <Eyebrow>About {org.shortName || org.name}</Eyebrow>
          <Heading>{org.ownTagline || `Learn the skills the tech industry hires for`}</Heading>
          {org.about && <p className={`mt-5 leading-relaxed ${C.muted}`}>{org.about}</p>}
          <div className="mt-8 grid gap-6 sm:grid-cols-2">
            {features.map((f) => (
              <div key={f.title} className="flex gap-4">
                <span className={`grid h-12 w-12 shrink-0 place-items-center ${C.amberBg} text-[color:var(--site-button-text,#1E1F24)]`}><f.icon size={22} aria-hidden="true" /></span>
                <div><p className="font-bold">{f.title}</p>{f.text && <p className={`mt-1 text-sm ${C.muted}`}>{f.text}</p>}</div>
              </div>
            ))}
          </div>
          {checks.length > 0 && (
            <ul className={`mt-8 grid gap-3 border-t ${C.border} pt-8 sm:grid-cols-2`}>
              {checks.slice(0, 6).map((t) => (
                <li key={t} className="flex items-start gap-2.5 text-sm font-semibold"><Check size={18} className={`mt-0.5 shrink-0 ${C.amberText}`} aria-hidden="true" />{t}</li>
              ))}
            </ul>
          )}
          {org.founded && (
            <p className={`mt-8 inline-flex items-center gap-3 border-l-4 border-[color:var(--site-accent,#F9A51A)] ${C.soft} px-5 py-3 text-sm font-semibold`}>
              <Award size={20} className={C.amberText} aria-hidden="true" /> Teaching since {org.founded}{org.city ? ` in ${org.city}` : ""}
            </p>
          )}
        </div>
      </Wrap>
    </section>
  );
}

// ---------------------------------------------- Courses ----------------------------------------------

function CourseArt({ course }) {
  const [failed, setFailed] = useState(false);
  if (course.posterUrl && !failed) {
    return <img src={course.posterUrl} alt="" loading="lazy" onError={() => setFailed(true)} className="h-full w-full object-cover transition duration-500 group-hover:scale-105" />;
  }
  return (
    <div aria-hidden="true" className="grid h-full w-full place-items-center bg-gradient-to-br from-[#2A2B32] to-[#17181C]">
      <Monitor size={56} strokeWidth={1.25} className="text-[color:var(--site-accent,#F9A51A)] opacity-40" />
    </div>
  );
}

function Courses({ courses, links }) {
  const [all, setAll] = useState(false);
  const shown = all ? courses : courses.slice(0, COURSES_SHOWN);
  return (
    <section id="courses" className={`scroll-mt-24 ${C.dark} py-20 text-white sm:py-28`}>
      <Wrap>
        <div className="flex flex-wrap items-end justify-between gap-6">
          <div><Eyebrow>Our courses</Eyebrow><Heading light>Courses that build careers</Heading></div>
          {courses.length > COURSES_SHOWN && (
            <button type="button" onClick={() => setAll((a) => !a)} className={btnAmber}>{all ? "Show fewer" : `See all ${courses.length} courses`}</button>
          )}
        </div>
        {courses.length === 0 ? (
          <p className="mt-10 text-white/65">New courses are coming soon. Get in touch to hear first.</p>
        ) : (
          <div className="mt-12 grid gap-6 sm:grid-cols-2 lg:grid-cols-3">
            {shown.map((c) => (
              <article key={c.id} className="group flex flex-col overflow-hidden bg-[#26272D] transition hover:-translate-y-1 hover:shadow-2xl hover:shadow-black/40">
                <div className="relative aspect-[16/10] overflow-hidden">
                  <CourseArt course={c} />
                  {c.level && <span className={`absolute left-0 top-4 ${C.amberBg} px-3 py-1 text-xs font-bold uppercase tracking-wide text-[color:var(--site-button-text,#1E1F24)]`}>{c.level}</span>}
                </div>
                <div className="flex flex-1 flex-col border-b-4 border-transparent p-6 transition group-hover:border-[color:var(--site-accent,#F9A51A)]">
                  <h3 className="text-xl font-bold">{c.title}</h3>
                  {c.description && <p className="mt-2 line-clamp-2 text-sm text-white/60">{c.description}</p>}
                  {c.duration && <p className="mt-3 flex items-center gap-2 text-sm text-white/70"><Clock size={15} className={C.amberText} aria-hidden="true" />{c.duration}</p>}
                  <div className="mt-auto flex items-center justify-between gap-3 pt-6">
                    <span className={`text-lg font-extrabold ${C.amberText}`}>{feeText(c.fee)}</span>
                    <EnrollLink course={c} links={links} className="inline-flex items-center gap-1.5 text-sm font-bold uppercase tracking-wide text-white hover:text-[color:var(--site-accent,#F9A51A)]">Apply Now <ArrowRight size={15} aria-hidden="true" /></EnrollLink>
                  </div>
                </div>
              </article>
            ))}
          </div>
        )}
      </Wrap>
    </section>
  );
}

function Ticker({ courses }) {
  const items = [...courses, ...courses];
  return (
    <div className={`overflow-hidden ${C.amberBg} py-6 text-[color:var(--site-button-text,#1E1F24)]`} aria-label="Courses we teach">
      <ul className="ta-marquee flex w-max items-center gap-12 whitespace-nowrap text-lg font-extrabold uppercase tracking-wide">
        {items.map((c, i) => (
          <li key={`${c.id}-${i}`} aria-hidden={i >= courses.length} className="flex items-center gap-12">{c.title}<span aria-hidden="true" className="h-2.5 w-2.5 rotate-45 bg-[color:var(--site-button-text,#1E1F24)]" /></li>
        ))}
      </ul>
    </div>
  );
}

// ---------------------------------------------- Why us (admission steps) ----------------------------------------------

function WhyUs({ steps, photo }) {
  return (
    <section id="process" className={`scroll-mt-24 overflow-hidden ${C.soft}`}>
      <div className="mx-auto grid w-full max-w-6xl lg:grid-cols-2">
        <div className="px-5 py-20 sm:px-8 sm:py-28">
          <Eyebrow>Why choose us</Eyebrow>
          <Heading>How admission works</Heading>
          <ol className="mt-10 space-y-8">
            {steps.map((s, i) => {
              const Icon = STEP_ICONS[i % STEP_ICONS.length];
              return (
                <li key={s.title} className="flex gap-5">
                  <span className={`relative grid h-16 w-16 shrink-0 place-items-center ${C.dark} text-[color:var(--site-accent,#F9A51A)]`}>
                    <Icon size={26} aria-hidden="true" />
                    <span className={`absolute -right-2 -top-2 grid h-6 w-6 place-items-center ${C.amberBg} text-xs font-extrabold text-[color:var(--site-button-text,#1E1F24)]`}>{i + 1}</span>
                  </span>
                  <div><p className="text-lg font-bold">{s.title}</p>{s.text && <p className={`mt-1 text-sm leading-relaxed ${C.muted}`}>{s.text}</p>}</div>
                </li>
              );
            })}
          </ol>
        </div>
        <div className="relative hidden min-h-[28rem] lg:block">
          <img src={photo.src} width={photo.width} height={photo.height} alt="" loading="lazy" className="absolute inset-0 h-full w-full object-cover [clip-path:polygon(18%_0,100%_0,100%_100%,0_100%)]" />
          <div aria-hidden="true" className={`absolute inset-y-0 left-[9%] w-3 -skew-x-[10deg] ${C.amberBg}`} />
        </div>
      </div>
    </section>
  );
}

// ---------------------------------------------- Batches ----------------------------------------------

function Batches({ batches, courses, links }) {
  return (
    <section id="batches" className="scroll-mt-24 py-20 sm:py-28">
      <Wrap>
        <div className="text-center"><div className="flex justify-center"><Eyebrow>Upcoming batches</Eyebrow></div><Heading>Pick your start date</Heading></div>
        <ul className="mt-12 grid gap-6 md:grid-cols-2 lg:grid-cols-3">
          {batches.slice(0, 6).map((b) => {
            const course = courseOf(b, courses);
            const d = toDate(b.start);
            return (
              <li key={b.id} className={`flex border ${C.border} bg-white shadow-sm transition hover:shadow-lg`}>
                <div className={`flex w-24 shrink-0 flex-col items-center justify-center ${C.dark} py-6 text-white`}>
                  <span className={`text-3xl font-extrabold ${C.amberText}`}>{d ? d.getDate() : "–"}</span>
                  <span className="text-xs font-bold uppercase tracking-wide">{d ? d.toLocaleString("en", { month: "short", year: "numeric" }) : ""}</span>
                </div>
                <div className="flex min-w-0 flex-1 flex-col p-5">
                  <p className="font-bold">{b.course}</p>
                  <p className={`mt-1 text-sm ${C.muted}`}>{[b.timing, b.mode].filter(Boolean).join(" · ")}</p>
                  <div className="mt-auto flex items-center justify-between gap-3 pt-4">
                    <span className="flex items-center gap-1.5 text-xs font-semibold"><Users size={14} className={C.amberText} aria-hidden="true" />{plural(b.seatsLeft, "seat", "seats")} left</span>
                    {course && <EnrollLink course={course} links={links} className="text-xs font-bold uppercase tracking-wide hover:text-[color:var(--site-accent,#F9A51A)]">Apply →</EnrollLink>}
                  </div>
                </div>
              </li>
            );
          })}
        </ul>
      </Wrap>
    </section>
  );
}

// ---------------------------------------------- Fees ----------------------------------------------

function Fees({ courses, batches, links }) {
  const plans = courses.slice(0, 3);
  return (
    <section id="fees" className={`scroll-mt-24 ${C.soft} py-20 sm:py-28`}>
      <Wrap>
        <div className="text-center"><div className="flex justify-center"><Eyebrow>Course fees</Eyebrow></div><Heading>Clear fees, no surprises</Heading></div>
        <div className="mt-12 grid items-stretch gap-6 md:grid-cols-3">
          {plans.map((c, i) => {
            const featured = plans.length === 3 ? i === 1 : i === 0;
            const next = batches.find((b) => courseOf(b, courses)?.id === c.id);
            const rows = [
              c.duration && `Duration: ${c.duration}`,
              c.level && `Level: ${c.level}`,
              next?.mode && `Mode: ${next.mode}`,
              next && `Next batch: ${dateText(next.start)}`,
            ].filter(Boolean);
            return (
              <article key={c.id} className={`flex flex-col p-8 shadow-sm ${featured ? `${C.dark} text-white md:-my-4 md:py-12` : "bg-white"}`}>
                <h3 className="text-lg font-bold uppercase tracking-wide">{c.title}</h3>
                <p className={`mt-5 text-4xl font-extrabold ${featured ? C.amberText : ""}`}>{feeText(c.fee)}</p>
                <ul className={`mt-6 flex-1 space-y-3 border-t pt-6 text-sm ${featured ? "border-white/15 text-white/80" : `${C.border} ${C.muted}`}`}>
                  {rows.map((r) => <li key={r} className="flex items-start gap-2.5"><Check size={17} className={`mt-0.5 shrink-0 ${C.amberText}`} aria-hidden="true" />{r}</li>)}
                </ul>
                <EnrollLink course={c} links={links} className={`${btnAmber} mt-8 w-full`}>Apply Now</EnrollLink>
              </article>
            );
          })}
        </div>
        {courses.length > plans.length && <p className={`mt-10 text-center text-sm ${C.muted}`}>Fees for every course are listed under <a href="#courses" className="font-bold underline underline-offset-4">Courses</a>.</p>}
      </Wrap>
    </section>
  );
}

// ---------------------------------------------- Mentors & testimonials ----------------------------------------------

function Mentors({ mentors }) {
  return (
    <section id="mentors" className="scroll-mt-24 py-20 sm:py-28">
      <Wrap>
        <div className="text-center"><div className="flex justify-center"><Eyebrow>Our mentors</Eyebrow></div><Heading>Learn from people who do the work</Heading></div>
        <ul className={`mx-auto mt-12 grid gap-6 sm:grid-cols-2 ${mentors.length % 3 === 0 ? "max-w-[56rem] lg:grid-cols-3" : "lg:grid-cols-4"}`}>
          {mentors.map((m, i) => (
            <li key={`${m.name}-${i}`} className={`group border ${C.border} bg-white p-6 text-center transition hover:border-[color:var(--site-accent,#F9A51A)]`}>
              <span className={`mx-auto grid h-20 w-20 place-items-center ${C.dark} text-2xl font-extrabold text-[color:var(--site-accent,#F9A51A)]`}>{initials(m.name)}</span>
              <p className="mt-5 font-bold">{m.name}</p>
              {m.role && <p className={`text-sm font-semibold ${C.amberText}`}>{m.role}</p>}
              {m.experience && <p className={`mt-2 text-sm ${C.muted}`}>{m.experience}</p>}
            </li>
          ))}
        </ul>
      </Wrap>
    </section>
  );
}

function Testimonials({ testimonials }) {
  const pages = Math.ceil(testimonials.length / PER_PAGE);
  const [page, setPage] = useState(0);
  const shown = testimonials.slice(page * PER_PAGE, page * PER_PAGE + PER_PAGE);
  const go = (d) => setPage((p) => (p + d + pages) % pages);
  return (
    <section id="testimonials" className={`scroll-mt-24 ${C.dark} py-20 text-white sm:py-28`}>
      <Wrap>
        <div className="flex flex-wrap items-end justify-between gap-6">
          <div><Eyebrow>Testimonials</Eyebrow><Heading light>What our students say</Heading></div>
          {pages > 1 && (
            <div className="flex gap-3">
              <button type="button" onClick={() => go(-1)} aria-label="Previous testimonials" className="grid h-12 w-12 place-items-center border border-white/25 transition hover:bg-[color:var(--site-accent,#F9A51A)] hover:text-[color:var(--site-button-text,#1E1F24)]"><ChevronLeft size={20} aria-hidden="true" /></button>
              <button type="button" onClick={() => go(1)} aria-label="Next testimonials" className="grid h-12 w-12 place-items-center border border-white/25 transition hover:bg-[color:var(--site-accent,#F9A51A)] hover:text-[color:var(--site-button-text,#1E1F24)]"><ChevronRight size={20} aria-hidden="true" /></button>
            </div>
          )}
        </div>
        <div className="mt-12 grid gap-6 md:grid-cols-2">
          {shown.map((t, i) => (
            <figure key={`${t.name}-${page}-${i}`} className="relative flex flex-col bg-[#26272D] p-8">
              <Quote size={40} className={`absolute right-6 top-6 ${C.amberText} opacity-60`} aria-hidden="true" />
              <blockquote className="flex-1 pr-10 leading-relaxed text-white/80">{t.quote}</blockquote>
              <figcaption className="mt-6 flex items-center gap-4 border-t border-white/10 pt-6">
                <span className={`grid h-12 w-12 place-items-center ${C.amberBg} font-extrabold text-[color:var(--site-button-text,#1E1F24)]`}>{initials(t.name)}</span>
                <span><span className="block font-bold">{t.name}</span>{t.detail && <span className="block text-sm text-white/55">{t.detail}</span>}</span>
              </figcaption>
            </figure>
          ))}
        </div>
      </Wrap>
    </section>
  );
}

// ---------------------------------------------- Footer ----------------------------------------------

function Footer({ org, nav, courses, credits }) {
  return (
    <footer id="contact" className="bg-[color:var(--site-footer-background,#17181C)] text-sm text-white/65">
      <Wrap className="grid gap-10 py-16 sm:grid-cols-2 lg:grid-cols-[1.4fr_1fr_1fr_1.3fr]">
        <div>
          <p className="flex items-center gap-3 text-lg font-extrabold uppercase text-white">
            <LogoMark institute={org} className={`grid h-10 w-10 shrink-0 place-items-center ${C.amberBg} text-sm font-extrabold text-[color:var(--site-button-text,#1E1F24)]`} imgClassName="h-10 w-auto bg-white p-1" />
            {org.shortName || org.name}
          </p>
          {org.tagline && <p className="mt-4 leading-relaxed">{org.tagline}</p>}
        </div>
        <div>
          <p className="font-bold uppercase tracking-wide text-white">Quick links</p>
          <ul className="mt-5 space-y-2.5">{nav.map((n) => <li key={n.href}><a href={n.href} className="hover:text-[color:var(--site-accent,#F9A51A)]">{n.label}</a></li>)}</ul>
        </div>
        {courses.length > 0 && (
          <div>
            <p className="font-bold uppercase tracking-wide text-white">Courses</p>
            <ul className="mt-5 space-y-2.5">{courses.slice(0, 6).map((c) => <li key={c.id}><a href="#courses" className="hover:text-[color:var(--site-accent,#F9A51A)]">{c.title}</a></li>)}</ul>
          </div>
        )}
        <div>
          <p className="font-bold uppercase tracking-wide text-white">Contact</p>
          <ul className="mt-5 space-y-3">
            {org.address && <li className="flex items-start gap-2.5"><MapPin size={16} className={`mt-0.5 shrink-0 ${C.amberText}`} aria-hidden="true" />{org.address}</li>}
            {org.phone && <li><a href={phoneHref(org.phone)} className="flex items-center gap-2.5 hover:text-white"><Phone size={16} className={C.amberText} aria-hidden="true" />{org.phone}</a></li>}
            {org.email && <li><a href={`mailto:${org.email}`} className="flex items-center gap-2.5 break-all hover:text-white"><Mail size={16} className={`shrink-0 ${C.amberText}`} aria-hidden="true" />{org.email}</a></li>}
          </ul>
        </div>
      </Wrap>
      <div className="border-t border-white/10">
        <Wrap className="flex flex-wrap items-center justify-between gap-3 py-5 text-xs">
          <p>© {new Date().getFullYear()} {org.name} · Website by Kini EduHub</p>
          {credits.map((c) => <PhotoCredit key={c} credit={c} className="w-full text-white/35" />)}
        </Wrap>
      </div>
    </footer>
  );
}
