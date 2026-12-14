import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { Check, Sparkles } from "lucide-react";
import PublicBillingShell from "../components/PublicBillingShell";
import { EmptyPanel, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { ROUTES } from "@shared/constants/routeConstants";
import { billingError, publicSubscriptionApi } from "@shared/services/subscriptionBillingApi";
import { limitText, money, storageText } from "@shared/utils/billingFormat";

/** Public plan comparison. Prices come from the server; checkout recalculates them. */
export default function SubscriptionPlans() {
  const [state, setState] = useState({ loading: true, error: "", plans: [], paymentsAvailable: false });
  const [cycle, setCycle] = useState("Monthly");

  useEffect(() => {
    publicSubscriptionApi.plans().then((d) => setState({ loading: false, error: "", plans: d?.plans ?? [], paymentsAvailable: Boolean(d?.paymentsAvailable) }),
      (e) => setState({ loading: false, error: billingError(e, "Plans could not be loaded.").message, plans: [], paymentsAvailable: false }));
  }, []);

  const link = (planId, chosen) => `${ROUTES.AUTH.REGISTER_INSTITUTE}?plan=${encodeURIComponent(planId)}&cycle=${encodeURIComponent(chosen)}`;

  return (
    <PublicBillingShell wide eyebrow="For technical training institutes" title="Plans for every institute"
      description="Run courses, batches, mentors, students and fees on Kini EduHub. Start with a free trial where available.">
      <div className="mb-6 flex justify-center">
        <div role="radiogroup" aria-label="Billing period" className="inline-flex rounded-xl border border-slate-200 bg-white p-1 dark:border-slate-700 dark:bg-slate-900">
          {["Monthly", "Annual"].map((c) => (
            <button key={c} type="button" role="radio" aria-checked={cycle === c} onClick={() => setCycle(c)}
              className={`rounded-lg px-4 py-2 text-sm font-bold ${cycle === c ? "bg-[#0B1F4D] text-white" : "text-slate-600 dark:text-slate-300"}`}>{c}</button>
          ))}
        </div>
      </div>
      {state.loading ? <LoadingPanel text="Loading plans…" /> : state.error ? <ErrorPanel message={state.error} /> : !state.plans.length ? (
        <EmptyPanel title="Plans are coming soon" text="You can still register your institute; Kini EduHub will contact you." action={<Link to={ROUTES.AUTH.REGISTER_INSTITUTE} className="font-semibold text-blue-600">Register your institute</Link>} />
      ) : (
        <div className="grid gap-5 md:grid-cols-2 lg:grid-cols-3">
          {state.plans.map((p, index) => {
            const annual = p.annualPrice > 0 ? p.annualPrice : p.monthlyPrice * 12;
            const price = cycle === "Annual" ? annual : p.monthlyPrice;
            const featured = state.plans.length >= 3 && index === 1;
            return (
              <article key={p.planId} className={`flex flex-col rounded-3xl border bg-white p-6 shadow-sm dark:bg-slate-900 ${featured ? "border-[#F59E0B] ring-2 ring-[#F59E0B]/30" : "border-slate-200 dark:border-slate-800"}`}>
                {featured && <span className="mb-3 self-start rounded-full bg-amber-100 px-3 py-1 text-xs font-bold text-amber-800">Most popular</span>}
                <h2 className="text-xl font-bold text-[#0B1F4D] dark:text-white">{p.name}</h2>
                {p.description && <p className="mt-1 text-sm text-slate-500">{p.description}</p>}
                <p className="mt-4 text-4xl font-extrabold text-slate-900 dark:text-white">{money(price, p.currency)}</p>
                <p className="text-sm text-slate-500">per {cycle === "Annual" ? "year" : "month"}{p.discountPercent > 0 ? ` · ${p.discountPercent}% off at checkout` : ""}</p>
                <ul className="mt-5 flex-1 space-y-2 text-sm text-slate-700 dark:text-slate-300">
                  {[`${limitText(p.maxStudents)} students`, `${limitText(p.maxMentors)} mentors`, `${limitText(p.maxEmployees)} employees`, `${limitText(p.maxBranches)} branches`,
                    `${storageText(p.maxStorageMb)} storage`, ...p.features].map((f) => <li key={f} className="flex gap-2"><Check className="mt-0.5 h-4 w-4 shrink-0 text-emerald-500" />{f}</li>)}
                </ul>
                <div className="mt-6 space-y-2">
                  {state.paymentsAvailable && (
                    <Link to={link(p.planId, cycle)} className="flex h-11 items-center justify-center rounded-xl bg-[#0B1F4D] text-sm font-bold text-white hover:bg-[#13306e]">Choose {p.name}</Link>
                  )}
                  {p.trialDays > 0 && (
                    <Link to={link(p.planId, "Trial")} className="flex h-11 items-center justify-center gap-2 rounded-xl border border-[#F59E0B] text-sm font-bold text-[#B45309] hover:bg-amber-50 dark:hover:bg-amber-500/10"><Sparkles className="h-4 w-4" /> Start {p.trialDays}-day free trial</Link>
                  )}
                </div>
              </article>
            );
          })}
        </div>
      )}
      <p className="mt-8 text-center text-sm text-slate-500">Already registered? <Link to={ROUTES.SUBSCRIPTION.STATUS} className="font-semibold text-blue-600 hover:underline">Check your registration status</Link> · <Link to={ROUTES.AUTH.LOGIN} className="font-semibold text-blue-600 hover:underline">Sign in</Link></p>
    </PublicBillingShell>
  );
}
