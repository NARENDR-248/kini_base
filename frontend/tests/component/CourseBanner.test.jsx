import { afterEach, expect, it } from "vitest";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import CourseBanner from "../../src/pages/courses/CourseBanner";
import { bannerFit } from "../../src/pages/courses/coursePosterUtils";

afterEach(cleanup);

const banner = () => document.querySelector(".ocd-banner");
// jsdom does not decode images: give the <img> a size, then fire load.
const loadImage = (img, width, height) => {
  Object.defineProperty(img, "naturalWidth", { value: width, configurable: true });
  Object.defineProperty(img, "naturalHeight", { value: height, configurable: true });
  fireEvent.load(img);
};

it("shows the course's uploaded banner and fills the frame when it is landscape", () => {
  render(<CourseBanner url="/uploads/course-posters/5_abc.jpg" name="Cybersecurity" />);
  const img = screen.getByRole("img", { name: "Cybersecurity course banner" });
  expect(img.getAttribute("src")).toContain("/uploads/course-posters/5_abc.jpg");
  expect(banner().dataset.state).toBe("loading");

  loadImage(img, 738, 414);
  expect(banner().dataset.state).toBe("loaded");
  expect(banner().dataset.fit).toBe("cover");
  expect(img.className).toContain("ocd-banner__img--cover");
  expect(banner().querySelector(".ocd-banner__backdrop")).toBeNull();
});

it("shows square and portrait banners whole over a blurred copy instead of cropping them", () => {
  render(<CourseBanner url="/uploads/course-posters/10_sq.png" name="TypeScript" />);
  loadImage(screen.getByRole("img", { name: "TypeScript course banner" }), 447, 447);
  expect(banner().dataset.fit).toBe("contain");
  expect(banner().querySelector(".ocd-banner__backdrop")).not.toBeNull();
});

it("shows a placeholder when the course has no banner", () => {
  render(<CourseBanner url={null} name="React.js" />);
  expect(banner().dataset.state).toBe("placeholder");
  expect(screen.getByText("No course banner yet")).toBeTruthy();
  expect(screen.getByText("React.js")).toBeTruthy();
  expect(screen.queryByRole("img", { name: /course banner/ })).toBeNull();
});

it("falls back to the placeholder when the banner file cannot be loaded", () => {
  render(<CourseBanner url="/uploads/course-posters/missing.jpg" name="Python" />);
  fireEvent.error(screen.getByRole("img", { name: "Python course banner" }));
  expect(banner().dataset.state).toBe("placeholder");
  expect(screen.getByText("Banner could not be loaded")).toBeTruthy();
});

it("shows a replaced banner straight away, even after the old one failed", () => {
  const { rerender } = render(<CourseBanner url="/uploads/course-posters/5_old.jpg" name="Cybersecurity" />);
  fireEvent.error(screen.getByRole("img", { name: "Cybersecurity course banner" }));
  expect(screen.getByText("Banner could not be loaded")).toBeTruthy();

  rerender(<CourseBanner url="/uploads/course-posters/5_new.jpg" name="Cybersecurity" />);
  const img = screen.getByRole("img", { name: "Cybersecurity course banner" });
  expect(img.getAttribute("src")).toContain("5_new.jpg");
  loadImage(img, 1200, 600);
  expect(banner().dataset.state).toBe("loaded");
  expect(banner().dataset.fit).toBe("cover");
});

it("ignores banner URLs that are not http(s)", () => {
  render(<CourseBanner url="javascript:alert(1)" name="Course" />);
  expect(banner().dataset.state).toBe("placeholder");
});

it("picks cover or contain from the image's shape", () => {
  expect(bannerFit(1600, 900)).toBe("cover");   // 16:9
  expect(bannerFit(1200, 600)).toBe("cover");   // 2:1
  expect(bannerFit(500, 500)).toBe("contain");  // square
  expect(bannerFit(600, 900)).toBe("contain");  // portrait
  expect(bannerFit(3000, 600)).toBe("contain"); // very wide strip
  expect(bannerFit(0, 0)).toBe("contain");
});
