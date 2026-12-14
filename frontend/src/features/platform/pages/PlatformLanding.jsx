import { useEffect, useRef, useState } from "react";
import { Link, useLocation } from "react-router-dom";
import {
  ArrowRight, ArrowUp, BarChart3, BookOpen, Building2, CalendarDays, Check, ChevronDown, ClipboardList, Cloud, Code, Cpu, CreditCard, Globe,
  GraduationCap, Headset, Inbox, IndianRupee, Info, Landmark, LayoutGrid, Layers, Mail, MapPin, PenTool, PlayCircle, Rocket, Settings,
  ShieldCheck, Smartphone, TrendingUp, UserCog, Users, Wallet, Wrench,
} from "lucide-react";
import "@fontsource-variable/plus-jakarta-sans";
import { ROUTES } from "@shared/constants/routeConstants";
import { publicSubscriptionApi } from "@shared/services/subscriptionBillingApi";
import { operationsError, platformEnquiryApi } from "@shared/services/operationsApi";
import { limitText, money, storageText } from "@shared/utils/billingFormat";
import PlatformHeader from "../components/PlatformHeader";
import PlatformFooter from "../components/PlatformFooter";
import useSupportEmail from "../components/useSupportEmail";
import { PIRNAV_SERVICES } from "../pirnav";
import {
  gsap, MOTION, ScrollTrigger, countUp, drawStroke, float, maskLines, parallax, revealHead, revealUp, useSectionMotion,
} from "../motion/motion";
import usePageScroll, { scrollToTop } from "../motion/usePageScroll";
import "../platform.css";
import "../landing.css";

/**
 * PIRNAV's public platform page, served at /platform. PIRNAV owns the platform; KINI is one of its
 * institutes and keeps its own website at "/", which is untouched. Prices, limits, trial and grace days come from the
 * live public plans API; nothing about plans is hard-coded. The support email comes from Platform
 * Settings and is shown only when one has been set.
 */

/** Plan the owner chose to highlight on this page (a presentation choice, not plan data). */
const RECOMMENDED_PLAN_CODE = "PROFESSIONAL";

const registerLink = (plan, cycle = "Monthly") =>
  plan ? `${ROUTES.AUTH.REGISTER_INSTITUTE}?plan=${encodeURIComponent(plan.planId)}&cycle=${encodeURIComponent(cycle)}` : ROUTES.AUTH.REGISTER_INSTITUTE;

/**
 * A plan's features including the ones it inherits ("Everything in Basic" pulls in Basic's list),
 * read from the plans themselves so the page never keeps its own copy of what a plan includes.
 */
const featureSet = (plan, plans, seen = new Set()) => {
  if (!plan || seen.has(plan.planId)) return [];
  seen.add(plan.planId);
  return (plan.features ?? []).flatMap((f) => {
    const parent = /^Everything in (.+)$/i.exec(f.trim());
    const base = parent && plans.find((p) => p.name.toLowerCase() === parent[1].trim().toLowerCase());
    return base ? [f, ...featureSet(base, plans, seen)] : [f];
  });
};
const hasFeature = (plan, plans, pattern) => featureSet(plan, plans).some((f) => pattern.test(f));
const supportText = (plan, plans) => {
  const parts = [hasFeature(plan, plans, /priority support/i) ? "Priority support" : "Support tickets"];
  if (hasFeature(plan, plans, /dedicated onboarding/i)) parts.push("dedicated onboarding");
  return parts.join(", ");
};
const countText = (value, noun) => (value == null ? `Unlimited ${noun}` : `Up to ${value.toLocaleString("en-IN")} ${noun}`);

/** "2 months free" when every plan's yearly price works out to the same whole number of free months; otherwise nothing. */
const freeMonthsText = (plans) => {
  const months = [...new Set(plans.filter((p) => p.monthlyPrice > 0).map((p) => Math.round(12 - p.annualPrice / p.monthlyPrice)))];
  return months.length === 1 && months[0] > 0 ? `${months[0]} month${months[0] === 1 ? "" : "s"} free` : "";
};

function usePlans() {
  const [state, setState] = useState({ loading: true, plans: [], error: false });
  useEffect(() => {
    let alive = true;
    publicSubscriptionApi.plans().then(
      (d) => alive && setState({ loading: false, plans: [...(d?.plans ?? [])].sort((a, b) => (a.sortOrder ?? 0) - (b.sortOrder ?? 0)), error: false }),
      () => alive && setState({ loading: false, plans: [], error: true }));
    return () => { alive = false; };
  }, []);
  return state;
}

const Tick = () => <span className="check" aria-hidden="true"><Check size={13} strokeWidth={3.2} /></span>;

// ----------------------------------------------------------------------------------------------
// Product previews (sample data, labelled as such)
// ----------------------------------------------------------------------------------------------

const ADMISSIONS = [["Jun", 18], ["Jul", 24], ["Aug", 21], ["Sep", 33], ["Oct", 29], ["Nov", 41]];
const ADMISSIONS_GROWTH = Math.round(((ADMISSIONS.at(-1)[1] - ADMISSIONS.at(-2)[1]) / ADMISSIONS.at(-2)[1]) * 100);
const RECENT = [
  { course: "React Course", amount: 14999, status: "Verified" },
  { course: "Python Course", amount: 12499, status: "Verified", flips: true },
  { course: "UI/UX Course", amount: 8999, status: "Verified" },
  { course: "Data Science", amount: 11999, status: "Pending" },
];
const DASH_STATS = [
  [Users, 248, "Total Students", "+6.8%"],
  [BookOpen, 12, "Active Courses", "+9.1%"],
  [IndianRupee, 386450, "Fees Verified", "+18.4%", true],
];

function AdmissionsChart() {
  const w = 260; const h = 100; const pad = 10;
  const max = Math.max(...ADMISSIONS.map(([, v]) => v));
  const x = (i) => pad + (i * (w - 2 * pad)) / (ADMISSIONS.length - 1);
  const y = (v) => h - (v / max) * (h - 44);
  const line = ADMISSIONS.map(([, v], i) => `${i ? "L" : "M"}${x(i).toFixed(1)},${y(v).toFixed(1)}`).join(" ");
  // The growth bubble sits over the last segment, like a chart tooltip.
  const bx = (x(ADMISSIONS.length - 2) + x(ADMISSIONS.length - 1)) / 2 + 4;
  return (
    <svg className="chart" viewBox={`0 0 ${w} ${h + 20}`} aria-hidden="true">
      <defs>
        <linearGradient id="kpl-chart-fill" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="#11a394" stopOpacity=".24" /><stop offset="1" stopColor="#11a394" stopOpacity="0" />
        </linearGradient>
      </defs>
      {[30, 60, 90].map((gy) => <line key={gy} className="grid-l" x1={pad - 2} x2={w - pad + 2} y1={gy} y2={gy} />)}
      <path className="area" d={`${line} L${x(ADMISSIONS.length - 1)},${h} L${x(0)},${h} Z`} />
      <path className="line" d={line} />
      {ADMISSIONS.map(([m, v], i) => (
        <g key={m}>
          <circle className="dot" cx={x(i)} cy={y(v)} r="3.5" />
          <text x={Math.min(x(i), w - 14)} y={h + 15} textAnchor="middle">{m}</text>
        </g>
      ))}
      <g className="chart-tip" transform={`translate(${bx} 2)`}>
        <rect x="-27" y="0" width="54" height="27" rx="6" />
        <path d="M-5 27 L0 33 L5 27 Z" />
        <text className="chart-tip-v" x="0" y="12" textAnchor="middle">+{ADMISSIONS_GROWTH}%</text>
        <text className="chart-tip-l" x="0" y="22" textAnchor="middle">Admissions</text>
      </g>
    </svg>
  );
}

