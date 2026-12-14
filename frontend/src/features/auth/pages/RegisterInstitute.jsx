import { useEffect, useMemo, useRef, useState } from "react";
import { AlertCircle, ArrowRight, CheckCircle2, Sparkles } from "lucide-react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { ROUTES } from "@shared/constants/routeConstants";
import { EMPTY_ORGANIZATION, lifecycleError, publicOrganizationApi, validateOrganization } from "@shared/services/organizationLifecycleApi";
import { checkoutKeyStore, publicSubscriptionApi } from "@shared/services/subscriptionBillingApi";
import OrganizationDetailsFields from "@shared/components/OrganizationDetailsFields";
import PublicBillingShell from "@features/subscription/components/PublicBillingShell";
import { LoadingPanel } from "@shared/components/billing/BillingUi";
import { limitText, money } from "@shared/utils/billingFormat";
import { websiteTemplatesApi } from "@shared/services/websiteTemplatesApi";
import TemplatePicker from "@features/institute-site/components/TemplatePicker";
import WebsiteAddressField from "@features/institute-site/components/WebsiteAddressField";
import { addressProblem, suggestAddress } from "@features/institute-site/siteAddress";

/**
 * Typed details survive a refresh or going back: kept in sessionStorage (this tab only, cleared after a
 * successful submit), never in the URL. Plan, cycle and website design are in the URL (no personal data).
 */
const DRAFT_KEY = "kini.registerInstitute.draft";
const readDraft = () => {
  try {
    const draft = JSON.parse(sessionStorage.getItem(DRAFT_KEY) || "null");
    return draft && typeof draft === "object" ? { ...EMPTY_ORGANIZATION, ...draft } : EMPTY_ORGANIZATION;
  } catch {
    return EMPTY_ORGANIZATION;
  }
};
const clearDraft = () => { try { sessionStorage.removeItem(DRAFT_KEY); } catch { /* storage unavailable */ } };

/**
 * Public "Register your institute": institute details → plan and billing → checkout.
 * Paid plans continue to payment (Kini EduHub UPI); trials wait for Super Admin approval.
 * The server prices the order; nothing here decides what is charged.
 * Without any published plan it falls back to a plain registration for review.
 */
