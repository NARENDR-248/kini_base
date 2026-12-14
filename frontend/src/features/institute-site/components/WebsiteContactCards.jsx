import { Info, Mail, MapPin, MessageCircle, Phone, Send } from "lucide-react";
import { Card } from "@shared/components/billing/BillingUi";
import { CONTACT_DEFAULTS } from "../websiteContactForm";

/**
 * Organization → Website: the "Get in Touch" and "Contact Us" sections. Part of the draft (saved with
 * "Save draft", shown after "Publish"). Empty contact fields fall back to the institute's profile.
 */

const input = "w-full rounded-xl border border-slate-300 px-3 py-2.5 text-sm disabled:bg-slate-50 disabled:text-slate-400 dark:border-slate-700 dark:bg-slate-950";

function Count({ value, max }) {
  return <span className={`text-xs font-normal ${value.length > max ? "text-rose-600" : "text-slate-400"}`}>{value.length}/{max}</span>;
}

function Field({ label, name, form, set, errors, max, optional, hint, textarea, disabled, ...rest }) {
  const Tag = textarea ? "textarea" : "input";
  return (
    <label className="block text-sm">
      <span className="mb-1 flex items-center justify-between gap-2 font-bold">
        <span>{label}{optional && <span className="ml-1 font-normal text-slate-400">(optional)</span>}</span>
        {max && <Count value={form[name]} max={max} />}
      </span>
      <Tag value={form[name]} onChange={(e) => set(name)(e.target.value)} disabled={disabled} rows={textarea ? 3 : undefined}
        aria-invalid={Boolean(errors[name])} className={`${input} ${errors[name] ? "border-rose-400" : ""}`} {...rest} />
      {errors[name] ? <span className="mt-1 block text-xs font-medium text-rose-600">{errors[name]}</span>
        : hint && <span className="mt-1 block text-xs text-slate-500">{hint}</span>}
    </label>
  );
}

/** A switch in the card header that turns the whole section on or off. */
function SectionSwitch({ label, checked, onChange }) {
  return (
    <label className="inline-flex cursor-pointer items-center gap-3 text-sm font-bold">
      <span>{checked ? "On" : "Off"}</span>
      <span className="relative inline-flex">
        <input type="checkbox" role="switch" aria-label={label} checked={checked} onChange={(e) => onChange(e.target.checked)} className="peer sr-only" />
        <span className="h-6 w-11 rounded-full bg-slate-300 transition peer-checked:bg-[#F59E0B] peer-focus-visible:ring-2 peer-focus-visible:ring-[#F59E0B]/50 dark:bg-slate-600" />
        <span className="absolute left-0.5 top-0.5 h-5 w-5 rounded-full bg-white shadow transition peer-checked:translate-x-5" />
      </span>
    </label>
  );
}

function Check({ label, checked, onChange, disabled, note }) {
  return (
    <label className={`flex items-center justify-between gap-3 rounded-xl border border-slate-200 px-4 py-3 text-sm dark:border-slate-700 ${disabled ? "opacity-60" : "cursor-pointer"}`}>
      <span><span className="block font-medium">{label}</span>{note && <span className="block text-xs text-slate-500">{note}</span>}</span>
      <input type="checkbox" checked={checked} disabled={disabled} onChange={(e) => onChange(e.target.checked)} className="h-5 w-5 accent-[#0B1F4D]" />
    </label>
  );
}

const ACTIONS = [
  { value: "contact", label: "Scroll to Contact Us", Icon: Send },
  { value: "phone", label: "Call the phone number", Icon: Phone },
  { value: "whatsapp", label: "Open WhatsApp", Icon: MessageCircle },
  { value: "email", label: "Write an email", Icon: Mail },
];

export function GetInTouchCard({ form, set, errors }) {
  const off = !form.getInTouchEnabled;
  return (
    <Card title="Get in Touch" description="A call-to-action band on your website that invites visitors to contact you."
      action={<SectionSwitch label="Show Get in Touch on the website" checked={form.getInTouchEnabled} onChange={set("getInTouchEnabled")} />}>
      <fieldset disabled={off} className={`space-y-4 ${off ? "opacity-60" : ""}`}>
        <div className="grid gap-4 md:grid-cols-2">
          <Field label="Section heading" name="getInTouchHeading" max={80} form={form} set={set} errors={errors} placeholder={CONTACT_DEFAULTS.getInTouchHeading} />
          <Field label="Button text" name="getInTouchButtonText" max={40} form={form} set={set} errors={errors} placeholder={CONTACT_DEFAULTS.getInTouchButtonText} />
        </div>
        <Field label="Short description" name="getInTouchDescription" max={300} textarea form={form} set={set} errors={errors} />
        <Field label="Supporting message" name="getInTouchMessage" max={300} optional form={form} set={set} errors={errors}
          placeholder="e.g. Free counselling every weekday, 10 AM to 6 PM." hint="A short extra line under the description." />
        <fieldset>
          <legend className="mb-2 text-sm font-bold">When visitors click the button</legend>
          <div role="radiogroup" className="grid gap-2 sm:grid-cols-2 xl:grid-cols-4">
            {ACTIONS.map(({ value, label, Icon }) => {
              const on = form.getInTouchButtonAction === value;
              return (
                <label key={value} className={`flex cursor-pointer items-center gap-3 rounded-xl border px-4 py-3 text-sm ${on ? "border-[#F59E0B] bg-amber-50/60 ring-1 ring-[#F59E0B]/40 dark:bg-amber-500/10" : "border-slate-200 dark:border-slate-700"}`}>
                  <input type="radio" name="getInTouchButtonAction" value={value} checked={on} onChange={() => set("getInTouchButtonAction")(value)} className="sr-only" />
                  <Icon className={`h-4 w-4 ${on ? "text-[#B45309]" : "text-slate-500"}`} aria-hidden="true" />
                  <span className="font-medium">{label}</span>
                </label>
              );
            })}
          </div>
          {errors.getInTouchButtonAction
            ? <p className="mt-1 text-xs font-medium text-rose-600">{errors.getInTouchButtonAction}</p>
            : form.getInTouchButtonAction !== "contact" && <p className="mt-1 text-xs text-slate-500">Uses the number or email from Contact Us below (or your profile). If none is shown, the button scrolls to Contact Us.</p>}
        </fieldset>
      </fieldset>
    </Card>
  );
}