function DashboardPreview({ pendingFlip }) {
  const nav = [[LayoutGrid, "Dashboard"], [Users, "Students"], [BookOpen, "Courses"], [CreditCard, "Payments"], [BarChart3, "Reports"], [Settings, "Settings"]];
  return (
    <div className="dash" role="img" aria-label={`Example institute dashboard with sample data: 248 students, 12 active courses, ${money(386450)} fees verified this month, admissions up ${ADMISSIONS_GROWTH}% in November, and recent course payments.`}>
      <aside className="dash-side" aria-hidden="true">
        <div className="dash-brand">PIRNAV</div>
        <div className="dash-nav">
          {nav.map(([Icon, label], i) => <div key={label} className={i === 0 ? "on" : undefined}><Icon />{label}</div>)}
        </div>
      </aside>
      <div className="dash-main" aria-hidden="true">
        <div className="dash-top"><b>Institute Dashboard</b><span className="dash-range">This Month<ChevronDown /></span></div>
        <div className="stats">
          {DASH_STATS.map(([Icon, value, label, trend, isMoney]) => (
            <div className="stat" key={label}>
              <span className="stat-ic"><Icon /></span>
              <div>
                <div className="stat-v" data-count={value} data-money={isMoney ? "" : undefined}>{isMoney ? money(value) : value}</div>
                <div className="stat-l">{label}</div>
                <div className="stat-t"><ArrowUp />{trend}</div>
              </div>
            </div>
          ))}
        </div>
        <div className="dash-row">
          <div className="panel"><h4>Admissions Overview</h4><AdmissionsChart /></div>
          <div className="panel">
            <h4>Recent Payments</h4>
            <div className="pay-list">
              {RECENT.map((r) => {
                const status = r.flips && pendingFlip ? "Pending" : r.status;
                return (
                  <div className="pay" key={r.course}>
                    <b>{money(r.amount)}</b><span className="n">{r.course}</span>
                    <span className={`badge ${status === "Verified" ? "ok" : "wait"}`} data-flip={r.flips ? "" : undefined}>{status}</span>
                  </div>
                );
              })}
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}

/** A decorative stand-in for the institute's QR code (not scannable; the real one comes from payment settings). */
function SampleQr() {
  const cells = [];
  const n = 21;
  const finder = (r, c) => [[0, 0], [0, n - 7], [n - 7, 0]].some(([fr, fc]) => r >= fr && r < fr + 7 && c >= fc && c < fc + 7);
  const finderOn = (r, c) => {
    const [fr, fc] = [[0, 0], [0, n - 7], [n - 7, 0]].find(([a, b]) => r >= a && r < a + 7 && c >= b && c < b + 7);
    const dr = r - fr; const dc = c - fc;
    return dr === 0 || dr === 6 || dc === 0 || dc === 6 || (dr >= 2 && dr <= 4 && dc >= 2 && dc <= 4);
  };
  for (let r = 0; r < n; r++) {
    for (let c = 0; c < n; c++) {
      const on = finder(r, c) ? finderOn(r, c) : ((r * 7 + c * 13 + r * c) % 5 < 2);
      if (on) cells.push(<rect key={`${r}-${c}`} x={c} y={r} width="1" height="1" />);
    }
  }
  return <svg viewBox={`0 0 ${n} ${n}`} shapeRendering="crispEdges" aria-hidden="true"><g fill="#1b1f25">{cells}</g></svg>;
}

// ----------------------------------------------------------------------------------------------
// Sections
// ----------------------------------------------------------------------------------------------

const PLATFORM_MODULES = [
  "Admissions and website enquiries",
  "Courses, batches and live classes",
  "Fee collection with UPI verification",
  "Student and mentor portals",
  "Staff, HR and payroll",
  "Multiple branches in one account",
];

const HERO_FEATURES = [[Landmark, "Institute", "Management"], [Layers, "Admissions", "& Fees"], [GraduationCap, "Courses", "& Training"]];

/**
 * Facts the page itself states, so the row never claims more than PIRNAV can back up. Counts come from the
 * lists on this page and the trial length from the live plans. Replace with audited figures (institutes,
 * students, uptime) once PIRNAV has them.
 */
const heroFacts = (trialDays) => [
  [LayoutGrid, PLATFORM_MODULES.length, "", "Modules"],
  [Users, 4, "", "User roles"],
  ...(trialDays > 0 ? [[CalendarDays, trialDays, "-day", "Free trial"]] : []),
  [ShieldCheck, 0, "%", "Fee commission"],
];

function Hero({ trialDays }) {
  const ref = useRef(null);
  const [pendingFlip, setPendingFlip] = useState(false);
  const facts = heroFacts(trialDays);

  useSectionMotion(ref, ({ q, desktop }) => {
    setPendingFlip(true);
    maskLines(q("h1"), { scroll: false, delay: 0.25, type: "words" });
    const intro = gsap.timeline({ delay: 0.1, defaults: { ease: MOTION.ease } });
    intro
      .from(q(".hero-badge"), { autoAlpha: 0, y: 12, duration: 0.5, clearProps: "transform" })
      .fromTo(q(".hero h1 .accent"), { "--swoosh": 0 }, { "--swoosh": 1, duration: 0.9, ease: "power2.inOut" }, 1.0)
      .from(q("[data-hero]"), { autoAlpha: 0, y: 18, duration: 0.7, stagger: 0.1, clearProps: "transform" }, 0.75)
      .from(q(".hero-feature"), { autoAlpha: 0, y: 12, duration: 0.5, stagger: 0.08 }, 0.95)
      .from(q(".hero-fact"), { autoAlpha: 0, y: 12, duration: 0.5, stagger: 0.08 }, 1.3)
      .from(q(".hero-orb"), { scale: 0.8, autoAlpha: 0, duration: 1.2, ease: "expo.out" }, 0.3)
      .from(q(".hero-ring"), { scale: 0.9, autoAlpha: 0, duration: 1.2, ease: "expo.out" }, 0.5)
      .from(q(".laptop"), { y: 60, autoAlpha: 0, duration: 1.2, ease: "expo.out" }, 0.45)
      .from(q(".podium"), { scaleX: 0.7, autoAlpha: 0, duration: 1, ease: "expo.out" }, 0.55)
      .from(q(".dash-nav div"), { x: -10, autoAlpha: 0, duration: 0.4, stagger: 0.05 }, 1.0)
      .from(q(".stat"), { y: 14, autoAlpha: 0, duration: 0.5, stagger: 0.08 }, 1.05)
      .from(q(".pay"), { x: 14, autoAlpha: 0, duration: 0.45, stagger: 0.08 }, 1.3)
      .from(q(".hero-tile"), { scale: 0.6, autoAlpha: 0, duration: 0.6, stagger: 0.12, ease: "back.out(1.7)", clearProps: "scale" }, 1.4)
      .from(q(".chart-tip"), { autoAlpha: 0, y: 6, duration: 0.5, ease: "back.out(2)" }, 2.3)
      .add(() => setPendingFlip(false), 2.6)
      .fromTo(q("[data-flip]"), { scale: 0.7 }, { scale: 1, duration: 0.5, ease: "back.out(2.5)", immediateRender: false }, 2.62);
    q(".dash [data-count]").forEach((el) => {
      const fmt = el.hasAttribute("data-money") ? (v) => money(Math.round(v)) : undefined;
      intro.add(countUp(el, Number(el.dataset.count), { scroll: false, format: fmt }), 1.1);
    });
    q(".hero-fact [data-count]").forEach((el) => {
      const to = Number(el.dataset.count);
      if (to > 0) intro.add(countUp(el, to, { scroll: false, duration: 1.2 }), 1.4);
    });
    intro
      .add(drawStroke(q(".chart .line")[0]), 1.2)
      .from(q(".chart .area"), { autoAlpha: 0, duration: 1.2 }, 1.6)
      .from(q(".chart .dot"), { scale: 0, transformOrigin: "50% 50%", duration: 0.4, stagger: 0.16, ease: "back.out(3)" }, 1.2);

    let cleanupTilt;
    if (desktop) {
      float(q(".laptop-float")[0], { y: 10, delay: 1.8 });
      q(".hero-tile").forEach((t, i) => gsap.to(t, { y: i % 2 ? 9 : -9, duration: 2.6 + i * 0.4, repeat: -1, yoyo: true, ease: "sine.inOut", delay: 2 + i * 0.3 }));
      const scrub = { trigger: ref.current, start: "top top", end: "bottom top", scrub: true };
      gsap.to(q(".hero-visual"), { yPercent: -8, ease: "none", scrollTrigger: scrub });
      gsap.to(q(".hero-orb"), { yPercent: 10, ease: "none", scrollTrigger: { ...scrub } });

      // A gentle tilt toward a fine pointer, on top of the laptop's resting angle.
      if (window.matchMedia("(pointer: fine)").matches) {
        const tilt = q(".laptop-tilt")[0];
        const rx = gsap.quickTo(tilt, "rotationX", { duration: 0.8, ease: "power3" });
        const ry = gsap.quickTo(tilt, "rotationY", { duration: 0.8, ease: "power3" });
        const hero = ref.current;
        const move = (e) => { const r = hero.getBoundingClientRect(); ry(((e.clientX - r.left) / r.width - 0.5) * 6); rx(-((e.clientY - r.top) / r.height - 0.5) * 4); };
        const leave = () => { rx(0); ry(0); };
        hero.addEventListener("pointermove", move);
        hero.addEventListener("pointerleave", leave);
        cleanupTilt = () => { hero.removeEventListener("pointermove", move); hero.removeEventListener("pointerleave", leave); };
      }
    }
    // Scrolling on to the next section: the stage eases back a touch. Transform only, on its own layer: fading a
    // container this large would repaint the whole dashboard on every scroll frame.
    gsap.to(q(".hero-grid"), {
      scale: 0.96, ease: "none", transformOrigin: "50% 0%",
      scrollTrigger: { trigger: ref.current, start: "top top", end: "bottom top", scrub: true },
    });
    return () => { cleanupTilt?.(); setPendingFlip(false); };
  });

  return (
    <section className="hero" id="top" aria-labelledby="kp-hero-h" ref={ref}>
      <div className="aurora" aria-hidden="true"><i /><i /><i /></div>
      <div className="container hero-grid">
        <div className="hero-copy">
          <span className="hero-badge"><Rocket aria-hidden="true" />PIRNAV Software Solutions</span>
          <h1 id="kp-hero-h">Software built to run <span className="accent">real work.</span></h1>
          <p className="lead" data-hero="">We design and build SaaS platforms, custom software, and web &amp; mobile apps for businesses and institutions, and we run them for the long term.</p>
          <ul className="hero-features">
            {HERO_FEATURES.map(([Icon, a, b]) => (
              <li className="hero-feature" key={a}><span className="hero-feature-ic" aria-hidden="true"><Icon /></span><span>{a}<br />{b}</span></li>
            ))}
          </ul>
          <div className="hero-actions" data-hero="">
            <a href="#contact" className="btn btn-primary btn-lg"><span>Request a Demo</span><ArrowRight className="arrow" /></a>
            <a href="#onboarding" className="btn btn-outline btn-lg"><PlayCircle aria-hidden="true" /><span>See how it works</span></a>
          </div>
          <dl className="hero-facts">
            {facts.map(([Icon, value, unit, label]) => (
              <div className="hero-fact" key={label}>
                <Icon aria-hidden="true" />
                <div><dt className="sr-only">{label}</dt><dd><strong><span data-count={value}>{value}</span>{unit}</strong><span>{label}</span></dd></div>
              </div>
            ))}
          </dl>
        </div>
        <div className="hero-visual">
          <div className="hero-orb" aria-hidden="true" />
          <div className="hero-ring" aria-hidden="true" />
          <span className="hero-dots hero-dots--a" aria-hidden="true" />
          <span className="hero-dots hero-dots--b" aria-hidden="true" />
          <div className="laptop-float">
            <div className="laptop-tilt">
              <div className="laptop">
                <div className="laptop-screen"><DashboardPreview pendingFlip={pendingFlip} /></div>
                <div className="laptop-base" aria-hidden="true"><span /></div>
              </div>
            </div>
            <div className="podium" aria-hidden="true" />
          </div>
          <span className="hero-tile hero-tile--cap" aria-hidden="true"><GraduationCap /></span>
          <span className="hero-tile hero-tile--users" aria-hidden="true"><Users /></span>
          <span className="hero-tile hero-tile--rupee" aria-hidden="true"><IndianRupee /></span>
          <p className="hero-note">Sample data, for illustration</p>
        </div>
      </div>
      <svg className="hero-wave" viewBox="0 0 1440 120" preserveAspectRatio="none" aria-hidden="true">
        <path d="M0 70 C 240 20 420 110 720 78 C 1000 48 1200 100 1440 60 L1440 120 L0 120 Z" />
      </svg>
    </section>
  );
}

/** A centred section head: eyebrow, heading, optional lead. */
function SectionHead({ eyebrow, id, title, lead, className = "section-head" }) {
  return (
    <div className={className}>
      <span className="eyebrow">{eyebrow}</span>
      <h2 className="h2" id={id}>{title}</h2>
      {lead ? <p className="lead">{lead}</p> : null}
    </div>
  );
}

/** Cards rise in sequence; on wide screens the solution cards follow the scroll instead. */
function useCardGrid(ref, { scrub = false } = {}) {
  useSectionMotion(ref, ({ q, mobile }) => {
    revealHead(q(".section-head"));
    const cards = q(".grid-3 > .card");
    if (scrub && !mobile) {
      gsap.from(cards, {
        autoAlpha: 0, y: 60, scale: 0.97, stagger: 0.15, ease: "power2.out",
        scrollTrigger: { trigger: q(".grid-3")[0], start: "top 88%", end: "top 45%", scrub: 0.6 },
      });
    } else {
      revealUp(cards, { trigger: q(".grid-3")[0], y: 36, scale: 0.98, stagger: 0.08, start: "top 85%" });
    }
    cards.forEach((c) => gsap.from(c.querySelector(".icon-tile"), {
      scale: 0.6, rotate: -12, autoAlpha: 0, duration: 0.7, ease: "back.out(1.4)", clearProps: "transform,opacity,visibility",
      scrollTrigger: { trigger: c, start: "top 82%", once: true },
    }));
  });
}

const SERVICE_ICONS = [Layers, Code, Globe, Smartphone, PenTool, Cloud];
const SERVICE_TEXT = [
  "Multi-tenant SaaS products with subscriptions, roles, billing and an admin console, built to serve many customers from one platform.",
  "Software shaped around how your organisation actually works, from internal tools to complete operations systems.",
  "Fast, secure web applications and portals that work on every browser and screen size.",
  "Android and iOS apps that put your service in your customers' and staff's pockets.",
  "Research-led interface design: clear flows, consistent design systems and accessible screens.",
  "Cloud hosting, deployment, monitoring and day-to-day IT support for the software you depend on.",
];

function Card({ Icon, title, text }) {
  return (
    <article className="card">
      <div className="icon-tile" aria-hidden="true"><Icon /></div>
      <h3>{title}</h3>
      <p>{text}</p>
    </article>
  );
}

function Services() {
  const ref = useRef(null);
  useCardGrid(ref);
  return (
    <section className="section" id="services" aria-labelledby="kp-services-h" ref={ref}>
      <div className="container">
        <SectionHead eyebrow="Services" id="kp-services-h" title="What we build" lead="From the first wireframe to running in production, one team designs, builds and supports your software." />
        <div className="grid-3">
          {PIRNAV_SERVICES.map((title, i) => <Card key={title} Icon={SERVICE_ICONS[i]} title={title} text={SERVICE_TEXT[i]} />)}
        </div>
      </div>
    </section>
  );
}


function Products() {
  const ref = useRef(null);
  useSectionMotion(ref, ({ q }) => {
    revealHead(q(".section-head"));
    const product = q(".product")[0];
    gsap.timeline({ defaults: { ease: MOTION.ease }, scrollTrigger: { trigger: product, start: "top 82%", once: true } })
      .from(product, { autoAlpha: 0, y: 28, duration: 0.8, clearProps: "transform" })
      .fromTo(q(".media"), { clipPath: "inset(12% 12% 12% 12% round 22px)" }, { clipPath: "inset(0% 0% 0% 0% round 0px)", duration: 1.2, ease: "expo.out", clearProps: "clipPath" }, 0.1)
      .from(q(".product-body > :not(.checks)"), { autoAlpha: 0, y: 18, stagger: 0.08, duration: 0.6, clearProps: "transform" }, 0.3);
    revealUp(q(".product .checks li"), { trigger: q(".product .checks")[0], x: -12, y: 0, stagger: 0.07, duration: 0.5, start: "top 90%" });
    parallax(q(".media img")[0], { from: -4, to: 4, prop: "yPercent", trigger: q(".media")[0] });
    revealUp(q(".custom"), { y: 28 });
  });
  return (
    <section className="section section--tight" id="products" aria-labelledby="kp-products-h" ref={ref}>
      <div className="container">
        <SectionHead eyebrow="Products" id="kp-products-h" title="Software we've built and run" lead="Our own product, in daily use, and the custom work we take on for other organisations." />
        <article className="product">
          <div className="media">
            <img src="/platform/pirnav-office.webp" width="1360" height="1020" loading="lazy" alt="PIRNAV team members working on laptops at rows of desks in a bright, colourful office." />
          </div>
          <div className="product-body">
            <span className="pill"><span className="live-dot" aria-hidden="true" />Live product</span>
            <h3>Institute management platform</h3>
            <p>Everything a training institute runs on, in one place: admissions, courses, students, mentors, staff and fees. Each institute gets its own admin, staff, mentor and student accounts, and its data is kept apart from every other institute.</p>
            <ul className="checks">{PLATFORM_MODULES.map((m) => <li key={m}><Tick />{m}</li>)}</ul>
            <div className="product-actions">
              <a href="#plans" className="btn btn-primary"><span>See plans</span><ArrowRight className="arrow" /></a>
              <Link to={ROUTES.AUTH.REGISTER_INSTITUTE} className="btn btn-dark">Register your institute</Link>
            </div>
          </div>
        </article>
        <div className="custom">
          <div>
            <span className="pill pill-neutral"><Wrench aria-hidden="true" />Built to order</span>
            <h3>Custom solutions</h3>
            <p>Need software that doesn&apos;t exist yet? We take a problem from idea to a working product: discovery, design, development, launch and support.</p>
          </div>
          <a href="#contact" className="btn btn-outline">Discuss your project</a>
        </div>
      </div>
    </section>
  );
}

const SOLUTIONS = [
  [Inbox, "Admissions & enquiries", "Capture enquiries from your website, follow them up, and turn them into admissions without losing track."],
  [CalendarDays, "Courses & live classes", "Plan courses and batches, schedule live classes, and share material with each batch."],
  [Wallet, "Fees & payments", "Students pay your own UPI ID. Every payment is matched to its UTR before you verify it."],
  [Users, "Student & mentor portals", "Students follow their classes, payments and progress; mentors run their batches."],
  [UserCog, "Staff, HR & payroll", "Attendance, leave, payroll and roles for your team, on the plans that include HR."],
  [Building2, "Multi-branch operations", "Run several branches from one account, each with its own batches and staff."],
];

function Solutions() {
  const ref = useRef(null);
  useCardGrid(ref, { scrub: true });
  return (
    <section className="section section-soft solutions" id="solutions" aria-labelledby="kp-solutions-h" ref={ref}>
      <div className="container">
        <SectionHead eyebrow="Solutions" id="kp-solutions-h" title="Solutions for training institutes" lead="What the institute management platform takes care of, day to day." />
        <div className="grid-3">{SOLUTIONS.map(([Icon, title, text]) => <Card key={title} Icon={Icon} title={title} text={text} />)}</div>
      </div>
    </section>
  );
}

function Fees() {
  const points = ["Every payment matched to its UTR", "Verify or reject, with a reason the student sees", "A UTR can't be used twice"];
  const ref = useRef(null);
  useSectionMotion(ref, ({ q, mobile }) => {
    maskLines(q(".upi-a h2"), { start: "top 80%" });
    revealUp(q(".upi-a p"), { y: 16, delay: 0.3 });
    gsap.timeline({ scrollTrigger: { trigger: ref.current, start: "top 70%", once: true } })
      .from(q(".upi-b"), { clipPath: "inset(0% 0% 100% 0%)", duration: 1, ease: "expo.inOut", clearProps: "clipPath" })
      .from(q(".qr-card"), { y: 60, autoAlpha: 0, rotate: -3, duration: 0.9, ease: "expo.out", clearProps: "transform" }, "-=0.4")
      .from(q(".qr rect"), { autoAlpha: 0, duration: 0.01, stagger: { each: 0.0015, from: "random" } }, "-=0.5")
      .fromTo(q(".scan"), { y: 0 }, { y: 184, duration: 1.3, ease: "power1.inOut", repeat: 1, yoyo: true })
      .from(q(".toast"), { y: 14, autoAlpha: 0, scale: 0.9, duration: 0.5, ease: "back.out(2)" });
    if (!mobile) parallax(q(".qr-float")[0], { from: 40, to: -40, trigger: ref.current });
    revealUp([q(".upi-c h2")[0], q(".upi-c > p:not(.fine)")[0]], { trigger: q(".upi-c")[0], y: 24 });
    revealUp(q(".upi-c .checks li"), { trigger: q(".upi-c .checks")[0], x: -12, y: 0, stagger: 0.1, start: "top 90%" });
    revealUp(q(".upi-c .fine"), { y: 10, delay: 0.3 });
  });
  return (
    <section className="upi" id="features" aria-labelledby="kp-fees-h" ref={ref}>
      <div className="upi-a">
        <h2 id="kp-fees-h">Your UPI,<br />your fees.</h2>
        <p>Collect student fees through your own payment setup. Course fees go straight to your institute&apos;s UPI ID; PIRNAV never holds your students&apos; money.</p>
      </div>
      <div className="upi-b">
        <div className="qr-float">
          <div className="qr-card" role="img" aria-label="Example: a student's fee payment screen showing the institute's UPI QR code">
            <small>Course fee to</small>
            <div className="to">Sai Tech Academy</div>
            <div className="amt">{money(14999)}</div>
            <div className="course">Full Stack .NET</div>
            <div className="qr" aria-hidden="true"><SampleQr /><div className="scan" /></div>
            <small>Scan &amp; pay with any UPI app</small>
            <div className="upi-id">saitech@okaxis</div>
            <div className="toast" aria-hidden="true"><Check strokeWidth={3} />Payment detected · UTR matched</div>
          </div>
        </div>
      </div>
      <div className="upi-c">
        <h2>Track payments and verify with confidence.</h2>
        <p>See each student&apos;s payment history, check the transaction reference and reconcile it with your bank records. Where Online UPI is set up for your institute, payments are detected for you and you still confirm each one.</p>
        <ul className="checks">{points.map((p) => <li key={p}><Tick />{p}</li>)}</ul>
        <p className="fine">Your platform subscription is billed separately, by PIRNAV.</p>
      </div>
    </section>
  );
}

/** A plan's price: counts to the new figure and lifts in when the billing cycle changes, in a box that never resizes. */
function PlanPrice({ plan, annual }) {
  const amount = annual ? plan.annualPrice : plan.monthlyPrice;
  const [shown, setShown] = useState(amount);
  const prev = useRef(amount);
  const box = useRef(null);
  useEffect(() => {
    const from = prev.current;
    prev.current = amount;
    if (from === amount) return undefined;
    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches || !box.current) { setShown(amount); return undefined; }
    const o = { v: from };
    const parts = box.current.querySelectorAll(".amt, .per, .price-note");
    const tl = gsap.timeline()
      .to(parts, { y: -10, autoAlpha: 0, duration: 0.18, ease: "power2.in" })
      .add(() => setShown(Math.round(o.v)))
      .to(o, { v: amount, duration: 0.55, ease: "power3.out", onUpdate: () => setShown(Math.round(o.v)) })
      .fromTo(parts, { y: 10, autoAlpha: 0 }, { y: 0, autoAlpha: 1, duration: 0.4, ease: "power3.out", stagger: 0.04, clearProps: "transform,opacity,visibility" }, "<");
    return () => { tl.kill(); setShown(amount); gsap.set(parts, { clearProps: "transform,opacity,visibility" }); };
  }, [amount]);
  const perMonth = Math.round(plan.annualPrice / 12);
  return (
    <div ref={box}>
      <div className="price"><span className="amt">{money(shown, plan.currency)}</span><span className="per">/{annual ? "year" : "month"}</span></div>
      <div className="price-note">{annual ? `${money(perMonth, plan.currency)}/month, billed yearly` : "Billed monthly"}</div>
    </div>
  );
}

