/**
 * Institute details form fields, shared by the public "Register your
 * institute" page and the Super Admin "Add Organization" dialog, so both
 * collect and validate the same data the backend checks (rules in
 * organizationLifecycleApi.validateOrganization). `extended` adds the
 * Super Admin-only profile fields (code, type, time zone, currency, …)
 * and lays them out in titled sections.
 */
import {
  Banknote, Building2, ChevronDown, Clock3, CreditCard, FileText, Globe, Hash, Mail, MapPin, Phone, UserRound,
} from "lucide-react";
import { CURRENCIES, ORGANIZATION_TYPES, TIME_ZONES } from "@shared/services/organizationLifecycleApi";

const FIELDS = [
  { name: "organizationName", label: "Institute name", required: true, autoComplete: "organization", span: 2 },
  { name: "ownerName", label: "Owner full name", required: true, autoComplete: "name" },
  { name: "email", label: "Official email", required: true, type: "email", autoComplete: "email" },
  { name: "phone", label: "Mobile number", required: true, type: "tel", autoComplete: "tel" },
  { name: "website", label: "Website", type: "url", placeholder: "https://" },
  { name: "gstNumber", label: "GST number", placeholder: "Optional" },
  { name: "city", label: "City", autoComplete: "address-level2" },
  { name: "state", label: "State", autoComplete: "address-level1" },
  { name: "address", label: "Address", autoComplete: "street-address", span: 2, multiline: true },
];

const EXTENDED_FIELDS = [
  { name: "organizationCode", label: "Organization code", placeholder: "Auto (ORG-0001) if left empty" },
  { name: "organizationType", label: "Organization type", options: ORGANIZATION_TYPES, emptyOption: "Select type" },
  { name: "alternatePhone", label: "Alternate phone", type: "tel", placeholder: "Optional" },
  { name: "pinCode", label: "PIN code", inputMode: "numeric", autoComplete: "postal-code" },
  { name: "country", label: "Country", autoComplete: "country-name" },
  { name: "timeZone", label: "Time zone", options: TIME_ZONES },
  { name: "currency", label: "Currency", options: CURRENCIES },
  { name: "description", label: "Description", span: 2, multiline: true, placeholder: "What the institute teaches, in a sentence or two" },
];

const DESCRIPTION_MAX = 1000; // same limit validateOrganization checks

const inputClass = (invalid) =>
  `w-full rounded-xl border bg-white px-3.5 text-sm font-medium text-slate-900 shadow-sm transition placeholder:text-slate-400 focus:outline-none focus:ring-2 dark:bg-slate-950 dark:text-white ${
    invalid
      ? "border-red-400 focus:border-red-500 focus:ring-red-200 dark:border-red-500/60"
      : "border-slate-300 focus:border-blue-500 focus:ring-blue-200 dark:border-slate-700 dark:focus:ring-blue-500/30"
  }`;

/* ── Super Admin layout ─────────────────────────────────────────────── */

const LOOK = {
  organizationName: { placeholder: "Enter institute name" },
  organizationType: { emptyOption: "Select type" },
  organizationCode: { Icon: Hash },
  website: { Icon: Globe },
  gstNumber: { Icon: CreditCard, placeholder: "Enter GST number (optional)" },
  description: { Icon: FileText, counter: DESCRIPTION_MAX },
  ownerName: { Icon: UserRound, placeholder: "Enter owner name" },
  email: { Icon: Mail, placeholder: "Enter email address" },
  phone: { Icon: Phone, placeholder: "Enter mobile number" },
  alternatePhone: { Icon: Phone },
  address: { placeholder: "Enter complete address" },
  city: { Icon: MapPin, placeholder: "Enter city" },
  state: { Icon: MapPin, placeholder: "Enter state" },
  pinCode: { Icon: Hash, placeholder: "Enter PIN code" },
  country: { Icon: Globe },
  timeZone: { Icon: Clock3 },
  currency: { Icon: Banknote },
};

const GROUPS = [
  { title: "Basic Information", Icon: Building2, fields: ["organizationName", "organizationType", "organizationCode", "website", "gstNumber", "description"] },
  { title: "Owner & Contact", Icon: UserRound, fields: ["ownerName", "email", "phone", "alternatePhone"] },
  { title: "Address", Icon: MapPin, fields: ["address", "city", "state", "pinCode", "country"] },
  { title: "Regional Settings", Icon: Globe, fields: ["timeZone", "currency"] },
];
const BY_NAME = Object.fromEntries([...FIELDS, ...EXTENDED_FIELDS].map((f) => [f.name, f]));

/** Shaded section bar used by the Super Admin organization form. */
export function FormSectionBar({ icon: Icon, title }) {
  return (
    <h3 className="flex items-center gap-2.5 rounded-lg bg-blue-50 px-3.5 py-2.5 text-[15px] font-bold text-[#1E3A8A] dark:bg-blue-500/10 dark:text-blue-200">
      <Icon className="h-[18px] w-[18px] shrink-0" aria-hidden="true" />
      {title}
    </h3>
  );
}

