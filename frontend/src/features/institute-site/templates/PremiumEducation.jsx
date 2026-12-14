import { ArrowUpRight, Mail, MapPin, Phone } from "lucide-react";
import { EnrollLink, LogoMark, PhotoCredit } from "./shared";
import { courseMeta, dateText, feeText, initials, placeLine, SAMPLE_PHOTOS, toDate } from "./siteFormat";
import { ContactUsSection, GetInTouchBand } from "./ContactSections";

const display = { fontFamily: "Georgia, 'Times New Roman', serif" };

/** Template 4, "Premium Education": campus style. Full-bleed photo, maroon and cream, refined programme rows. */
export default function PremiumEducation({ site, links }) {
  const { institute: org, courses, batches, mentors, highlights, admissions } = site;
  const testimonials = site.testimonials || [];
  // The institute's own banner (6C) when it has one; the sample photo only in sample previews.
  const photo = site.banner ?? (site.sample ? SAMPLE_PHOTOS.campus : null);
  return (
    <div className="bg-[color:var(--site-surface-secondary,#f7f1e8)] text-[color:var(--site-text-primary,#2a1d1a)]">
      <section id="top" className="relative isolate min-h-[640px] text-white">
        {photo && <img src={photo.src} width={photo.width} height={photo.height} alt={photo.alt} className="absolute inset-0 -z-10 h-full w-full object-cover" />}
        <div className={`absolute inset-0 -z-10 ${photo ? "bg-gradient-to-t from-[color:var(--site-footer-background,#2a0f12)] via-[color:var(--site-footer-background,#2a0f12)]/70 to-[color:var(--site-footer-background,#2a0f12)]/55" : "bg-gradient-to-br from-[color:var(--site-primary,#7a1f2b)] to-[color:var(--site-footer-background,#2a0f12)]"}`} />
        <header className="mx-auto flex h-20 max-w-6xl items-center gap-6 px-5">
          <a href="#top" className="flex items-center gap-3">
            <LogoMark institute={org} className="grid h-11 w-11 place-items-center rounded-full border border-white/70 text-sm" />
            <span className="text-xl" style={display}>{org.name}</span>
          </a>
          <nav className="ml-auto hidden gap-8 text-sm md:flex">
            <a href="#programmes" className="hover:text-[color:var(--site-accent-light,#f0c987)]">Programmes</a>
            <a href="#intakes" className="hover:text-[color:var(--site-accent-light,#f0c987)]">Intakes</a>
            {mentors.length > 0 && <a href="#faculty" className="hover:text-[color:var(--site-accent-light,#f0c987)]">Faculty</a>}
            <a href="#contact" className="hover:text-[color:var(--site-accent-light,#f0c987)]">Visit us</a>
          </nav>
        </header>
        <div className="mx-auto max-w-6xl px-5 pb-36 pt-24 md:pt-32">
          {placeLine(org) && <p className="mb-6 text-sm uppercase tracking-[0.35em] text-[color:var(--site-accent-light,#f0c987)]">{placeLine(org)}</p>}
          <h1 className="max-w-3xl text-5xl leading-[1.05] md:text-7xl" style={display}>{org.tagline}</h1>
          <a href="#programmes" className="mt-10 inline-flex items-center gap-2 border-b-2 border-[color:var(--site-accent-light,#f0c987)] pb-1 text-lg">Discover our programmes <ArrowUpRight size={20} /></a>
        </div>
        {courses.length > 0 && <div className="absolute inset-x-0 bottom-0 border-t border-white/15 bg-[color:var(--site-footer-background,#2a0f12)]/70 backdrop-blur">
          <div className="mx-auto grid max-w-6xl grid-cols-2 px-5 md:grid-cols-4">
            {courses.slice(0, 4).map((c) => (
              <a key={c.id} href="#programmes" className="border-white/10 px-2 py-5 text-sm hover:bg-white/5 md:border-r md:px-5 md:last:border-r-0">
                {(c.category || c.level) && <span className="block text-xs uppercase tracking-wider text-[color:var(--site-accent-light,#f0c987)]">{c.category || c.level}</span>}
                <span className="block font-semibold">{c.title}</span>
              </a>
            ))}
          </div>
        </div>}
      </section>

      <section className="mx-auto grid max-w-6xl gap-12 px-5 py-24 lg:grid-cols-[1fr_1.4fr]">
        <h2 className="text-4xl leading-tight text-[color:var(--site-link-color,#7a1f2b)] md:text-5xl" style={display}>An education that opens doors.</h2>
        <div>
          {org.about && <p className="mb-10 text-lg leading-relaxed">{org.about}</p>}
          <div className="grid gap-8 sm:grid-cols-2">
            {highlights.map((h) => (
              <div key={h.title} className="border-t border-[color:var(--site-border,#d9c9b0)] pt-4">
                <p className="text-lg text-[color:var(--site-link-color,#7a1f2b)]" style={display}>{h.title}</p>
                <p className="mt-1 text-sm text-[color:var(--site-text-secondary,#6b5a52)]">{h.text}</p>
              </div>
            ))}
          </div>
        </div>
      </section>

      <section id="programmes" className="bg-white py-24">
        <div className="mx-auto max-w-6xl px-5">
          <h2 className="text-4xl text-[color:var(--site-link-color,#7a1f2b)] md:text-5xl" style={display}>Programmes</h2>
          <div className="mt-12 divide-y divide-[color:var(--site-border,#eadfce)] border-y border-[color:var(--site-border,#eadfce)]">
            {courses.map((c, i) => (
              <article key={c.id} className="grid items-center gap-4 py-7 md:grid-cols-[60px_1.6fr_1fr_1fr_auto]">
                <span className="text-2xl text-[color:var(--site-accent,#c9a36b)]" style={display}>{String(i + 1).padStart(2, "0")}</span>
                <div><h3 className="text-2xl" style={display}>{c.title}</h3>{c.level && <p className="text-sm text-[color:var(--site-text-secondary,#6b5a52)]">{c.level}</p>}</div>
                <p className="text-sm text-[color:var(--site-text-secondary,#6b5a52)]">{courseMeta(c)}</p>
                <p className="text-lg font-semibold">{feeText(c.fee)}</p>
                <EnrollLink course={c} links={links} className="inline-flex items-center gap-1 bg-[color:var(--site-primary,#7a1f2b)] px-5 py-2.5 text-sm font-semibold text-white hover:bg-[color:var(--site-primary-hover,#5f1520)]">Apply <ArrowUpRight size={15} /></EnrollLink>
              </article>
            ))}
          </div>
          {courses.length === 0 && <p className="mt-8 text-[color:var(--site-text-secondary,#6b5a52)]">New programmes will be announced soon.</p>}
        </div>
      </section>

      {(admissions.length > 0 || batches.length > 0) && <section id="intakes" className="mx-auto grid max-w-6xl gap-12 px-5 py-24 lg:grid-cols-2">
        <div>
          <h2 className="text-4xl text-[color:var(--site-link-color,#7a1f2b)] md:text-5xl" style={display}>Upcoming intakes</h2>
          {batches.length > 0 && <p className="mt-4 text-[color:var(--site-text-secondary,#6b5a52)]">Seats are limited in every batch. Apply early to keep yours.</p>}
          {admissions.length > 0 && <ol className="mt-10 space-y-5">
            {admissions.map((s, i) => (
              <li key={s.title} className="flex gap-4"><span className="text-[color:var(--site-accent,#c9a36b)]" style={display}>{i + 1}.</span><span><b>{s.title}.</b> <span className="text-[color:var(--site-text-secondary,#6b5a52)]">{s.text}</span></span></li>
            ))}
          </ol>}
        </div>
        <ul className="space-y-4">
          {batches.map((b) => (
            <li key={b.id} className="flex items-center gap-5 bg-white p-5 shadow-sm">
              <span className="w-20 shrink-0 text-center text-[color:var(--site-link-color,#7a1f2b)]" style={display}>
                <span className="block text-3xl leading-none">{toDate(b.start).getDate()}</span>
                <span className="text-xs uppercase tracking-wider">{toDate(b.start).toLocaleDateString("en-IN", { month: "short", year: "numeric" })}</span>
              </span>
              <span><span className="block text-lg" style={display}>{b.course}</span><span className="text-sm text-[color:var(--site-text-secondary,#6b5a52)]">{[b.timing, b.mode, `${b.seatsLeft} seats left`].filter(Boolean).join(" · ")}</span></span>
            </li>
          ))}
        </ul>
      </section>}

      {mentors.length > 0 && <section id="faculty" className="bg-[color:var(--site-primary,#7a1f2b)] py-24 text-white">
        <div className="mx-auto max-w-6xl px-5">
          <h2 className="text-4xl md:text-5xl" style={display}>Our faculty</h2>
          <div className="mt-12 grid gap-10 sm:grid-cols-3">
            {mentors.map((m, i) => (
              <div key={`${m.name}-${i}`}>
                <span className="grid h-20 w-20 place-items-center rounded-full border border-[color:var(--site-accent-light,#f0c987)] text-2xl text-[color:var(--site-accent-light,#f0c987)]" style={display}>{initials(m.name)}</span>
                <p className="mt-5 text-2xl" style={display}>{m.name}</p>
                <p className="text-sm uppercase tracking-wider text-[color:var(--site-accent-light,#f0c987)]">{m.role}</p>
                {m.experience && <p className="mt-2 text-white/80">{m.experience}</p>}
              </div>
            ))}
          </div>
        </div>
      </section>}

      {testimonials.length > 0 && <section id="testimonials" className="bg-[color:var(--site-background,#fbf7f0)] py-24">
        <div className="mx-auto max-w-5xl px-5">
          <h2 className="text-4xl text-[color:var(--site-text-primary,#2a0f12)] md:text-5xl" style={display}>Voices of our alumni</h2>
          <div className="mt-12 space-y-14">
            {testimonials.map((t, i) => (
              <figure key={`${t.name}-${i}`} className="grid gap-4 md:grid-cols-[1fr_3fr]">
                <figcaption className="text-sm md:pt-2">
                  <span className="block text-lg text-[color:var(--site-link-color,#7a1f2b)]" style={display}>{t.name}</span>
                  {t.detail && <span className="block uppercase tracking-wider text-[color:var(--site-text-secondary,#8b6f4e)]">{t.detail}</span>}
                </figcaption>
                <blockquote className="text-2xl leading-snug text-[color:var(--site-text-primary,#2a0f12)] md:text-3xl" style={display}>“{t.quote}”</blockquote>
              </figure>
            ))}
          </div>
        </div>
      </section>}

      <GetInTouchBand data={site.getInTouch} hasContact={Boolean(site.contact)} />
      <ContactUsSection contact={site.contact} links={links} />

      <footer id="contact" className="bg-[color:var(--site-footer-background,#2a0f12)] text-sm text-white/75">
        <div className="mx-auto grid max-w-6xl gap-8 px-5 py-14 md:grid-cols-3">
          <div><p className="text-2xl text-white" style={display}>{org.name}</p>{batches[0] && <p className="mt-2">Next intake {dateText(batches[0].start)}</p>}</div>
          {org.address ? <p className="flex items-start gap-2"><MapPin size={16} className="mt-0.5 shrink-0" /> {org.address}</p> : <span />}
          <div className="space-y-1">{org.phone && <p className="flex items-center gap-2"><Phone size={15} /> {org.phone}</p>}{org.email && <p className="flex items-center gap-2"><Mail size={15} /> {org.email}</p>}</div>
        </div>
        <div className="border-t border-white/10 py-4 text-center text-xs text-white/50">
          © {new Date().getFullYear()} {org.name} · Website by Kini EduHub
          {photo && <PhotoCredit credit={photo.credit} className="mt-1" />}
        </div>
      </footer>
    </div>
  );
}