function Plans({ plans, error, loading }) {
  const [cycle, setCycle] = useState("Monthly");
  const annual = cycle === "Annual";
  const free = freeMonthsText(plans);
  const ref = useRef(null);
  useSectionMotion(ref, ({ q }) => {
    revealHead(q(".section-head"));
    revealUp(q(".toggle-wrap"), { y: 16 });
    const cards = q(".plan");
    if (!cards.length) return;
    const tl = gsap.timeline({ scrollTrigger: { trigger: q(".plans")[0], start: "top 82%", once: true } });
    cards.forEach((card, i) => {
      const hl = card.classList.contains("featured");
      tl.from(card, { autoAlpha: 0, y: hl ? 64 : 40, scale: hl ? 0.95 : 0.98, duration: hl ? 1 : 0.75, ease: MOTION.ease, clearProps: "transform,opacity,visibility" }, i * 0.1 + (hl ? 0.15 : 0));
      if (hl) tl.from(card.querySelector(".tag"), { y: 10, autoAlpha: 0, duration: 0.5, ease: "back.out(2)" }, ">-0.35");
    });
  }, [plans.length]);
  return (
    <section className="section" id="plans" aria-labelledby="kp-plans-h" ref={ref}>
      <div className="container">
        <SectionHead eyebrow="Plans" id="kp-plans-h" title="Find your plan" lead="Choose the right subscription for your institute. Start with what you need and upgrade as you grow." className="section-head section-head--tight" />
        <div className="toggle-wrap">
          <div className={`toggle${annual ? " yearly" : ""}`} role="group" aria-label="Billing period">
            <span className="thumb" aria-hidden="true" />
            {["Monthly", "Annual"].map((c) => (
              <button key={c} type="button" aria-pressed={cycle === c} onClick={() => setCycle(c)}>
                {c === "Monthly" ? "Monthly" : <>Yearly{free ? <span className="save">{free}</span> : null}</>}
              </button>
            ))}
          </div>
        </div>
        {error && <p className="state">Plans couldn&apos;t load right now. <Link to={ROUTES.SUBSCRIPTION.PLANS}>See all plans</Link>.</p>}
        {loading && <p className="state">Loading plans…</p>}
        <div className="plans">
          {plans.map((p) => {
            const recommended = p.code === RECOMMENDED_PLAN_CODE;
            const extra = (p.features ?? []).find((f) => !/^Everything in/i.test(f));
            return (
              <article key={p.planId} className={`plan${recommended ? " featured" : ""}`}>
                {recommended && <span className="tag">Recommended</span>}
                <h3>{p.name}</h3>
                <p className="desc">{p.description}</p>
                <PlanPrice plan={p} annual={annual} />
                <ul className="checks">
                  <li><Tick />{countText(p.maxStudents, "students")}</li>
                  <li><Tick />{countText(p.maxMentors, "mentors")}</li>
                  <li><Tick />{countText(p.maxBranches, p.maxBranches === 1 ? "branch" : "branches")}</li>
                  {extra && <li><Tick />{extra}</li>}
                  {p.trialDays > 0 && <li><Tick />{p.trialDays}-day free trial</li>}
                </ul>
                <Link to={registerLink(p, cycle)} className={`btn btn-block ${recommended ? "btn-primary" : "btn-outline"}`}><span>Choose {p.name}</span></Link>
              </article>
            );
          })}
        </div>
      </div>
    </section>
  );
}