const roomyInput = (invalid, withIcon) =>
  `w-full rounded-lg border bg-white text-sm text-slate-900 transition placeholder:text-slate-400 focus:outline-none focus:ring-2 dark:bg-slate-950 dark:text-white ${withIcon ? "pl-10 pr-3.5" : "px-3.5"} ${
    invalid
      ? "border-red-400 focus:border-red-500 focus:ring-red-200 dark:border-red-500/60"
      : "border-slate-300 hover:border-slate-400 focus:border-blue-500 focus:ring-blue-200 dark:border-slate-700 dark:focus:ring-blue-500/30"
  }`;

function GroupedFields({ value, set, errors, idPrefix }) {
  const field = (name) => {
    const f = { ...BY_NAME[name], ...LOOK[name] };
    const id = `${idPrefix}-${name}`;
    const error = errors[name];
    const text = value[name] ?? "";
    const Icon = f.Icon;
    const aria = { "aria-invalid": Boolean(error), "aria-describedby": error ? `${id}-error` : undefined };
    return (
      <div key={name} className={f.span === 2 ? "sm:col-span-2" : ""}>
        <label htmlFor={id} className="mb-1.5 block text-sm font-semibold text-slate-800 dark:text-slate-100">
          {f.label}{f.required && <span className="text-red-500"> *</span>}
        </label>
        <div className="relative">
          {Icon && <Icon className={`pointer-events-none absolute left-3.5 h-4 w-4 text-slate-400 ${f.multiline ? "top-3" : "top-1/2 -translate-y-1/2"}`} aria-hidden="true" />}
          {f.options ? (
            <>
              <select id={id} value={text} onChange={set(name)} {...aria} className={`${roomyInput(error, Boolean(Icon))} h-11 appearance-none pr-10`}>
                {f.emptyOption && <option value="">{f.emptyOption}</option>}
                {text && !f.options.includes(text) && <option value={text}>{text}</option>}
                {f.options.map((option) => <option key={option} value={option}>{option}</option>)}
              </select>
              <ChevronDown className="pointer-events-none absolute right-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-500" aria-hidden="true" />
            </>
          ) : f.multiline ? (
            <>
              <textarea id={id} rows={f.counter ? 3 : 2} value={text} placeholder={f.placeholder} onChange={set(name)} autoComplete={f.autoComplete}
                maxLength={f.counter} {...aria} className={`${roomyInput(error, Boolean(Icon))} resize-y py-2.5 ${f.counter ? "pb-7" : ""}`} />
              {f.counter && <span className="pointer-events-none absolute bottom-2 right-3 text-xs tabular-nums text-slate-400" aria-live="polite">{text.length} / {f.counter}</span>}
            </>
          ) : (
            <input id={id} type={f.type || "text"} value={text} onChange={set(name)} inputMode={f.inputMode}
              autoComplete={f.autoComplete} placeholder={f.placeholder} required={f.required} {...aria}
              className={`${roomyInput(error, Boolean(Icon))} h-11`} />
          )}
        </div>
        {error && <p id={`${id}-error`} className="mt-1 text-xs font-medium text-red-600 dark:text-red-400">{error}</p>}
      </div>
    );
  };

  return (
    <div className="space-y-5">
      {GROUPS.map(({ title, Icon, fields }) => (
        <section key={title} aria-label={title} className="space-y-3.5">
          <FormSectionBar icon={Icon} title={title} />
          <div className="grid grid-cols-1 gap-x-5 gap-y-3.5 px-0.5 sm:grid-cols-2">{fields.map(field)}</div>
        </section>
      ))}
    </div>
  );
}

export default function OrganizationDetailsFields({ value, onChange, errors = {}, idPrefix = "org", extended = false }) {
  const set = (name) => (event) => onChange({ ...value, [name]: event.target.value });
  if (extended) return <GroupedFields value={value} set={set} errors={errors} idPrefix={idPrefix} />;

  return (
    <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
      {FIELDS.map((field) => {
        const id = `${idPrefix}-${field.name}`;
        const error = errors[field.name];
        return (
          <div key={field.name} className={field.span === 2 ? "sm:col-span-2" : ""}>
            <label htmlFor={id} className="mb-1.5 block text-xs font-bold text-slate-700 dark:text-slate-200">
              {field.label}{field.required && <span className="text-red-500"> *</span>}
            </label>
            {field.multiline ? (
              <textarea id={id} rows={2} value={value[field.name] ?? ""} placeholder={field.placeholder} onChange={set(field.name)} autoComplete={field.autoComplete}
                aria-invalid={Boolean(error)} aria-describedby={error ? `${id}-error` : undefined}
                className={`${inputClass(error)} py-2.5`} />
            ) : (
              <input id={id} type={field.type || "text"} value={value[field.name] ?? ""} onChange={set(field.name)} inputMode={field.inputMode}
                autoComplete={field.autoComplete} placeholder={field.placeholder} required={field.required}
                aria-invalid={Boolean(error)} aria-describedby={error ? `${id}-error` : undefined}
                className={`${inputClass(error)} h-11`} />
            )}
            {error && <p id={`${id}-error`} className="mt-1 text-[11px] font-medium text-red-600 dark:text-red-400">{error}</p>}
          </div>
        );
      })}
    </div>
  );
}
