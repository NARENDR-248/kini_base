import { useState } from "react";
import { ArrowRight, CheckCircle2, Loader2, Mail, MapPin, MessageCircle, Navigation, Phone, Send, UserRound } from "lucide-react";

/**
 * "Get in Touch" and "Contact Us" on an institute website (every template). Both appear only when the
 * institute turned them on; every detail comes from `site` and empty ones are left out. The form posts to
 * the live site's own address (links.enquire); in a preview there is nowhere to send it, so it says so.
 */

export const CONTACT_ID = "contact-us";

const LIMITS = { name: 100, email: 150, phone: 20, subject: 150, message: 2000 };
const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const PHONE = /^\+?[0-9\s\-()]+$/;

const navy = "#103957", navyDark = "#092B45", orange = "#FF981A";

/** Navy call-to-action band. Its button scrolls to Contact Us, or calls / messages / emails when set up that way. */
export function GetInTouchBand({ data, hasContact }) {
  if (!data) return null;
  const external = data.buttonLink?.startsWith("https://");
  const href = data.buttonLink ?? `#${hasContact ? CONTACT_ID : "contact"}`;
  const Icon = data.buttonAction === "phone" ? Phone : data.buttonAction === "whatsapp" ? MessageCircle : data.buttonAction === "email" ? Mail : ArrowRight;
  return (
    <section aria-labelledby="get-in-touch-title" className={`px-5 pt-14 sm:px-8 lg:pt-20 ${hasContact ? "pb-0" : "pb-14 lg:pb-20"}`} style={{ background: "#F5F7FA" }}>
      <div className="relative mx-auto max-w-7xl overflow-hidden rounded-[28px] px-7 py-12 text-white sm:px-12 lg:flex lg:items-center lg:justify-between lg:gap-12 lg:py-14" style={{ background: navy }}>
        <div aria-hidden="true" className="absolute -right-20 -top-24 h-72 w-72 rounded-full" style={{ background: orange, opacity: 0.92 }} />
        <div aria-hidden="true" className="absolute -bottom-24 right-48 h-48 w-48 rounded-full border-[12px]" style={{ borderColor: "rgba(255,177,59,0.35)" }} />
        <div aria-hidden="true" className="absolute inset-0 opacity-[0.07]" style={{ backgroundImage: "radial-gradient(circle at 1px 1px, #fff 1px, transparent 0)", backgroundSize: "26px 26px" }} />
        <div className="relative max-w-2xl">
          <p className="text-sm font-bold uppercase tracking-[0.18em]" style={{ color: "#FFB13B" }}>We&apos;re here to help</p>
          <h2 id="get-in-touch-title" className="mt-3 text-3xl font-bold leading-tight sm:text-[2.5rem]">{data.heading}</h2>
          <p className="mt-4 text-lg leading-relaxed text-white/80">{data.description}</p>
          {data.message && <p className="mt-3 text-[15px] text-white/65">{data.message}</p>}
        </div>
        <a href={href} {...(external ? { target: "_blank", rel: "noopener noreferrer" } : {})}
          className="relative mt-8 inline-flex shrink-0 items-center justify-center gap-2 rounded-xl bg-white px-7 py-3.5 text-[15px] font-bold transition hover:-translate-y-0.5 hover:shadow-lg focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white/70 motion-reduce:hover:translate-y-0 lg:mt-0"
          style={{ color: navyDark }}>
          {data.buttonText} <Icon size={18} aria-hidden="true" />
        </a>
      </div>
    </section>
  );
}

function InfoCard({ Icon, label, children, href, external }) {
  const body = (
    <>
      <span className="grid h-11 w-11 shrink-0 place-items-center rounded-xl" style={{ background: "rgba(255,152,26,0.14)", color: "#B45309" }}><Icon size={20} aria-hidden="true" /></span>
      <span className="min-w-0">
        <span className="block text-xs font-bold uppercase tracking-[0.14em] text-[color:var(--site-text-secondary,#68778A)]">{label}</span>
        <span className="mt-1 block break-words text-[15px] font-semibold text-[color:var(--site-text-primary,#172B45)]">{children}</span>
      </span>
    </>
  );
  const cls = "flex items-start gap-4 rounded-2xl border border-[color:var(--site-border,#E6EBF0)] bg-white p-5 transition";
  return href
    ? <a href={href} {...(external ? { target: "_blank", rel: "noopener noreferrer" } : {})} className={`${cls} hover:border-[color:var(--site-accent,#FF981A)]/50 hover:shadow-[0_18px_36px_-26px_rgba(16,57,87,0.6)]`}>{body}</a>
    : <div className={cls}>{body}</div>;
}

function validate(v, form) {
  const e = {};
  const name = v.name.trim(), email = v.email.trim(), phone = v.phone.trim(), message = v.message.trim();
  if (name.length < 2) e.name = "Enter your name.";
  if (!EMAIL.test(email)) e.email = "Enter a valid email address.";
  if (form.phone && phone && (!PHONE.test(phone) || phone.replace(/\D/g, "").length < 7 || phone.replace(/\D/g, "").length > 15)) e.phone = "Enter a valid phone number (a country code like +91 is fine).";
  if (message.length < 10) e.message = "Write at least 10 characters.";
  return e;
}