function Steps({ trialDays }) {
  const steps = [
    [ClipboardList, "Register your institute", "Enter your details"],
    [LayoutGrid, "Choose your plan", trialDays ? `Or a ${trialDays}-day trial` : "Pick the best plan"],
    [CreditCard, "Complete payment", "Pay by UPI"],
    [ShieldCheck, "Verification", "Get approved"],
    [Rocket, "Set up your institute", "Configure and launch"],
  ];
  const ref = useRef(null);
  useSectionMotion(ref, ({ q, wide }) => {
    revealHead(q(".section-head"));
    const items = q(".step");
    const last = items.length - 1;
    revealUp(items, { trigger: q(".timeline")[0], y: 24, stagger: 0.1, start: "top 85%" });
    gsap.fromTo(q(".tl-fill"), wide ? { scaleX: 0 } : { scaleY: 0 }, {
      ...(wide ? { scaleX: 1 } : { scaleY: 1 }), ease: "none",
      scrollTrigger: {
        trigger: q(".timeline")[0], start: wide ? "top 70%" : "top 65%", end: wide ? "bottom 45%" : "bottom 55%", scrub: 0.6,
        onUpdate: (self) => items.forEach((s, i) => s.classList.toggle("on", self.progress > 0 && self.progress >= i / last - 0.02)),
      },
    });
    revealUp(q(".tl-note"), { y: 16 });
    return () => items.forEach((s) => s.classList.remove("on"));
  });
  return (
    <section className="section section-soft" id="onboarding" aria-labelledby="kp-steps-h" ref={ref}>
      <div className="container">
        <SectionHead eyebrow="Onboarding" id="kp-steps-h" title="From sign-up to first class" lead="Get started in a few steps and be ready to welcome students." />
        <div className="timeline-wrap">
          <span className="tl-track" aria-hidden="true"><span className="tl-fill" /></span>
          <ol className="timeline">
            {steps.map(([Icon, title, sub], i) => (
              <li className="step" key={title}>
                <span className="num">{String(i + 1).padStart(2, "0")}</span>
                <div className="circle" aria-hidden="true"><Icon /></div>
                <h3>{title}</h3>
                <p>{sub}</p>
              </li>
            ))}
          </ol>
        </div>
        <p className="tl-note"><Info aria-hidden="true" /><span>Your payment is checked by our finance team and your institute is approved by a PIRNAV administrator before you can sign in.</span></p>
      </div>
    </section>
  );
}

