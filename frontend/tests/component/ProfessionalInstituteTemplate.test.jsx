import { afterEach, expect, it } from "vitest";
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import ProfessionalInstitute from "../../src/features/institute-site/templates/ProfessionalInstitute";
import { SAMPLE_SITE } from "../../src/features/institute-site/sampleSite";

afterEach(cleanup);

// Batches far in the future, so they always count as upcoming.
const site = {
  ...SAMPLE_SITE,
  batches: SAMPLE_SITE.batches.map((b, i) => ({ ...b, start: `2099-0${i + 1}-10` })),
};
const links = { enroll: (course) => `/enroll/${course.id}` };

it("shows the institute's real courses with fees and apply links", () => {
  render(<ProfessionalInstitute site={site} links={links} />);
  const courses = document.getElementById("courses");
  expect(within(courses).getAllByRole("article")).toHaveLength(site.courses.length);
  expect(within(courses).getByRole("heading", { name: "AWS & DevOps" })).toBeTruthy();
  expect(within(courses).getAllByRole("link", { name: /Apply/ })[1].getAttribute("href")).toBe("/enroll/2");
});

it("lists upcoming batches only, each linked to its course", () => {
  const withPast = { ...site, batches: [...site.batches, { id: 99, course: "React Mastery", start: "2000-01-01", timing: "Old", mode: "Online", seatsLeft: 3 }] };
  render(<ProfessionalInstitute site={withPast} links={links} />);
  const batches = document.getElementById("batches");
  expect(within(batches).getAllByRole("listitem")).toHaveLength(site.batches.length);
  expect(within(batches).queryByText("Old")).toBeNull();
  expect(within(batches).getAllByRole("link", { name: /Apply/ })[0].getAttribute("href")).toBe("/enroll/1");
});

it("shows the admission steps and no made-up numbers", () => {
  render(<ProfessionalInstitute site={site} links={links} />);
  expect(screen.getByText("How Admission Works")).toBeTruthy();
  for (const step of site.admissions) expect(screen.getByText(step.title)).toBeTruthy();
  const page = [...document.body.querySelectorAll("*:not(style)")].filter((e) => e.children.length === 0).map((e) => e.textContent).join(" ");
  expect(page).not.toMatch(/6,561|satisfied clients|brands trust|rating|projects completed/i);
});

it("searching filters the real courses and can be cleared", () => {
  render(<ProfessionalInstitute site={site} links={links} />);
  const search = screen.getAllByRole("search")[0];
  fireEvent.change(within(search).getByPlaceholderText("Search courses..."), { target: { value: "devops" } });
  fireEvent.submit(search);
  const courses = document.getElementById("courses");
  expect(within(courses).getAllByRole("article").map((a) => within(a).getByRole("heading").textContent)).toEqual(
    site.courses.filter((c) => /devops/i.test(c.title)).map((c) => c.title));
  fireEvent.click(within(courses).getByRole("button", { name: "Clear search" }));
  expect(within(courses).getAllByRole("article")).toHaveLength(site.courses.length);
});

it("leaves out sections whose data doesn't exist", () => {
  const bare = { ...site, batches: [], mentors: [], testimonials: [], admissions: [], institute: { ...site.institute, phone: null, email: null } };
  render(<ProfessionalInstitute site={bare} links={links} />);
  expect(document.getElementById("batches")).toBeNull();
  expect(document.getElementById("mentors")).toBeNull();
  expect(screen.queryByText("How Admission Works")).toBeNull();
  expect(screen.queryByText(/Call us anytime/)).toBeNull();
});

it("pages through real testimonials two at a time", () => {
  const quotes = ["One.", "Two.", "Three."].map((quote, i) => ({ name: `Student ${i + 1}`, detail: null, quote }));
  render(<ProfessionalInstitute site={{ ...site, testimonials: quotes }} links={links} />);
  expect(screen.getByText("One.")).toBeTruthy();
  expect(screen.getByText("Two.")).toBeTruthy();
  fireEvent.click(screen.getByRole("button", { name: "Next testimonials" }));
  expect(screen.getByText("Three.")).toBeTruthy();
  expect(screen.queryByText("One.")).toBeNull();
});