const fieldCls = (bad) => `w-full rounded-xl border bg-white px-4 py-3 text-[15px] text-[color:var(--site-text-primary,#172B45)] outline-none transition placeholder:text-[#9AA5B1] focus:border-[color:var(--site-accent,#FF981A)] focus:ring-2 focus:ring-[color:var(--site-accent,#FF981A)]/25 disabled:bg-[color:var(--site-background,#F5F7FA)] ${bad ? "border-rose-400" : "border-[color:var(--site-border,#E6EBF0)]"}`;

function FieldError({ k, errors }) {
  return errors[k] ? <span id={`cf-${k}-error`} className="mt-1 block text-sm font-medium text-rose-600">{errors[k]}</span> : null;
}

function ContactForm({ form, links }) {
  const empty = { name: "", email: "", phone: "", subject: "", message: "", website: "" };
  const [values, setValues] = useState(empty);
  const [errors, setErrors] = useState({});
  const [status, setStatus] = useState({ state: "idle", message: "" });
  const canSend = Boolean(links?.enquire);
  const set = (k) => (e) => { setValues((v) => ({ ...v, [k]: e.target.value })); if (errors[k]) setErrors((x) => ({ ...x, [k]: undefined })); };

  const submit = async (e) => {
    e.preventDefault();
    const found = validate(values, form);
    setErrors(found);
    if (Object.keys(found).length > 0 || !canSend) return;
    setStatus({ state: "sending", message: "" });
    try {
      const r = await links.enquire({ ...values, phone: form.phone ? values.phone : "", subject: form.subject ? values.subject : "" });
      setValues(empty);
      setStatus({ state: "sent", message: r?.message || "Thanks! Your message has been sent." });
    } catch (err) {
      const data = err?.response?.data;
      if (data?.errors) setErrors(data.errors);
      setStatus({ state: "error", message: err?.response?.status === 429 ? "Too many messages from your connection. Please try again in a few minutes." : data?.message || "Your message couldn't be sent. Please try again." });
    }
  };

  if (status.state === "sent") {
    return (
      <div role="status" className="flex h-full flex-col items-center justify-center rounded-[24px] border border-[color:var(--site-border,#E6EBF0)] bg-white p-10 text-center">
        <CheckCircle2 size={48} className="text-emerald-500" aria-hidden="true" />
        <p className="mt-4 text-2xl font-bold text-[color:var(--site-text-primary,#172B45)]">Message sent</p>
        <p className="mt-2 max-w-sm text-[15px] text-[color:var(--site-text-secondary,#68778A)]">{status.message}</p>
        <button type="button" onClick={() => setStatus({ state: "idle", message: "" })} className="mt-6 text-[15px] font-semibold text-[color:var(--site-link-color,#103957)] underline">Send another message</button>
      </div>
    );
  }

  const aria = (k) => ({ "aria-invalid": Boolean(errors[k]), "aria-describedby": errors[k] ? `cf-${k}-error` : undefined });

  return (
    <form noValidate onSubmit={submit} className="rounded-[24px] border border-[color:var(--site-border,#E6EBF0)] bg-white p-6 shadow-[0_30px_60px_-44px_rgba(16,57,87,0.55)] sm:p-8">
      <p className="text-xl font-bold text-[color:var(--site-text-primary,#172B45)]">Send us a message</p>
      <p className="mt-1 text-sm text-[color:var(--site-text-secondary,#68778A)]">Fields marked * are required.</p>
      {/* Spam trap: hidden from people and screen readers. */}
      <div aria-hidden="true" className="absolute -left-[9999px] h-0 w-0 overflow-hidden">
        <label>Website<input tabIndex={-1} autoComplete="off" value={values.website} onChange={set("website")} /></label>
      </div>
      <div className="mt-6 grid gap-4 sm:grid-cols-2">
        <label className="block text-sm font-semibold text-[color:var(--site-text-primary,#172B45)]">Full name *
          <input value={values.name} onChange={set("name")} maxLength={LIMITS.name} autoComplete="name" placeholder="Your full name" className={`${fieldCls(errors.name)} mt-1.5`} {...aria("name")} /><FieldError k="name" errors={errors} />
        </label>
        <label className="block text-sm font-semibold text-[color:var(--site-text-primary,#172B45)]">Email *
          <input type="email" value={values.email} onChange={set("email")} maxLength={LIMITS.email} autoComplete="email" placeholder="you@example.com" className={`${fieldCls(errors.email)} mt-1.5`} {...aria("email")} /><FieldError k="email" errors={errors} />
        </label>
        {form.phone && (
          <label className={`block text-sm font-semibold text-[color:var(--site-text-primary,#172B45)] ${form.subject ? "" : "sm:col-span-2"}`}>Phone
            <input type="tel" inputMode="tel" value={values.phone} onChange={set("phone")} maxLength={LIMITS.phone} autoComplete="tel" placeholder="+91 98765 43210" className={`${fieldCls(errors.phone)} mt-1.5`} {...aria("phone")} /><FieldError k="phone" errors={errors} />
          </label>
        )}
        {form.subject && (
          <label className={`block text-sm font-semibold text-[color:var(--site-text-primary,#172B45)] ${form.phone ? "" : "sm:col-span-2"}`}>Subject
            <input value={values.subject} onChange={set("subject")} maxLength={LIMITS.subject} placeholder="e.g. Course details" className={`${fieldCls(errors.subject)} mt-1.5`} {...aria("subject")} /><FieldError k="subject" errors={errors} />
          </label>
        )}
        <label className="block text-sm font-semibold text-[color:var(--site-text-primary,#172B45)] sm:col-span-2">
          <span className="flex justify-between">Message * <span className="font-normal text-[#9AA5B1]">{values.message.length}/{LIMITS.message}</span></span>
          <textarea rows={5} value={values.message} onChange={set("message")} maxLength={LIMITS.message} placeholder="Tell us what you'd like to know (at least 10 characters)" className={`${fieldCls(errors.message)} mt-1.5 resize-y`} {...aria("message")} /><FieldError k="message" errors={errors} />
        </label>
      </div>
      {status.state === "error" && <p role="alert" className="mt-4 rounded-xl bg-rose-50 px-4 py-3 text-sm font-medium text-rose-700">{status.message}</p>}
      {!canSend && <p className="mt-4 rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-900">Preview: the form sends messages on your published website.</p>}
      <button type="submit" disabled={status.state === "sending" || !canSend}
        className="mt-6 inline-flex w-full items-center justify-center gap-2 rounded-xl px-6 py-3.5 text-[15px] font-bold transition hover:brightness-105 disabled:opacity-60 sm:w-auto" style={{ background: orange, color: navyDark }}>
        {status.state === "sending" ? <Loader2 size={18} className="animate-spin" aria-hidden="true" /> : <Send size={18} aria-hidden="true" />}
        {status.state === "sending" ? "Sending…" : form.submitText}
      </button>
    </form>
  );
}