function Pricing({ plans }) {
  const ref = useRef(null);
  useSectionMotion(ref, ({ q }) => {
    revealHead(q(".compare-head"));
    const table = q(".table-scroll")[0];
    if (!table) return;
    revealUp(table, { y: 24 });
    gsap.from(q("tbody tr, tfoot tr"), { autoAlpha: 0, y: 10, duration: 0.4, stagger: 0.035, clearProps: "transform,opacity,visibility", scrollTrigger: { trigger: table, start: "top 80%", once: true } });
  }, [plans.length]);
  if (!plans.length) return null;
  const hlCol = plans.findIndex((p) => p.code === RECOMMENDED_PLAN_CODE);
  const hl = (i, extra = "") => [i === hlCol ? "hl" : "", extra].filter(Boolean).join(" ") || undefined;
  const hr = (p) => hasFeature(p, plans, /HR/);
  const rows = [
    ["Price / year", (p) => money(p.annualPrice, p.currency)],
    ["Students", (p) => limitText(p.maxStudents)],
    ["Mentors", (p) => limitText(p.maxMentors)],
    ["Staff", (p) => limitText(p.maxEmployees)],
    ["Branches", (p) => limitText(p.maxBranches)],
    ["Courses", (p) => limitText(p.maxCourses)],
    ["Batches", (p) => limitText(p.maxBatches)],
    ["Storage", (p) => storageText(p.maxStorageMb)],
    ["HR & payroll", (p) => (hr(p) ? "Included" : "Not included"), (p) => (hr(p) ? "yes" : "no")],
    ["Support", (p) => supportText(p, plans)],
    ["Free trial", (p) => (p.trialDays ? `${p.trialDays} days` : "None")],
  ];
  return (
    <section className="section" id="pricing" aria-labelledby="kp-pricing-h" ref={ref}>
      <div className="container">
        <SectionHead eyebrow="Pricing" id="kp-pricing-h" title="Compare every plan" className="compare-head" />
        <div className="table-scroll" tabIndex={0} role="region" aria-labelledby="kp-pricing-h">
          <table>
            <thead><tr><th scope="col"><span className="sr-only">Feature</span></th>{plans.map((p, i) => <th scope="col" key={p.planId} className={hl(i)}>{p.name}</th>)}</tr></thead>
            <tbody>
              <tr className="big"><th scope="row">Price / month</th>{plans.map((p, i) => <td key={p.planId} className={hl(i)}>{money(p.monthlyPrice, p.currency)}</td>)}</tr>
              {rows.map(([label, value, cls]) => (
                <tr key={label}><th scope="row">{label}</th>{plans.map((p, i) => <td key={p.planId} className={hl(i, cls?.(p))}>{value(p)}</td>)}</tr>
              ))}
            </tbody>
            <tfoot>
              <tr><td />{plans.map((p, i) => (
                <td key={p.planId} className={hl(i)}><Link to={registerLink(p)} className={`btn btn-sm ${i === hlCol ? "btn-primary" : "btn-dark"}`}><span>Choose {p.name}</span></Link></td>
              ))}</tr>
            </tfoot>
          </table>
        </div>
      </div>
    </section>
  );
}

