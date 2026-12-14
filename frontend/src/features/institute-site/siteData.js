import { useEffect } from "react";
import { resolvePhotoUrl } from "@shared/services/profilePhotoService";

/** How applying works on every Kini EduHub institute site (true for all institutes, so not institute data). */
export const ADMISSIONS = [
  { title: "Choose a course", text: "Pick the course you want and apply online." },
  { title: "Apply and pay", text: "Pay the fee by UPI to the institute. No account is needed to apply." },
  { title: "Get confirmed", text: "The institute verifies your payment, places you in a batch and sends your student login." },
];

const MODES = { Online: "Online", Offline: "Classroom", Hybrid: "Classroom + online" };

const firstSentence = (text) => {
  const t = (text || "").trim();
  const m = /^(.{20,140}?[.!?])(\s|$)/.exec(t);
  return m ? m[1] : t.length <= 140 ? t : "";
};

/**
 * The API's institute site (live, or the admin's draft preview) in the shape every template takes,
 * the same shape as the sample content. What the institute wrote (6C) wins over its profile text.
 */
export const toTemplateSite = (s) => ({
  sample: false,
  // Uploaded images are /uploads/... paths on the API; resolvePhotoUrl makes them loadable from any frontend origin.
  banner: s.bannerUrl ? { src: resolvePhotoUrl(s.bannerUrl), width: 1600, height: 900, alt: `${s.name}` } : null,
  institute: {
    name: s.name,
    shortName: s.name,
    tagline: s.tagline || firstSentence(s.description) || `Courses and batches at ${s.name}`,
    // Only what the institute wrote itself; templates with their own default heading use this.
    ownTagline: s.tagline || null,
    about: s.about || s.description || null,
    city: s.city || null,
    address: s.address || null,
    phone: s.phone || null,
    email: s.email || null,
    founded: null,
    logoUrl: s.logoUrl ? resolvePhotoUrl(s.logoUrl) : null,
    organizationId: s.organizationId,
  },
  seo: { title: s.seoTitle || s.name, description: s.seoDescription || s.tagline || firstSentence(s.description) || "" },
  highlights: [],
  courses: s.courses.map((c) => ({ id: c.id, title: c.title, category: null, level: c.level || null, duration: c.duration || null, mode: null, fee: c.fee,
    description: c.description || null, posterUrl: c.posterUrl ? resolvePhotoUrl(c.posterUrl) : null })),
  batches: s.batches.map((b) => ({ id: b.id, courseId: b.courseId, course: b.course, start: b.start, timing: b.name, mode: MODES[b.mode] || b.mode, seatsLeft: b.seatsLeft })),
  // Only mentors the institute chose to show (name, title, bio; never contact details) and published testimonials.
  mentors: (s.mentors || []).map((m) => ({ name: m.name, role: m.title || null, experience: m.bio || null })),
  testimonials: (s.testimonials || []).map((t) => ({ name: t.name, detail: t.detail || null, quote: t.quote })),
  admissions: s.showHowToJoin === false ? [] : ADMISSIONS,
  // "Get in Touch" and "Contact Us": null unless the institute turned them on (and, for visitors, published).
  getInTouch: s.getInTouch ?? null,
  contact: s.contact ?? null,
});

/** Page title and meta description for an institute site; restored when the page closes. */
export function useSiteHead(site) {
  useEffect(() => {
    if (!site) return undefined;
    const previousTitle = document.title;
    let meta = document.querySelector('meta[name="description"]');
    const created = !meta;
    if (!meta) {
      meta = document.createElement("meta");
      meta.setAttribute("name", "description");
      document.head.appendChild(meta);
    }
    const previousDescription = meta.getAttribute("content");
    document.title = site.seo.title;
    meta.setAttribute("content", site.seo.description);
    return () => {
      document.title = previousTitle;
      if (created) meta.remove();
      else meta.setAttribute("content", previousDescription ?? "");
    };
  }, [site]);
}