export default function RegisterInstitute() {
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const [form, setForm] = useState(readDraft);
  const [errors, setErrors] = useState({});
  const [message, setMessage] = useState("");
  const [loading, setLoading] = useState(false);
  const [done, setDone] = useState(false);
  const [catalog, setCatalog] = useState({ loading: true, plans: [], paymentsAvailable: false });
  const [planId, setPlanId] = useState(params.get("plan") || "");
  const [cycle, setCycle] = useState(params.get("cycle") || "Monthly");
  const [templateId, setTemplateId] = useState(params.get("template") || "");
  // `forPlan` says which plan the loaded list belongs to; the list is "loading" until it matches the chosen plan.
  const [templates, setTemplates] = useState({ forPlan: null, data: null, error: "" });
  const [templateNotice, setTemplateNotice] = useState("");
  const templateRef = useRef(templateId);
  useEffect(() => { templateRef.current = templateId; }, [templateId]);

  useEffect(() => {
    try { sessionStorage.setItem(DRAFT_KEY, JSON.stringify(form)); } catch { /* storage unavailable */ }
  }, [form]);

  // Keep plan, cycle and design in the URL so back/refresh return to the same choices.
  useEffect(() => {
    const next = new URLSearchParams(params);
    const put = (key, value) => (value ? next.set(key, value) : next.delete(key));
    put("plan", planId);
    put("cycle", cycle);
    put("template", templateId);
    if (next.toString() !== params.toString()) setParams(next, { replace: true });
  }, [planId, cycle, templateId, params, setParams]);

  useEffect(() => {
    publicSubscriptionApi.plans().then((d) => setCatalog({ loading: false, plans: d?.plans ?? [], paymentsAvailable: Boolean(d?.paymentsAvailable) }),
      () => setCatalog({ loading: false, plans: [], paymentsAvailable: false }));
  }, []);

  const plan = useMemo(() => catalog.plans.find((p) => String(p.planId) === String(planId)), [catalog.plans, planId]);
  const planKey = plan?.planId;

  // Designs the chosen plan includes (decided by the backend). A choice the new plan doesn't include is
  // replaced by the plan's default, with a visible note, never kept silently.
  useEffect(() => {
    if (!planKey) return undefined;
    let alive = true;
    websiteTemplatesApi.forPlan(planKey).then((data) => {
      if (!alive) return;
      setTemplates({ forPlan: planKey, data, error: "" });
      const current = templateRef.current;
      if (current && data.templates.some((t) => t.id === current && t.available)) {
        setTemplateNotice("");
        return;
      }
      const fallback = data.defaultTemplate || "";
      const was = data.templates.find((t) => t.id === current);
      const now = data.templates.find((t) => t.id === fallback);
      setTemplateNotice(current
        ? `${was?.name ?? "The design you chose"} isn't included in ${data.planName}, so ${now?.name ?? "no design"} is selected instead.`
        : "");
      setTemplateId(fallback);
    }, (error) => {
      if (alive) setTemplates({ forPlan: planKey, data: null, error: lifecycleError(error, "Website designs couldn't load. Please try again.").message });
    });
    return () => { alive = false; };
  }, [planKey]);
  const withPlans = catalog.plans.length > 0;
  const cycles = [...(catalog.paymentsAvailable ? ["Monthly", "Annual"] : []), ...(plan?.trialDays > 0 ? ["Trial"] : [])];
  const effectiveCycle = cycles.includes(cycle) ? cycle : cycles[0];
  // Suggested from the institute name until the owner types their own (then theirs is kept, even if empty).
  const websiteAddress = form.websiteAddress ?? suggestAddress(form.organizationName);
  const listPrice = !plan ? 0 : effectiveCycle === "Annual" ? (plan.annualPrice > 0 ? plan.annualPrice : plan.monthlyPrice * 12) : effectiveCycle === "Monthly" ? plan.monthlyPrice : 0;

  const submit = async (event) => {
    event.preventDefault();
    const found = validateOrganization(form);
    if (withPlans && !plan) found.planId = "Choose a plan.";
    if (withPlans && plan && !effectiveCycle) found.planId = "This plan can't be bought online yet.";
    if (withPlans && plan && !templateId) found.websiteTemplate = "Choose a website design for your institute.";
    if (!websiteAddress) found.websiteAddress = "Choose a website address for your institute.";
    else if (addressProblem(websiteAddress)) found.websiteAddress = addressProblem(websiteAddress);
    setErrors(found);
    if (Object.keys(found).length || loading) return;
    setLoading(true);
    setMessage("");
    try {
      if (!withPlans) {
        await publicOrganizationApi.register({ ...form, websiteAddress });
        clearDraft();
        setDone(true);
        return;
      }
      const result = await publicSubscriptionApi.start({ ...form, websiteAddress, planId: plan.planId, billingCycle: effectiveCycle, websiteTemplate: templateId });
      checkoutKeyStore.save(result.checkoutKey);
      clearDraft();
      navigate(effectiveCycle === "Trial" ? ROUTES.SUBSCRIPTION.STATUS : ROUTES.SUBSCRIPTION.CHECKOUT);
    } catch (error) {
      const { message: text, fieldErrors } = lifecycleError(error, "We couldn't submit your registration. Please try again.");
      setErrors(fieldErrors);
      setMessage(text);
    } finally {
      setLoading(false);
    }
  };

  if (done) {
    return (
      <PublicBillingShell title="Registration received" description="We'll review your details and email you once your institute is approved.">
        <div className="mx-auto max-w-md rounded-2xl border border-emerald-200 bg-emerald-50 p-5 text-center dark:border-emerald-500/20 dark:bg-emerald-500/10">
          <CheckCircle2 className="mx-auto h-10 w-10 text-emerald-500" />
          <p className="mt-3 text-sm font-semibold text-emerald-800 dark:text-emerald-200">Thank you, {form.ownerName.split(" ")[0] || "there"}.</p>
          <p className="mt-1 text-xs leading-5 text-emerald-900/80 dark:text-emerald-200/80">The approval email goes to {form.email}, with a link to set your password.</p>
        </div>
      </PublicBillingShell>
    );
  }

  return (
    <PublicBillingShell eyebrow="For training institutes · Step 1 of 3" title="Register your institute" description="Run your courses, batches, mentors, students and fees on Kini EduHub.">
      <form onSubmit={submit} className="space-y-5" noValidate>
        <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm dark:border-slate-800 dark:bg-slate-900">
          <h2 className="mb-4 text-base font-bold text-[#0B1F4D] dark:text-white">Institute details</h2>
          <OrganizationDetailsFields value={form} onChange={(next) => { setForm(next); setMessage(""); }} errors={errors} />
        </section>

        {catalog.loading ? <LoadingPanel text="Loading plans…" /> : withPlans && (
          <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm dark:border-slate-800 dark:bg-slate-900">
            <div className="mb-4 flex flex-wrap items-baseline justify-between gap-2">
              <h2 className="text-base font-bold text-[#0B1F4D] dark:text-white">Choose your plan</h2>
              <Link to={ROUTES.SUBSCRIPTION.PLANS} className="text-xs font-semibold text-blue-600 hover:underline">Compare plans</Link>
            </div>
            <div role="radiogroup" aria-label="Plan" className="grid gap-3 md:grid-cols-3">
              {catalog.plans.map((p) => (
                <label key={p.planId} className={`cursor-pointer rounded-xl border p-4 transition ${String(planId) === String(p.planId) ? "border-[#F59E0B] bg-amber-50/60 ring-2 ring-[#F59E0B]/30 dark:bg-amber-500/5" : "border-slate-200 hover:border-slate-300 dark:border-slate-700"}`}>
                  <input type="radio" name="plan" className="sr-only" checked={String(planId) === String(p.planId)} onChange={() => { setPlanId(String(p.planId)); setErrors((e) => ({ ...e, planId: undefined })); }} />
                  <p className="font-bold">{p.name}</p>
                  <p className="text-lg font-extrabold">{money(p.monthlyPrice, p.currency)}<span className="text-xs font-semibold text-slate-500"> / month</span></p>
                  <p className="mt-1 text-xs text-slate-500">{limitText(p.maxStudents)} students · {limitText(p.maxBranches)} branches{p.trialDays > 0 ? ` · ${p.trialDays}-day trial` : ""}</p>
                </label>
              ))}
            </div>
            {plan && (
              <>
                <div role="radiogroup" aria-label="Billing" className="mt-4 flex flex-wrap gap-2">
                  {cycles.map((c) => (
                    <label key={c} className={`flex cursor-pointer items-center gap-2 rounded-xl border px-3 py-2 text-sm font-semibold ${effectiveCycle === c ? "border-blue-500 bg-blue-50 dark:bg-blue-500/10" : "dark:border-slate-700"}`}>
                      <input type="radio" name="cycle" checked={effectiveCycle === c} onChange={() => setCycle(c)} />
                      {c === "Trial" ? <><Sparkles className="h-4 w-4 text-amber-500" /> {plan.trialDays}-day free trial</> : c}
                    </label>
                  ))}
                </div>
                {!catalog.paymentsAvailable && <p className="mt-2 text-xs text-slate-500">Online payment isn't available yet; you can start with the free trial.</p>}
                <div className="mt-4 rounded-xl bg-slate-50 p-4 text-sm dark:bg-slate-800/50">
                  <p className="text-xs font-bold uppercase tracking-wide text-slate-500">Summary</p>
                  {effectiveCycle === "Trial" ? (
                    <p className="mt-1"><strong>{plan.name}</strong> free for {plan.trialDays} days. No payment now; it starts when Kini EduHub approves your institute.</p>
                  ) : (
                    <p className="mt-1"><strong>{plan.name}</strong>, {effectiveCycle.toLowerCase()}: {money(listPrice, plan.currency)}{plan.discountPercent > 0 ? ` less ${plan.discountPercent}%` : ""}. The exact total (including any tax) is shown on the next step.</p>
                  )}
                </div>
              </>
            )}
            {errors.planId && <p className="mt-2 text-xs font-medium text-rose-600">{errors.planId}</p>}
          </section>
        )}

        {withPlans && plan && (
          <TemplatePicker data={templates.forPlan === planKey ? templates.data : null} loading={templates.forPlan !== planKey}
            error={templates.forPlan === planKey ? templates.error : ""} value={templateId}
            notice={templateNotice} fieldError={errors.websiteTemplate}
            onChange={(id) => { setTemplateId(id); setTemplateNotice(""); setErrors((e) => ({ ...e, websiteTemplate: undefined })); }} />
        )}

        {!catalog.loading && (
          <WebsiteAddressField value={websiteAddress} error={errors.websiteAddress}
            onChange={(next) => { setForm((f) => ({ ...f, websiteAddress: next })); setErrors((e) => ({ ...e, websiteAddress: undefined })); setMessage(""); }} />
        )}

        {message && <p role="alert" className="flex items-start gap-1.5 text-sm font-medium text-red-600 dark:text-red-400"><AlertCircle className="mt-0.5 h-4 w-4 shrink-0" />{message}</p>}

        <button type="submit" disabled={loading || catalog.loading}
          className="flex h-12 w-full items-center justify-center gap-2 rounded-xl bg-[#0B1F4D] font-bold text-white shadow-lg transition hover:bg-[#13306e] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-blue-500 focus-visible:ring-offset-2 disabled:cursor-not-allowed disabled:opacity-50">
          {loading ? "Submitting…" : <>{!withPlans ? "Submit for approval" : effectiveCycle === "Trial" ? "Request free trial" : "Continue to payment"} <ArrowRight size={17} /></>}
        </button>
        <p className="text-center text-xs text-slate-500">Already registered? <Link to={ROUTES.SUBSCRIPTION.STATUS} className="font-semibold text-blue-600">Check status</Link> · <Link to={ROUTES.AUTH.LOGIN} className="font-semibold text-blue-600 dark:text-cyan-400">Sign in</Link></p>
      </form>
    </PublicBillingShell>
  );
}
