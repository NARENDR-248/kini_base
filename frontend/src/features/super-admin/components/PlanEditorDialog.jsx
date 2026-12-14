import { useRef, useState } from "react";
import {
  Activity, AlignLeft, Banknote, BookOpen, Briefcase, CalendarDays, Code2, Crown, Database, IndianRupee, Laptop, Layers, ListOrdered,
  Loader2, Network, Percent, Plus, Save, Settings2, Star, Tag, User, Users, X,
} from "lucide-react";
import { Field, FormDialog, IconInput, IconSelect, Section } from "./FormDialogKit";
import { ghostButton, primaryTealButton, textareaClass } from "./formDialogStyles";

/**
 * Create / edit plan dialog: the teal rail lists the four sections (clicking one scrolls to it,
 * and the active step follows the scroll). Field names, validation and saving stay with the page.
 */

const SECTIONS = [
  { id: "details", label: "Plan Details" },
  { id: "pricing", label: "Pricing" },
  { id: "limits", label: "Usage Limits" },
  { id: "features", label: "Features & Status" },
];

const LIMITS = [
  ["maxStudents", "Max Students", Users, "e.g. 500"],
  ["maxMentors", "Max Mentors", User, "e.g. 50"],
  ["maxEmployees", "Max Employees", Briefcase, "e.g. 20"],
  ["maxBranches", "Max Branches", Network, "e.g. 10"],
  ["maxCourses", "Max Courses", BookOpen, "e.g. 100"],
  ["maxBatches", "Max Batches", Layers, "e.g. 200"],
  ["maxStorageMb", "Max Storage (MB)", Database, "e.g. 10240"],
];

const CURRENCIES = ["INR", "USD", "EUR", "GBP", "AED", "SGD"];
const DESCRIPTION_MAX = 1000;

