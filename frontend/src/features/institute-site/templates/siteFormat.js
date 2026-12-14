import { money } from "@shared/utils/billingFormat";

/** Formatting helpers and sample photos shared by the institute website templates. */

export const feeText = (fee, currency = "INR") => money(fee, currency);

/** Accepts "2026-12-07" or a full ISO date-time from the API; shows the calendar date only. */
export const toDate = (iso) => new Date(`${String(iso).slice(0, 10)}T00:00:00`);
export const dateText = (iso) => toDate(iso).toLocaleDateString("en-IN", { day: "numeric", month: "short", year: "numeric" });

/** "Hyderabad · Since 2016", skipping whatever the institute hasn't provided. */
export const placeLine = (org, since = "Since") => [org.city, org.founded && `${since} ${org.founded}`].filter(Boolean).join(" · ");

/** "24 weeks · Online", skipping missing parts. */
export const courseMeta = (c) => [c.duration, c.mode].filter(Boolean).join(" · ");

export const initials = (name = "") =>
  name.split(/\s+/).filter(Boolean).slice(0, 2).map((w) => w[0]).join("").toUpperCase();

export const SAMPLE_PHOTOS = {
  classroom: { src: "/platform/college-classroom.jpg", width: 1920, height: 901, alt: "Students at their desks in a college classroom with tall wooden windows.", credit: "Classroom by Billjones94, CC BY-SA 4.0" },
  readingHall: { src: "/website-templates/photos/library-reading-hall.jpg", width: 1920, height: 1280, alt: "Students working on laptops in a bright library reading hall.", credit: "Library reading hall by Deepak Singhanwal, CC BY-SA 4.0" },
  campus: { src: "/website-templates/photos/university-library.jpg", width: 1920, height: 1270, alt: "A university library building with terracotta and white walls.", credit: "University Library Building Pantnagar by Fromshahar, CC BY-SA 3.0" },
};
