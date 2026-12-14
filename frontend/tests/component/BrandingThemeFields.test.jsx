import { useState } from "react";
import { afterEach, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";

// jsdom has no canvas: stand in for the pixel reading, keep the real colour maths.
const extract = vi.fn();
vi.mock("@shared/theme/platformTheme", async (importOriginal) => ({ ...(await importOriginal()), extractLogoColors: (...a) => extract(...a) }));

const { default: BrandingThemeFields } = await import("../../src/features/super-admin/components/BrandingThemeFields");

afterEach(() => { cleanup(); extract.mockReset(); });

const SAVED = { primaryColor: "#0B2A5B", secondaryColor: "#F97316", accentColor: null, backgroundColor: null, applyToSuperAdmin: false, footerText: "" };
const classes = { label: "", input: "" };

function Harness({ logoSrc = "", isNewLogo = false, initial = SAVED, canManage = true }) {
  const [form, setForm] = useState(initial);
  return (
    <>
      <BrandingThemeFields form={form} setForm={setForm} canManage={canManage} logoSrc={logoSrc} isNewLogo={isNewLogo} err={() => null} classes={classes} />
      <output data-testid="form">{JSON.stringify(form)}</output>
    </>
  );
}
const form = () => JSON.parse(screen.getByTestId("form").textContent);

it("suggests colours from a newly uploaded logo and applies them automatically", async () => {
  extract.mockResolvedValue([{ hex: "#111111", share: 0.5 }, { hex: "#D62828", share: 0.5 }]);
  render(<Harness logoSrc="blob:new-logo" isNewLogo />);
  await waitFor(() => expect(form().primaryColor).toBe("#D62828"));
  expect(form().secondaryColor).toBe("#111111");
  expect(form().applyToSuperAdmin).toBe(true);
  const found = screen.getByRole("region", { name: "Colours from the logo" });
  expect(within(found).getAllByText("#D62828").length).toBeGreaterThan(0);
  expect(screen.getByText("Using the suggested colours")).toBeTruthy();
});

it("shows the saved logo's palette without overwriting saved colours, until asked", async () => {
  extract.mockResolvedValue([{ hex: "#0F2D56", share: 0.6 }, { hex: "#1F96B5", share: 0.4 }]);
  render(<Harness logoSrc="http://api/api/v1/platform/logo?v=abc" />);
  await screen.findByRole("button", { name: /Use suggested colours/ });
  expect(extract.mock.calls[0][0]).toContain("palette=1"); // separate URL from the cached sidebar image
  expect(form().primaryColor).toBe("#0B2A5B");
  fireEvent.click(screen.getByRole("button", { name: /Use suggested colours/ }));
  expect(form().primaryColor).toBe("#1F96B5");
  expect(form().secondaryColor).toBe("#0F2D56");
});

it("lets the colours be overridden by hand and previews them", () => {
  render(<Harness initial={{ ...SAVED, applyToSuperAdmin: true }} />);
  fireEvent.change(screen.getAllByPlaceholderText("#000000")[0], { target: { value: "#FDE047" } });
  expect(form().primaryColor).toBe("#FDE047");
  const preview = screen.getByRole("figure", { name: "Theme preview" });
  expect(preview.style.getPropertyValue("--pb-primary")).toBe("#FDE047");
  expect(preview.style.getPropertyValue("--pb-on-primary")).toBe("#0F172A"); // dark text on yellow
});

it("explains a logo that can't be read and an invalid colour instead of breaking", async () => {
  extract.mockRejectedValue(new Error("tainted"));
  render(<Harness logoSrc="blob:broken" isNewLogo />);
  expect(await screen.findByText(/couldn't be read/)).toBeTruthy();
  fireEvent.change(screen.getAllByPlaceholderText("#000000")[1], { target: { value: "navy" } });
  expect(screen.getByText(/6-digit hex colour/)).toBeTruthy();
  expect(screen.getByText(/Enter valid primary and secondary colours/)).toBeTruthy();
});
