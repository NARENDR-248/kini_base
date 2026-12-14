import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { Provider } from "react-redux";
import { configureStore } from "@reduxjs/toolkit";
import { toast } from "sonner";
import careerProfileReducer from "../../src/features/career-intelligence/store/careerProfileSlice";
import CareerLayout from "../../src/features/career-intelligence/components/CareerLayout";
import CareerIntelligenceHome from "../../src/features/career-intelligence/pages/CareerIntelligenceHome";
import CareerProfileForm from "../../src/features/career-intelligence/pages/CareerProfileForm";
import CareerSkills from "../../src/features/career-intelligence/pages/CareerSkills";
import CareerPreferences from "../../src/features/career-intelligence/pages/CareerPreferences";
import CareerCompletion from "../../src/features/career-intelligence/pages/CareerCompletion";
import { careerProfileService } from "../../src/shared/services/careerProfileService";
import { toInput, validateProfile, emptyProfile } from "../../src/features/career-intelligence/utils/careerProfile";

vi.mock("../../src/shared/services/careerProfileService", () => ({
  careerProfileService: { get: vi.fn(), create: vi.fn(), update: vi.fn(), completion: vi.fn() },
}));
vi.mock("sonner", () => ({ toast: { success: vi.fn(), error: vi.fn() } }));

// The real completion shape from GET /api/career/profile/completion.
const completion = (percent, { hasProfile = true, nextSteps = ["Set a target job role"], sections } = {}) => ({
  hasProfile, percent, earned: percent, max: 100, nextSteps, updatedAt: hasProfile ? "2026-12-05T10:00:00Z" : null,
  sections: sections ?? [
    { key: "education", title: "Education", earned: 0, max: 20, percent: 0, items: [{ key: "education", label: "Add your highest education", points: 5, done: false }] },
    { key: "skills", title: "Skills", earned: 0, max: 25, percent: 0, items: [{ key: "technicalSkills", label: "Add at least 3 technical skills", points: 10, done: false }] },
    { key: "preferences", title: "Career preferences", earned: 0, max: 30, percent: 0, items: [{ key: "targetRole", label: "Set a target job role", points: 10, done: false }] },
  ],
});

const PROFILE = {
  id: 7, education: "Bachelor's degree", qualification: "B.Tech", college: "JNTU", graduationYear: 2025, experienceYears: 0, currentRole: null,
  technicalSkills: ["SQL", "REST APIs", "OOP"], programmingLanguages: ["C#"], frameworks: ["React"], tools: ["Git"],
  projects: [], certifications: [],
  goals: [{ id: 11, targetRole: "Full Stack Developer", timeframe: "0-6 months", notes: null, isPrimary: true }],
  preferredTechnologies: [".NET"], preferredLocations: ["Hyderabad"], workMode: "Hybrid",
  expectedSalaryMin: 400000, expectedSalaryMax: 600000, salaryCurrency: "INR", careerInterests: [],
  createdAt: "2026-12-05T10:00:00Z", updatedAt: "2026-12-05T10:00:00Z",
};