const REASONS = [
  [Users, "Experienced development team", "Designers and engineers who have shipped and supported software used every day."],
  [TrendingUp, "Scalable solutions", "Architecture that grows from your first customer to many, without a rewrite."],
  [Cpu, "Modern technology", "Current, well-supported frameworks and cloud services, chosen for the long term."],
  [ShieldCheck, "Secure architecture", "Role-based access, separated customer data and audit trails, designed in from the start."],
  [Headset, "Reliable technical support", "A support desk with tracked tickets and response targets after launch."],
];

function WhyPirnav() {
  const ref = useRef(null);
  useSectionMotion(ref, ({ q, desktop }) => {
    const intro = q(".sticky")[0];
    revealUp(q(".sticky .eyebrow"), { trigger: intro, y: 12, duration: MOTION.fast });
    maskLines(q(".sticky h2"), { trigger: intro });
    revealUp(q(".sticky .lead, .sticky .btn"), { trigger: intro, y: 16, delay: 0.3, stagger: 0.1 });
    q(".why").forEach((row) => {
      revealUp(row, { y: 32, start: "top 88%" });
      if (desktop) ScrollTrigger.create({ trigger: row, start: "top 62%", end: "bottom 62%", toggleClass: { targets: row, className: "is-active" } });
    });
  });
  return (
    <section className="section section--tight" id="why" aria-labelledby="kp-why-h" ref={ref}>
      <div className="container split">
        <div className="sticky">
          <span className="eyebrow">Why PIRNAV</span>
          <h2 className="h2" id="kp-why-h">A partner for the whole life of your software</h2>
          <p className="lead">We don&apos;t hand over code and leave. We build it, run it and keep improving it with you.</p>
          <a href="#contact" className="btn btn-primary btn-gap"><span>Get in touch</span><ArrowRight className="arrow" /></a>
        </div>
        <div className="why-list">
          {REASONS.map(([Icon, title, text]) => (
            <div className="why" key={title}>
              <div className="icon-tile" aria-hidden="true"><Icon /></div>
              <div><h3>{title}</h3><p>{text}</p></div>
            </div>
          ))}
        </div>
      </div>
    </section>
  );
}

function About() {
  const ref = useRef(null);
  useSectionMotion(ref, ({ q }) => {
    const text = q(".body")[0];
    revealUp(q(".body .eyebrow"), { trigger: text, y: 12, duration: MOTION.fast });
    maskLines(q(".body h2"), { trigger: text });
    revealUp(q(".body p, .body .btn"), { trigger: text, y: 18, delay: 0.25, stagger: 0.1 });
    const img = q(".about-img")[0];
    gsap.fromTo(img, { clipPath: "inset(12% 12% 12% 12% round 22px)" }, {
      clipPath: "inset(0% 0% 0% 0% round 22px)", duration: 1.2, ease: "expo.out", clearProps: "clipPath",
      scrollTrigger: { trigger: img, start: "top 85%", once: true },
    });
    gsap.fromTo(q(".about-img img"), { yPercent: -4, scale: 1.12 }, {
      yPercent: 4, scale: 1.02, ease: "none", scrollTrigger: { trigger: img, start: "top bottom", end: "bottom top", scrub: true },
    });
    revealUp(q("figcaption"), { y: 8, delay: 0.4 });
  });
  return (
    <section className="section section-soft about" id="about" aria-labelledby="kp-about-h" ref={ref}>
      <div className="container split split--center">
        <div className="body">
          <span className="eyebrow">About us</span>
          <h2 className="h2" id="kp-about-h">About PIRNAV</h2>
          <div className="body-text">
            <p>PIRNAV Software Solutions Pvt. Ltd. is a software company in Bengaluru. We design, build and run software for businesses and institutions, and we own and operate the institute management platform on this page.</p>
            <p>Institutes that use the platform keep their own students, records and bank accounts. We earn from the subscription, never from your students&apos; fees.</p>
          </div>
          <a href="#contact" className="btn btn-primary btn-gap"><span>Contact us</span><ArrowRight className="arrow" /></a>
        </div>
        <figure>
          <div className="about-img">
            <img src="/platform/pirnav-team.webp" width="765" height="1020" loading="lazy" alt="PIRNAV team members working together on laptops around a meeting-room table." />
          </div>
          <figcaption>Our team at work</figcaption>
        </figure>
      </div>
    </section>
  );
}