export function ContactUsCard({ form, set, errors, profile }) {
  const off = !form.contactEnabled;
  const formOff = off || !form.contactFormEnabled;
  return (
    <Card title="Contact Us" description="Your contact details and a contact form. Messages arrive in Website Enquiries."
      action={<SectionSwitch label="Show Contact Us on the website" checked={form.contactEnabled} onChange={set("contactEnabled")} />}>
      <fieldset disabled={off} className={`space-y-6 ${off ? "opacity-60" : ""}`}>
        <div className="grid gap-4 md:grid-cols-2">
          <Field label="Section heading" name="contactHeading" max={80} form={form} set={set} errors={errors} placeholder={CONTACT_DEFAULTS.contactHeading} />
          <Field label="Contact person or department" name="contactPerson" max={100} optional form={form} set={set} errors={errors} placeholder="e.g. Admissions Office" />
        </div>
        <Field label="Description" name="contactDescription" max={300} textarea form={form} set={set} errors={errors} />

        <div>
          <p className="text-sm font-bold">Contact details</p>
          <p className="mt-0.5 flex items-start gap-1.5 text-xs text-slate-500"><Info className="mt-0.5 h-3.5 w-3.5 shrink-0" aria-hidden="true" />
            Leave a field empty to use your institute profile{profile ? ` (${[profile.phone, profile.email].filter(Boolean).join(", ") || "no phone or email set"})` : ""}. What you enter here is used on your whole website.</p>
          <div className="mt-3 grid gap-4 md:grid-cols-2">
            <Field label="Phone number" name="contactPhone" optional type="tel" inputMode="tel" form={form} set={set} errors={errors} placeholder="+91 98765 43210" />
            <Field label="Email address" name="contactEmail" optional type="email" form={form} set={set} errors={errors} placeholder="admissions@yourinstitute.com" />
            <Field label="WhatsApp number" name="contactWhatsApp" optional type="tel" inputMode="tel" form={form} set={set} errors={errors} placeholder="+91 98765 43210" hint="Include the country code." />
            <Field label="Google Maps link" name="contactMapsUrl" optional type="url" form={form} set={set} errors={errors} placeholder="https://maps.app.goo.gl/…" hint="In Google Maps: Share → Copy link." />
          </div>
          <div className="mt-4 grid gap-4 md:grid-cols-2 xl:grid-cols-4">
            <div className="md:col-span-2 xl:col-span-4"><Field label="Address" name="contactAddress" max={300} optional form={form} set={set} errors={errors} placeholder="Building, street, area" /></div>
            <Field label="City" name="contactCity" optional form={form} set={set} errors={errors} maxLength={80} />
            <Field label="State" name="contactState" optional form={form} set={set} errors={errors} maxLength={80} />
            <Field label="Country" name="contactCountry" optional form={form} set={set} errors={errors} maxLength={80} placeholder="India" />
          </div>
          <p className="mt-2 flex items-center gap-1.5 text-xs text-slate-500"><MapPin className="h-3.5 w-3.5" aria-hidden="true" /> Your profile address is used when all four address fields are empty (and “Show address” is on).</p>
        </div>

        <div className="rounded-2xl border border-slate-200 p-4 dark:border-slate-700">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div>
              <p className="text-sm font-bold">Contact form</p>
              <p className="text-xs text-slate-500">Name, email and message are always asked for.</p>
            </div>
            <label className="inline-flex cursor-pointer items-center gap-2 text-sm font-medium">
              <input type="checkbox" checked={form.contactFormEnabled} onChange={(e) => set("contactFormEnabled")(e.target.checked)} className="h-5 w-5 accent-[#0B1F4D]" /> Show the form
            </label>
          </div>
          <div className={`mt-4 grid gap-2 sm:grid-cols-2 lg:grid-cols-4 ${formOff ? "opacity-60" : ""}`}>
            <Check label="Name" checked disabled note="Required" onChange={() => {}} />
            <Check label="Email" checked disabled note="Required" onChange={() => {}} />
            <Check label="Message" checked disabled note="Required" onChange={() => {}} />
            <Check label="Phone" checked={form.contactFormPhone} disabled={formOff} note="Optional for visitors" onChange={set("contactFormPhone")} />
            <Check label="Subject" checked={form.contactFormSubject} disabled={formOff} note="Optional for visitors" onChange={set("contactFormSubject")} />
          </div>
          <div className="mt-4 max-w-sm">
            <Field label="Submit button text" name="contactFormSubmitText" max={40} disabled={formOff} form={form} set={set} errors={errors} placeholder={CONTACT_DEFAULTS.contactFormSubmitText} />
          </div>
        </div>
      </fieldset>
    </Card>
  );
}
