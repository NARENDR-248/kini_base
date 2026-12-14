import { Suspense, useEffect, useMemo, useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import { ROUTES } from "@shared/constants/routeConstants";
import { instituteSiteApi } from "@shared/services/instituteSiteApi";
import { writeEnrollmentDraft } from "@features/enrollment/utils/enrollmentDraft";
import { WEBSITE_TEMPLATES } from "../templates";
import { toTemplateSite, useSiteHead } from "../siteData";
import ThemedSite from "../theme/ThemedSite";

function Message({ title, text }) {
  return (
    <main className="grid min-h-screen place-items-center bg-slate-50 p-6 text-center">
      <div className="max-w-md">
        <h1 className="text-2xl font-bold text-slate-900">{title}</h1>
        <p className="mt-2 text-slate-600">{text}</p>
        <p className="mt-6 text-xs text-slate-400">Website by <Link to={ROUTES.PLATFORM} className="hover:underline">Kini EduHub</Link></p>
      </div>
    </main>
  );
}

/**
 * /institute/:slug, an institute's public website. The institute is chosen by the server from the address;
 * "Enroll now" uses the existing guest enrollment (/enrollment), exactly like KINI's own site.
 */
export default function InstituteSitePage() {
  const { slug } = useParams();
  const navigate = useNavigate();
  const [state, setState] = useState({ slug: null, result: null, error: null });

  useEffect(() => {
    let alive = true;
    instituteSiteApi.get(slug).then(
      (result) => {
        if (!alive) return;
        if (result?.status === "redirect" && result.redirectTo) {
          navigate(`/institute/${encodeURIComponent(result.redirectTo)}${window.location.hash}`, { replace: true });
          return;
        }
        setState({ slug, result, error: null });
      },
      (error) => alive && setState({ slug, result: null, error: error?.response?.status === 404 ? "not-found" : "failed" }));
    return () => { alive = false; };
  }, [slug, navigate]);

  const current = state.slug === slug ? state : { result: null, error: null };
  const site = useMemo(() => (current.result?.status === "online" ? toTemplateSite(current.result.site) : null), [current.result]);

  useSiteHead(site);

  const links = useMemo(() => site && {
    enroll: (course) => `${ROUTES.PUBLIC.ENROLLMENT}?courseId=${encodeURIComponent(course.id)}`,
    // Same hand-off as KINI's own course cards: the draft names the course and its institute.
    onEnroll: (course) => {
      writeEnrollmentDraft({
        course: { id: course.id, courseId: course.id, title: course.title, price: Number(course.fee), duration: course.duration || "",
          level: course.level || "", organizationId: site.institute.organizationId, organizationName: site.institute.name },
        organizationId: site.institute.organizationId,
        step: "institute-site",
      });
      navigate(`${ROUTES.PUBLIC.ENROLLMENT}?courseId=${encodeURIComponent(course.id)}`);
    },
    // Contact Us form: the server finds the institute from this address.
    enquire: (payload) => instituteSiteApi.enquire(slug, payload),
  }, [site, navigate, slug]);

  if (current.error === "not-found") return <Message title="Website not found" text="There's no institute website at this address. Check the link, or contact the institute." />;
  if (current.error) return <Message title="This page couldn't load" text="Please check your connection and try again." />;
  if (current.result?.status === "unavailable") return <Message title={current.result.name} text={current.result.message} />;
  if (!site) return <p className="grid min-h-screen place-items-center text-slate-500">Loading…</p>;

  const entry = WEBSITE_TEMPLATES[current.result.site.template] ?? WEBSITE_TEMPLATES["modern-academy"];
  const { Component } = entry;
  return (
    <Suspense fallback={<p className="grid min-h-screen place-items-center text-slate-500">Loading…</p>}>
      <ThemedSite theme={current.result.site.theme}><Component site={site} links={links} /></ThemedSite>
    </Suspense>
  );
}