const renderAt = (path) => {
  const store = configureStore({ reducer: { careerProfile: careerProfileReducer } });
  render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route path="/student/career-intelligence" element={<CareerLayout />}>
            <Route index element={<CareerIntelligenceHome />} />
            <Route path="profile" element={<CareerProfileForm />} />
            <Route path="skills" element={<CareerSkills />} />
            <Route path="preferences" element={<CareerPreferences />} />
            <Route path="completion" element={<CareerCompletion />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
  return store;
};

beforeEach(() => vi.clearAllMocks());
afterEach(cleanup);

it("a student without a profile sees 0% and the call to build one, and nothing is created by visiting", async () => {
  careerProfileService.get.mockResolvedValue(null);
  careerProfileService.completion.mockResolvedValue(completion(0, { hasProfile: false }));
  renderAt("/student/career-intelligence");

  expect(await screen.findByRole("link", { name: /Build your career profile/ })).toHaveAttribute("href", "/student/career-intelligence/profile");
  expect(screen.getByRole("img", { name: "Profile 0% complete" })).toBeInTheDocument();
  expect(screen.getByText("No career goals yet")).toBeInTheDocument();
  expect(screen.getByText("Next: Set a target job role")).toBeInTheDocument();
  expect(careerProfileService.create).not.toHaveBeenCalled();
  expect(careerProfileService.update).not.toHaveBeenCalled();
});

it("shows a loading state, then an error with a working retry when the profile can't be loaded", async () => {
  careerProfileService.get.mockRejectedValueOnce({ isAxiosError: true, response: { status: 500, data: { message: "Server exploded" } } });
  careerProfileService.completion.mockResolvedValue(completion(0, { hasProfile: false }));
  renderAt("/student/career-intelligence");
  expect(screen.getByText("Loading your career profile…")).toBeInTheDocument();

  const alert = await screen.findByRole("alert");
  expect(within(alert).getByText("We couldn't load your career profile")).toBeInTheDocument();

  careerProfileService.get.mockResolvedValueOnce(PROFILE);
  careerProfileService.completion.mockResolvedValue(completion(85));
  fireEvent.click(within(alert).getByRole("button", { name: "Try again" }));
  expect(await screen.findByText("Full Stack Developer")).toBeInTheDocument();
});

it("skills: suggestions and typed tags are added once each, and the first save creates the profile", async () => {
  careerProfileService.get.mockResolvedValue(null);
  careerProfileService.completion.mockResolvedValueOnce(completion(0, { hasProfile: false })).mockResolvedValueOnce(completion(10));
  careerProfileService.create.mockImplementation(async (body) => ({ ...PROFILE, ...body, id: 9, goals: [] }));
  renderAt("/student/career-intelligence/skills");

  await screen.findByLabelText("Technical skills");
  fireEvent.click(within(screen.getByRole("group", { name: "Suggestions for Technical skills" })).getByRole("button", { name: "SQL" }));
  const input = screen.getByLabelText("Technical skills");
  fireEvent.change(input, { target: { value: "  Event   Sourcing " } });
  fireEvent.keyDown(input, { key: "Enter" });
  fireEvent.change(input, { target: { value: "event sourcing" } });
  fireEvent.keyDown(input, { key: "Enter" });   // duplicate, ignored
  expect(screen.getByRole("button", { name: "Remove Event Sourcing" })).toBeInTheDocument();
  expect(screen.getAllByRole("button", { name: /^Remove / })).toHaveLength(2);

  fireEvent.click(screen.getByRole("button", { name: "Create profile" }));
  await waitFor(() => expect(careerProfileService.create).toHaveBeenCalledOnce());
  const body = careerProfileService.create.mock.calls[0][0];
  expect(body.technicalSkills).toEqual(["SQL", "Event Sourcing"]);
  expect(body).not.toHaveProperty("studentId");
  expect(body).not.toHaveProperty("organizationId");
  expect(careerProfileService.update).not.toHaveBeenCalled();
  await waitFor(() => expect(toast.success).toHaveBeenCalledWith("Career profile created."));
  // The tab badge shows the server's new completion.
  expect(await screen.findByText("10%")).toBeInTheDocument();
});

it("profile form: invalid values are flagged before any request is sent", async () => {
  careerProfileService.get.mockResolvedValue(PROFILE);
  careerProfileService.completion.mockResolvedValue(completion(80));
  renderAt("/student/career-intelligence/profile");

  const year = await screen.findByLabelText("Graduation year");
  fireEvent.change(year, { target: { value: "1900" } });
  fireEvent.click(screen.getByRole("button", { name: /Add project/ }));
  fireEvent.click(screen.getByRole("button", { name: "Save changes" }));

  expect(await screen.findByText(/Enter a graduation year between 1950/)).toBeInTheDocument();
  expect(screen.getByText("Enter the project title.")).toBeInTheDocument();
  expect(screen.getByLabelText(/Project title/)).toHaveAttribute("aria-invalid", "true");
  expect(toast.error).toHaveBeenCalledWith("Please correct the highlighted fields.");
  expect(careerProfileService.update).not.toHaveBeenCalled();

  // Fixing the fields clears the errors as the student types.
  fireEvent.change(year, { target: { value: "2025" } });
  fireEvent.change(screen.getByLabelText(/Project title/), { target: { value: "Kini LMS" } });
  expect(screen.queryByText("Enter the project title.")).not.toBeInTheDocument();
});

it("preferences: an existing profile is updated with PUT, other sections are sent back unchanged", async () => {
  careerProfileService.get.mockResolvedValue(PROFILE);
  careerProfileService.completion.mockResolvedValue(completion(90));
  careerProfileService.update.mockImplementation(async (body) => ({ ...PROFILE, ...body, goals: body.goals.map((g, i) => ({ ...g, id: g.id ?? 50 + i })) }));
  renderAt("/student/career-intelligence/preferences");

  await screen.findByDisplayValue("Full Stack Developer");
  fireEvent.click(screen.getByRole("button", { name: /Add goal/ }));
  const roles = screen.getAllByLabelText(/Target job role/);
  fireEvent.change(roles[1], { target: { value: "Cloud Engineer" } });
  fireEvent.click(screen.getAllByRole("button", { name: /Make primary/ })[0]);
  fireEvent.click(screen.getByRole("radio", { name: /Remote/ }));
  fireEvent.click(screen.getByRole("button", { name: "Save changes" }));

  await waitFor(() => expect(careerProfileService.update).toHaveBeenCalledOnce());
  const body = careerProfileService.update.mock.calls[0][0];
  expect(body.goals).toEqual([
    { id: 11, targetRole: "Full Stack Developer", timeframe: "0-6 months", notes: null, isPrimary: false },
    { id: null, targetRole: "Cloud Engineer", timeframe: null, notes: null, isPrimary: true },
  ]);
  expect(body.workMode).toBe("Remote");
  expect(body.technicalSkills).toEqual(PROFILE.technicalSkills);
  expect(body.college).toBe("JNTU");
  expect(careerProfileService.create).not.toHaveBeenCalled();
  await waitFor(() => expect(toast.success).toHaveBeenCalledWith("Career profile saved."));
});

it("shows the server's field errors and message, never a success, when a save is refused", async () => {
  careerProfileService.get.mockResolvedValue(PROFILE);
  careerProfileService.completion.mockResolvedValue(completion(90));
  careerProfileService.update.mockRejectedValue({
    isAxiosError: true,
    response: { status: 400, data: { success: false, code: "VALIDATION_FAILED", message: "Please correct the highlighted fields.", errors: { expectedSalaryMax: "Enter a valid maximum salary." } } },
  });
  renderAt("/student/career-intelligence/preferences");

  const max = await screen.findByLabelText("Maximum");
  fireEvent.change(max, { target: { value: "700000" } });
  fireEvent.click(screen.getByRole("button", { name: "Save changes" }));

  expect(await screen.findByText("Enter a valid maximum salary.")).toBeInTheDocument();
  expect(toast.error).toHaveBeenCalled();
  expect(toast.success).not.toHaveBeenCalled();
  expect(screen.getByText("You have unsaved changes.")).toBeInTheDocument();
});

it("completion dashboard lists every section and the next steps from the server", async () => {
  careerProfileService.get.mockResolvedValue(PROFILE);
  careerProfileService.completion.mockResolvedValue(completion(45, { nextSteps: ["Set a target job role", "Add your highest education", "Add at least 3 technical skills"] }));
  renderAt("/student/career-intelligence/completion");

  expect(await screen.findByRole("heading", { name: "Good start, keep going" })).toBeInTheDocument();
  expect(screen.getByRole("img", { name: "Profile 45% complete" })).toBeInTheDocument();
  for (const title of ["Education", "Skills", "Career preferences"]) expect(screen.getByRole("heading", { name: title })).toBeInTheDocument();
  const steps = screen.getAllByRole("link", { name: /\+\d+%/ });
  expect(steps[0]).toHaveTextContent("Set a target job role");
  expect(steps[0]).toHaveAttribute("href", "/student/career-intelligence/preferences");
});

it("validation helpers mirror the server rules", () => {
  const d = { ...emptyProfile(), expectedSalaryMin: "9", expectedSalaryMax: "1", goals: [{ targetRole: "A", isPrimary: true }, { targetRole: "a", isPrimary: false }], certifications: [{ name: "", year: "1970", credentialUrl: "ftp://x" }] };
  const errors = validateProfile(d, new Date("2026-12-05"));
  expect(errors).toMatchObject({
    expectedSalaryMax: expect.any(String), goals: expect.stringContaining("more than once"),
    "certifications[0].name": expect.any(String), "certifications[0].year": expect.any(String), "certifications[0].credentialUrl": expect.any(String),
  });
  expect(toInput({ ...emptyProfile(), education: "  ", graduationYear: "2025", salaryCurrency: "" })).toMatchObject({ education: null, graduationYear: 2025, salaryCurrency: "INR" });
});
