import { afterEach, expect, it } from "vitest";
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import ModernAcademy from "../../src/features/institute-site/templates/ModernAcademy";
import { SAMPLE_SITE } from "../../src/features/institute-site/sampleSite";

afterEach(cleanup);

// Batches far in the future, so they always count as upcoming.
const site = {
  ...SAMPLE_SITE,
  batches: SAMPLE_SITE.batches.map((b, i) => ({ ...b, start: `2099-0${i + 1}-10` })),
};
const links = { enroll: (course) => `/enroll/${course.id}` };

it("shows the institute's real courses with fees and enroll links", () => {
  render(<ModernAcademy site={site} links={links} />);
  const courses = document.getElementById("courses");
  expect(within(courses).getAllByRole("article")).toHaveLength(site.courses.length);
  expect(within(courses).getByText("Full Stack .NET")).toBeTruthy();
  const enroll = within(courses).getAllByRole("link", { name: /Enroll Now/ });
  expect(enroll[0].getAttribute("href")).toBe("/enroll/1");
});

it("filters featured courses by career track tab", () => {
  render(<ModernAcademy site={site} links={links} />);
  const courses = document.getElementById("courses");
  fireEvent.click(within(courses).getByRole("button", { name: "Python Programming" }));
  const titles = within(courses).getAllByRole("article").map((a) => within(a).getByRole("heading").textContent);
  expect(titles).toEqual(["Python Full Stack"]);
  fireEvent.click(within(courses).getByRole("button", { name: "All Courses" }));
  expect(within(courses).getAllByRole("article")).toHaveLength(site.courses.length);
});

it("only shows numbers the site really has (no invented students, ratings or placement figures)", () => {
  render(<ModernAcademy site={site} links={links} />);
  const band = screen.getByRole("region", { name: "At a glance" });
  expect(within(band).getByText(String(site.courses.length))).toBeTruthy();
  expect(within(band).getByText(String(site.batches.length))).toBeTruthy();
  // Visible text only (the template's <style> keyframes contain numbers too).
  const page = [...document.body.querySelectorAll("*:not(style)")].filter((e) => e.children.length === 0).map((e) => e.textContent).join(" ");
  expect(page).not.toMatch(/5000\+|placement|students enrolled|rating|\b[3-5]\.\d\s*\(/i);
});

it("leaves out sections whose data doesn't exist", () => {
  const bare = { ...site, batches: [], mentors: [], testimonials: [], institute: { ...site.institute, email: null, phone: null } };
  render(<ModernAcademy site={bare} links={links} />);
  expect(document.getElementById("batches")).toBeNull();
  expect(screen.queryByText("Meet Our Mentors")).toBeNull();
  expect(screen.queryByText("What Our Students Say")).toBeNull();
  expect(screen.queryByText("Stay Updated")).toBeNull();
  expect(screen.queryByText(/Or call us/)).toBeNull();
});

it("shows real testimonials one at a time with previous and next controls", () => {
  const withQuotes = { ...site, testimonials: [{ name: "Asha Rao", detail: "Batch 2026", quote: "First quote." }, { name: "Vikram S", detail: null, quote: "Second quote." }] };
  render(<ModernAcademy site={withQuotes} links={links} />);
  expect(screen.getByText("First quote.")).toBeTruthy();
  fireEvent.click(screen.getByRole("button", { name: "Next testimonial" }));
  expect(screen.getByText("Second quote.")).toBeTruthy();
  expect(screen.queryByText("First quote.")).toBeNull();
});