function Faq({ plans }) {
  const grace = plans.length ? [...new Set(plans.map((p) => p.graceDays))].length === 1
    ? `${plans[0].graceDays} days` : plans.map((p) => `${p.graceDays} days on ${p.name}`).join(", ") : "a grace period";
  const planList = plans.length
    ? `${plans.map((p) => `${p.name} (${money(p.monthlyPrice, p.currency)} a month)`).join(", ")}. Each can be paid monthly or yearly.`
    : "See the plans under Pricing.";
  const branchLimits = plans.length ? ` ${plans.map((p) => `${p.name}: ${limitText(p.maxBranches).toLowerCase()}`).join(", ")}.` : "";
  const items = [
    ["What is the institute management platform?", "PIRNAV's software for running a training institute: admissions, courses, batches, live classes, students, mentors, staff and fee collection, with a portal for students and mentors."],
    ["Who can use the platform?", "Coaching centres, training institutes, academies and technical institutions. Each institute has its own admin, staff, mentor and student accounts."],
    ["How can I register my institute?", "Fill in the registration form with your institute and contact details and choose a plan. Then pay the subscription, or start the free trial, and wait for approval."],
    ["Which subscription plans are available?", planList],
    ["Can I upgrade my subscription?", "Yes. Upgrade whenever you need more students or branches; the days you have left move to the new plan. A smaller plan starts at your next renewal."],
    ["Does every plan include an institute website?", "Not yet. Hosted institute websites are planned for every plan and will arrive in a later release."],
    ["Is my data kept apart from other institutes?", "Yes. Your students, staff, courses and payments are visible only to your own accounts."],
    ["Can I use my own domain?", "Not yet. Custom domains are planned for the higher plans."],
    ["How do student payments work?", "Students pay the UPI ID in your payment settings and enter the UTR. You match it with your bank statement, then verify or reject it. PIRNAV never holds your students' money."],
    ["How does subscription payment verification work?", "You pay PIRNAV by UPI at checkout. Our finance team checks the payment against our bank account before your institute is approved and your invoice is issued."],
    ["What happens when my subscription expires?", `Your institute keeps working for ${grace} after expiry. After that it turns read-only until you renew. Nothing is deleted.`],
    ["Can I manage multiple branches?", `Yes, up to your plan's branch limit.${branchLimits} Each branch keeps its own batches and staff.`],
    ["Can students enroll without creating an account first?", "Yes. A student applies for a course and pays without signing up. Their login is set up once you approve the enrollment."],
  ];
  const half = Math.ceil(items.length / 2);
  const [open, setOpen] = useState(-1);
  const ref = useRef(null);
  useSectionMotion(ref, ({ q }) => {
    revealHead(q(".section-head"));
    revealUp(q(".qa"), { trigger: q(".faq")[0], y: 14, stagger: 0.04, duration: 0.5 });
  });
  return (
    <section className="section" id="faq" aria-labelledby="kp-faq-h" ref={ref}>
      <div className="container">
        <SectionHead eyebrow="FAQ" id="kp-faq-h" title="Questions" lead="Common questions about the institute management platform." />
        <div className="faq">
          {[items.slice(0, half), items.slice(half)].map((col, c) => (
            <div className="faq-col" key={c}>
              {col.map(([question, answer], j) => {
                const i = c * half + j;
                const isOpen = open === i;
                return (
                  <div className={`qa${isOpen ? " open" : ""}`} key={question}>
                    <h3>
                      <button type="button" id={`kp-faq-q-${i}`} aria-expanded={isOpen} aria-controls={`kp-faq-a-${i}`} onClick={() => setOpen(isOpen ? -1 : i)}>
                        {question}<span className="pm" aria-hidden="true" />
                      </button>
                    </h3>
                    <div className="ans" id={`kp-faq-a-${i}`} role="region" aria-labelledby={`kp-faq-q-${i}`} inert={!isOpen || undefined}>
                      <div><p>{answer}</p></div>
                    </div>
                  </div>
                );
              })}
            </div>
          ))}
        </div>
      </div>
    </section>
  );
}

const EMPTY_ENQUIRY = { instituteName: "", name: "", email: "", mobile: "", message: "", website: "" };
const FIELD_HINTS = {
  name: "Please enter your name.",
  email: "Enter a valid email, like name@example.com.",
  mobile: "Enter a mobile number with at least 10 digits.",
  message: "Tell us a little about what you need.",
};
const fieldOk = (k, v) => {
  const t = v.trim();
  if (k === "email") return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(t);
  if (k === "mobile") return /^\+?[0-9 -]{10,15}$/.test(t) && t.replace(/\D/g, "").length >= 10;
  return t.length > 0;
};

