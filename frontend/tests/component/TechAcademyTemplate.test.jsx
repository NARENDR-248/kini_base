import { afterEach, expect, it } from "vitest";
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import TechAcademy from "../../src/features/institute-site/templates/TechAcademy";
import { SAMPLE_SITE } from "../../src/features/institute-site/sampleSite";

afterEach(cleanup);

// Batches far in the future, so they always count as upcoming.
const site = {
  ...SAMPLE_SITE,
  batches: SAMPLE_SITE.batches.map((b, i) => ({ ...b, start: `2099-0${i + 1}-10` })),
};
const links = { enroll: (course) => `/enroll/${course.id}` };

it("shows the institute's real courses with fees and apply links", () => {
  render(<TechAcademy site={site} links={links} />);
  const courses = document.getElementById("courses");
  expect(within(courses).getAllByRole("article")).toHaveLength(Math.min(site.courses.length, 6));
  expect(within(courses).getByRole("heading", { name: "AWS & DevOps" })).toBeTruthy();
  expect(within(courses).getAllByRole("link", { name: /Apply Now/ })[1].getAttribute("href")).toBe("/enroll/2");
});

it("lists upcoming batches only, each linked to its course", () => {
  const withPast = { ...site, batches: [...site.batches, { id: 99, course: "React Mastery", start: "2000-01-01", timing: "Old", mode: "Online", seatsLeft: 3 }] };
  render(<TechAcademy site={withPast} links={links} />);
  const batches = document.getElementById("batches");
  expect(within(batches).getAllByRole("listitem")).toHaveLength(Math.min(site.batches.length, 6));
  expect(within(batches).queryByText(/Old/)).toBeNull();
  expect(within(batches).getAllByRole("link", { name: /Apply/ })[0].getAttribute("href")).toBe("/enroll/1");
});

it("shows only real counts and fees (no invented ratings, clients or projects)", () => {
  render(<TechAcademy site={site} links={links} />);
  const band = screen.getByRole("region", { name: "At a glance" });
  expect(within(band).getByText(String(site.courses.length))).toBeTruthy();
  expect(within(band).getByText(String(site.batches.length))).toBeTruthy();
  const fees = document.getElementById("fees");
  expect(within(fees).getAllByRole("article")).toHaveLength(Math.min(site.courses.length, 3));
  const page = [...document.body.querySelectorAll("*:not(style)")].filter((e) => e.children.length === 0).map((e) => e.textContent).join(" ");
  expect(page).not.toMatch(/satisfied clients|projects completed|rating|award winning|brands trust/i);
});

it("leaves out sections whose data doesn't exist", () => {
  const bare = { ...site, batches: [], mentors: [], testimonials: [], admissions: [], institute: { ...site.institute, phone: null, email: null, address: null } };
  render(<TechAcademy site={bare} links={links} />);
  expect(document.getElementById("batches")).toBeNull();
  expect(document.getElementById("mentors")).toBeNull();
  expect(document.getElementById("process")).toBeNull();
  expect(document.getElementById("testimonials")).toBeNull();
  expect(screen.queryByText("Call anytime")).toBeNull();
});

it("pages through real testimonials two at a time", () => {
  const quotes = ["One.", "Two.", "Three."].map((quote, i) => ({ name: `Student ${i + 1}`, detail: null, quote }));
  render(<TechAcademy site={{ ...site, testimonials: quotes }} links={links} />);
  expect(screen.getByText("One.")).toBeTruthy();
  expect(screen.getByText("Two.")).toBeTruthy();
  fireEvent.click(screen.getByRole("button", { name: "Next testimonials" }));
  expect(screen.getByText("Three.")).toBeTruthy();
  expect(screen.queryByText("One.")).toBeNull();
});