export default function PlanEditorDialog({ open, mode, planName, value, onChange, errors, formError, busy, onCancel, onSave }) {
  const scrollRef = useRef(null);
  const [active, setActive] = useState("details");
  const set = (k) => (e) => onChange({ ...value, [k]: e.target.value });
  const isEdit = mode === "edit";

  const goTo = (id) => {
    const box = scrollRef.current;
    const el = box?.querySelector(`[data-section="${id}"]`);
    if (!box || !el) return;
    setActive(id);
    box.scrollTo({ top: el.offsetTop - box.offsetTop - 8, behavior: "smooth" });
  };

  // The active step is the last section whose top has passed the top third of the pane.
  const onScroll = () => {
    const box = scrollRef.current;
    if (!box) return;
    const line = box.getBoundingClientRect().top + box.clientHeight / 3;
    let current = SECTIONS[0].id;
    for (const el of box.querySelectorAll("[data-section]")) if (el.dataset.section && el.getBoundingClientRect().top <= line) current = el.dataset.section;
    if (box.scrollTop + box.clientHeight >= box.scrollHeight - 4) current = SECTIONS[SECTIONS.length - 1].id;
    setActive(current);
  };

  const currencies = CURRENCIES.includes(value.currency) || !value.currency ? CURRENCIES : [value.currency, ...CURRENCIES];

  const rail = (
    <>
      <nav aria-label="Plan form sections" className="mt-5 space-y-1.5">
        {SECTIONS.map((s, i) => {
          const on = active === s.id;
          return (
            <button key={s.id} type="button" onClick={() => goTo(s.id)} aria-current={on ? "step" : undefined}
              className={`flex w-full items-center gap-3 rounded-xl px-3 py-2.5 text-left text-sm font-bold transition ${on ? "bg-white text-[#0B1F4D] shadow-md" : "text-white hover:bg-white/10"}`}>
              <span className={`grid h-7 w-7 shrink-0 place-items-center rounded-full text-xs ${on ? "bg-teal-600 text-white" : "bg-white/20"}`}>{i + 1}</span>
              {s.label}
            </button>
          );
        })}
      </nav>
      {/* Decorative; hidden on short screens so the steps keep their room. */}
      <div aria-hidden="true" className="mt-auto hidden justify-center pt-4 [@media(min-height:760px)]:flex">
        <div className="relative grid h-24 w-32 place-items-center">
          <Laptop className="h-24 w-24 text-white/90" strokeWidth={1.2} />
          <Crown className="absolute top-6 h-7 w-7 text-amber-300" fill="currentColor" />
        </div>
      </div>
    </>
  );

  return (
    <FormDialog open={open} onClose={onCancel} busy={busy} titleId="plan-editor-title" scrollRef={scrollRef} onScroll={onScroll}
      RailIcon={Layers} railTitle={isEdit ? "Edit Plan" : "Create Plan"}
      railText={isEdit ? "Update pricing, limits and features for this plan." : "Add a new subscription plan with pricing, limits and features."}
      rail={rail} HeaderIcon={Layers}
      title={isEdit ? `Edit ${planName}` : "Plan Details"}
      description={isEdit
        ? "New prices apply to new checkouts only. Existing subscriptions, orders and invoices keep the price they were bought at."
        : "Basic information about the subscription plan."}
      footer={<>
        <button type="button" onClick={onCancel} disabled={busy} className={ghostButton}><X className="h-4 w-4" aria-hidden="true" />Cancel</button>
        <button type="button" onClick={onSave} disabled={busy} className={primaryTealButton}>
          {busy ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : isEdit ? <Save className="h-4 w-4" aria-hidden="true" /> : <Plus className="h-4 w-4" aria-hidden="true" />}
          {isEdit ? "Save Changes" : "Create Plan"}
        </button>
      </>}>
      <Section id="details">
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label="Plan Name" required error={errors.name}>
            <IconInput Icon={BookOpen} invalid={Boolean(errors.name)} value={value.name} onChange={set("name")} placeholder="Enter plan name" maxLength={100} />
          </Field>
          <Field label="Plan Code" required error={errors.code}>
            <IconInput Icon={Code2} invalid={Boolean(errors.code)} value={value.code} onChange={(e) => onChange({ ...value, code: e.target.value.toUpperCase() })} placeholder="Unique code (e.g. PROFESSIONAL)" maxLength={30} />
          </Field>
          <div className="sm:col-span-2">
            <Field label="Description" error={errors.description}>
              <span className="relative block">
                <AlignLeft className="pointer-events-none absolute left-3.5 top-3 h-4 w-4 text-slate-500" aria-hidden="true" />
                <textarea rows={2} value={value.description} onChange={set("description")} maxLength={DESCRIPTION_MAX}
                  placeholder="Describe this plan (features, target audience, etc.)" className={`${textareaClass} py-2.5 pl-10 pr-20`} />
                <span className="pointer-events-none absolute right-3 top-2.5 text-[11px] tabular-nums text-slate-500">{(value.description || "").length} / {DESCRIPTION_MAX}</span>
              </span>
            </Field>
          </div>
        </div>
      </Section>

      <Section id="pricing" Icon={Tag} title="Pricing" description="Set the subscription price and validity." tone="teal" inline>
        <div className="grid gap-x-6 gap-y-3 sm:grid-cols-3">
          <Field label="Monthly Price (₹)" required error={errors.monthlyPrice}>
            <IconInput Icon={IndianRupee} type="number" step="0.01" min="0" invalid={Boolean(errors.monthlyPrice)} value={value.monthlyPrice} onChange={set("monthlyPrice")} placeholder="Enter monthly price" />
          </Field>
          <Field label="Annual Price (₹)" required error={errors.annualPrice} hint="0 = 12 × monthly">
            <IconInput Icon={IndianRupee} type="number" step="0.01" min="0" invalid={Boolean(errors.annualPrice)} value={value.annualPrice} onChange={set("annualPrice")} placeholder="Enter annual price" />
          </Field>
          <Field label="Discount %" error={errors.discountPercent}>
            <IconInput Icon={Percent} type="number" step="0.01" min="0" max="100" invalid={Boolean(errors.discountPercent)} value={value.discountPercent} onChange={set("discountPercent")} />
          </Field>
          <Field label="Trial (Days)" error={errors.trialDays}>
            <IconInput Icon={CalendarDays} type="number" min="0" max="90" invalid={Boolean(errors.trialDays)} value={value.trialDays} onChange={set("trialDays")} />
          </Field>
          <Field label="Grace Period (Days)" error={errors.graceDays}>
            <IconInput Icon={CalendarDays} type="number" min="0" max="60" invalid={Boolean(errors.graceDays)} value={value.graceDays} onChange={set("graceDays")} />
          </Field>
          <Field label="Currency" error={errors.currency}>
            <IconSelect Icon={Banknote} invalid={Boolean(errors.currency)} value={value.currency || "INR"} onChange={set("currency")}>
              {currencies.map((c) => <option key={c} value={c}>{c}</option>)}
            </IconSelect>
          </Field>
        </div>
      </Section>

      <Section id="limits" Icon={Users} title="Usage Limits" description="Define the maximum usage for this plan. (Leave empty for unlimited)" tone="violet" inline>
        <div className="grid gap-x-5 gap-y-3 sm:grid-cols-2 lg:grid-cols-4">
          {LIMITS.map(([k, label, Icon, ph]) => (
            <Field key={k} label={label} error={errors[k]}>
              <IconInput Icon={Icon} type="number" min="0" invalid={Boolean(errors[k])} value={value[k]} onChange={set(k)} placeholder={ph} />
            </Field>
          ))}
        </div>
      </Section>

      <div data-section="features" className="grid scroll-mt-3 gap-3 lg:grid-cols-[1.5fr_1fr]">
        <Section Icon={Star} title="Features" description="Add the key features included in this plan." tone="green">
          <Field label="Available Features (One per line)" error={errors.features}>
            <textarea rows={4} value={value.features} onChange={set("features")} className={textareaClass}
              placeholder={"e.g.\n• Unlimited students\n• Access to assessments\n• Reports & analytics"} />
          </Field>
        </Section>
        <Section Icon={Settings2} title="Plan Status & Display" description="Control the plan's availability and display order." tone="sky">
          <div className="space-y-3">
            <Field label="Plan Status">
              <IconSelect Icon={Activity} value={value.status} onChange={set("status")}>
                <option value="Active">Active (can be bought)</option>
                <option value="Inactive">Inactive (hidden)</option>
              </IconSelect>
            </Field>
            <Field label="Display Order" error={errors.sortOrder}>
              <IconInput Icon={ListOrdered} type="number" invalid={Boolean(errors.sortOrder)} value={value.sortOrder} onChange={set("sortOrder")} />
            </Field>
          </div>
        </Section>
      </div>

      {formError && <p role="alert" className="rounded-xl bg-rose-50 px-3 py-2 text-sm font-medium text-rose-700 dark:bg-rose-500/10 dark:text-rose-300">{formError}</p>}
    </FormDialog>
  );
}