function Contact({ email }) {
  const [form, setForm] = useState(EMPTY_ENQUIRY);
  const [status, setStatus] = useState({ sending: false, sent: false, error: "", fields: {} });
  const [touched, setTouched] = useState({});
  const set = (k) => (e) => setForm((f) => ({ ...f, [k]: e.target.value }));
  const required = Object.keys(FIELD_HINTS);
  const fieldError = (k) => status.fields[k] || (touched[k] && required.includes(k) && !fieldOk(k, form[k]) ? FIELD_HINTS[k] : "");
  const formRef = useRef(null);
  const againRef = useRef(null);

  const submit = async (e) => {
    e.preventDefault();
    setTouched(Object.fromEntries(required.map((k) => [k, true])));
    const bad = required.find((k) => !fieldOk(k, form[k]));
    if (bad) { formRef.current?.querySelector(`[name="${bad}"]`)?.focus(); return; }
    setStatus({ sending: true, sent: false, error: "", fields: {} });
    try {
      // "contact" enquiries reach Super Admin -> Leads; the organisation name is optional for them.
      await platformEnquiryApi.create({ ...form, kind: "contact" });
      setStatus({ sending: false, sent: true, error: "", fields: {} });
    } catch (err) {
      const d = operationsError(err, "Your message could not be sent.");
      setStatus({ sending: false, sent: false, error: d.message, fields: d.fieldErrors || {} });
    }
  };
  useEffect(() => { if (status.sent) againRef.current?.focus(); }, [status.sent]);

  const reset = () => { setForm(EMPTY_ENQUIRY); setTouched({}); setStatus({ sending: false, sent: false, error: "", fields: {} }); };

  const field = (k, label, props = {}) => {
    const err = fieldError(k);
    const valid = touched[k] && !err && required.includes(k);
    const common = {
      id: `kp-f-${k}`, name: k, className: "input", value: form[k], onChange: set(k), onBlur: () => form[k] && setTouched((t) => ({ ...t, [k]: true })),
      "aria-invalid": Boolean(err), "aria-describedby": err ? `kp-e-${k}` : undefined, required: !props.optional, autoComplete: props.autoComplete, maxLength: props.maxLength,
    };
    return (
      <div className={`field${props.wide ? " full" : ""}${err ? " invalid" : ""}${valid ? " valid" : ""}`}>
        <label htmlFor={`kp-f-${k}`}>{label} {props.optional ? <span className="opt">(optional)</span> : <span className="req" aria-hidden="true">*</span>}</label>
        {props.textarea
          ? <textarea {...common} rows={5} maxLength={1500} placeholder={props.placeholder} />
          : <input {...common} type={props.type || "text"} inputMode={props.inputMode} />}
        {err ? <span className="err" id={`kp-e-${k}`}>{err}</span> : null}
      </div>
    );
  };

  const ref = useRef(null);
  useSectionMotion(ref, ({ q }) => {
    const info = q(".contact-info")[0];
    revealUp(q(".contact-info .eyebrow"), { trigger: info, y: 12, duration: MOTION.fast });
    maskLines(q(".contact-info h2"), { trigger: info });
    revealUp(q(".contact-info .lead"), { trigger: info, y: 16, delay: 0.25 });
    revealUp(q(".info-row"), { trigger: q(".info")[0], y: 16, stagger: 0.1, delay: 0.3 });
    const card = q(".form-card")[0];
    revealUp(card, { y: 40, scale: 0.98 });
    revealUp(q(".form-grid > .field, .form-foot"), { trigger: card, y: 14, stagger: 0.07, delay: 0.25 });
  });

  return (
    <section className="section section-soft" id="contact" aria-labelledby="kp-contact-h" ref={ref}>
      <div className="container contact-grid">
        <div className="contact-info">
          <span className="eyebrow">Contact</span>
          <h2 className="h2" id="kp-contact-h">Get in touch</h2>
          <p className="lead">Tell us about your project, or ask for a walkthrough of the institute management platform. We&apos;ll get back to you on the email or number you give us.</p>
          <div className="info">
            <div className="info-row"><div className="icon-tile" aria-hidden="true"><Building2 /></div><div><b>PIRNAV Software Solutions Pvt. Ltd.</b><span>Software design, development and support</span></div></div>
            <div className="info-row"><div className="icon-tile" aria-hidden="true"><MapPin /></div><div><b>Location</b><span>Bengaluru, Karnataka, India</span></div></div>
            {email ? <div className="info-row"><div className="icon-tile" aria-hidden="true"><Mail /></div><div><b>Email</b><span><a href={`mailto:${email}`}>{email}</a></span></div></div> : null}
          </div>
        </div>
        <div className="form-card">
          <form ref={formRef} onSubmit={submit} noValidate inert={status.sent || undefined}>
            <div className="form-grid">
              {field("name", "Your name", { autoComplete: "name", maxLength: 100 })}
              {field("instituteName", "Organisation", { autoComplete: "organization", maxLength: 150, optional: true })}
              {field("email", "Email", { type: "email", autoComplete: "email", maxLength: 254, inputMode: "email" })}
              {field("mobile", "Mobile number", { type: "tel", inputMode: "tel", autoComplete: "tel-national", maxLength: 15 })}
              {field("message", "How can we help?", { textarea: true, wide: true, placeholder: "A few lines about your project or question…" })}
            </div>
            {/* Spam trap: hidden from people and screen readers. */}
            <input className="trap" type="text" name="website" tabIndex={-1} autoComplete="off" aria-hidden="true" value={form.website} onChange={set("website")} />
            {status.error ? <p className="form-error" role="alert">{status.error}</p> : null}
            <div className="form-foot">
              <button type="submit" className={`btn btn-primary${status.sending ? " loading" : ""}`} disabled={status.sending} aria-busy={status.sending || undefined}>
                <span className="lbl">Send message</span><ArrowRight className="arrow" /><span className="spinner" aria-hidden="true" />
                {status.sending ? <span className="sr-only">Sending…</span> : null}
              </button>
              <small>Your details go only to the PIRNAV team.</small>
            </div>
          </form>
          <div className={`success${status.sent ? " show" : ""}`} role="status" aria-hidden={!status.sent}>
            {status.sent ? (
              <>
                <div className="ok-ring"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M5 12.5l4.5 4.5L19 7.5" /></svg></div>
                <h3>Thank you, {form.name.trim().split(" ")[0]}.</h3>
                <p>Your message is with the PIRNAV team. We&apos;ll reply to {form.email} or call {form.mobile}, and use your details only for this enquiry.</p>
                <button type="button" ref={againRef} className="btn btn-outline btn-sm" onClick={reset}>Send another message</button>
              </>
            ) : null}
          </div>
        </div>
      </div>
    </section>
  );
}

function BackToTop() {
  const [show, setShow] = useState(false);
  useEffect(() => {
    const onScroll = () => setShow(window.scrollY > 900);
    onScroll();
    window.addEventListener("scroll", onScroll, { passive: true });
    return () => window.removeEventListener("scroll", onScroll);
  }, []);
  return (
    <button type="button" className={`to-top${show ? " show" : ""}`} aria-label="Back to top" tabIndex={show ? 0 : -1} onClick={scrollToTop}>
      <ArrowUp aria-hidden="true" />
    </button>
  );
}

/** Cards light up under the pointer: one listener for the whole page sets the spotlight's position. */
const spotlight = (e) => {
  const card = e.target.closest?.(".card");
  if (!card) return;
  const r = card.getBoundingClientRect();
  card.style.setProperty("--mx", `${e.clientX - r.left}px`);
  card.style.setProperty("--my", `${e.clientY - r.top}px`);
};

export default function PlatformLanding() {
  const { plans, error, loading } = usePlans();
  const email = useSupportEmail();
  const { hash } = useLocation();
  const progressRef = useRef(null);
  usePageScroll(progressRef);

  // Plans arriving change the page height: re-measure every scroll trigger below them.
  useEffect(() => {
    if (loading) return undefined;
    const id = requestAnimationFrame(() => ScrollTrigger.refresh());
    return () => cancelAnimationFrame(id);
  }, [loading, plans.length]);

  // Opened from another page as /platform#pricing: scroll there once the plans have rendered.
  useEffect(() => {
    if (!hash || loading) return;
    document.getElementById(decodeURIComponent(hash.slice(1)))?.scrollIntoView();
  }, [hash, loading]);

  useEffect(() => {
    const previous = document.title;
    document.title = "PIRNAV Software Solutions · SaaS, custom software, web and mobile apps";
    return () => { document.title = previous; };
  }, []);

  const trialDays = plans.length ? Math.max(...plans.map((p) => p.trialDays || 0)) : 0;
  return (
    <div className="kp kpl">
      <a className="skip" href="#main">Skip to content</a>
      <div className="progress" ref={progressRef} aria-hidden="true" />
      <PlatformHeader onPlatform />
      <main id="main" onPointerMove={spotlight}>
        <Hero trialDays={trialDays} />
        <Services />
        <Products />
        <Solutions />
        <Fees />
        <Plans plans={plans} error={error} loading={loading} />
        <Steps trialDays={trialDays} />
        <Pricing plans={plans} />
        <WhyPirnav />
        <About />
        <Faq plans={plans} />
        <Contact email={email} />
      </main>
      <PlatformFooter email={email} onPlatform />
      <BackToTop />
    </div>
  );
}