/** Contact details on the left, the form on the right (stacked on phones). */
export function ContactUsSection({ contact, links }) {
  if (!contact) return null;
  const tel = contact.phone && `tel:${contact.phone.replace(/[^\d+]/g, "")}`;
  const hasInfo = contact.person || contact.phone || contact.email || contact.whatsApp || contact.address || contact.mapsUrl;
  return (
    <section id={CONTACT_ID} aria-labelledby="contact-us-title" className="scroll-mt-24 bg-[color:var(--site-background,#F5F7FA)] px-5 py-20 sm:px-8 lg:py-28">
      <div className="mx-auto max-w-7xl">
        <div className="max-w-2xl">
          <p className="text-sm font-bold uppercase tracking-[0.18em]" style={{ color: orange }}>Contact</p>
          <h2 id="contact-us-title" className="mt-3 text-3xl font-bold tracking-tight text-[color:var(--site-text-primary,#172B45)] sm:text-[2.4rem]">{contact.heading}</h2>
          <p className="mt-4 text-lg leading-relaxed text-[color:var(--site-text-secondary,#68778A)]">{contact.description}</p>
        </div>
        <div className={`mt-12 grid gap-8 ${hasInfo && contact.form ? "lg:grid-cols-[0.9fr_1.1fr]" : ""}`}>
          {hasInfo && (
            <div className={`grid content-start gap-4 ${contact.form ? "" : "sm:grid-cols-2 lg:grid-cols-3"}`}>
              {contact.person && <InfoCard Icon={UserRound} label="Contact">{contact.person}</InfoCard>}
              {contact.phone && <InfoCard Icon={Phone} label="Phone" href={tel}>{contact.phone}</InfoCard>}
              {contact.email && <InfoCard Icon={Mail} label="Email" href={`mailto:${contact.email}`}>{contact.email}</InfoCard>}
              {contact.whatsApp && <InfoCard Icon={MessageCircle} label="WhatsApp" href={`https://wa.me/${contact.whatsApp}`} external>Chat with us on WhatsApp</InfoCard>}
              {contact.address && <InfoCard Icon={MapPin} label="Address">{contact.address}</InfoCard>}
              {contact.mapsUrl && (
                <a href={contact.mapsUrl} target="_blank" rel="noopener noreferrer"
                  className="inline-flex w-fit items-center gap-2 rounded-xl px-5 py-3 text-[15px] font-bold text-white transition hover:brightness-110" style={{ background: navy }}>
                  <Navigation size={17} aria-hidden="true" /> Get directions on Google Maps
                </a>
              )}
            </div>
          )}
          {contact.form && <div className="relative"><ContactForm form={contact.form} links={links} /></div>}
        </div>
      </div>
    </section>
  );
}
