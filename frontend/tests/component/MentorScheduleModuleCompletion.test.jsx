import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import MentorCalendar from "../../src/features/mentor/pages/MentorCalendar";
import { liveClassService } from "../../src/features/live-classes/services/liveClassService";
import { getMentorDashboardBatches, getMentorDashboardCourses } from "../../src/shared/services/mentorService";
import { moduleProgressApi } from "../../src/features/module-progress/services/moduleProgressApi";
import { toScheduleModuleOptions } from "../../src/features/module-progress/hooks/useScheduleModuleOptions";

vi.mock("../../src/features/live-classes/services/liveClassService", () => ({
  liveClassService: { dropdowns: vi.fn(), list: vi.fn(), create: vi.fn() },
}));
vi.mock("../../src/features/module-progress/services/moduleProgressApi", async (importOriginal) => ({
  ...(await importOriginal()),
  moduleProgressApi: { moduleOptions: vi.fn() },
}));
vi.mock("../../src/shared/services/mentorService", () => ({
  getMentorDashboardBatches: vi.fn(),
  getMentorDashboardClasses: vi.fn().mockResolvedValue([]),
  getMentorDashboardCourses: vi.fn(),
}));
vi.mock("../../src/shared/hooks/useAuth", () => ({
  useAuth: () => ({ user: { userId: 101, mentorId: 7, role: "Mentor", fullName: "Asha Rao" } }),
}));
vi.mock("../../src/pages/schedule/SchedulePage", () => ({
  default: ({ onScheduleClass }) => <button type="button" onClick={onScheduleClass}>Open scheduler</button>,
}));
vi.mock("../../src/features/mentor/pages/MentorLiveClasses", () => ({ default: () => null }));
vi.mock("../../src/features/mentor/pages/MentorRecordedSessions", () => ({ default: () => null }));

// What GET /live-classes/module-options returns. The server decides eligibility from the
// batch's approved syllabus version: Regular → modules not yet delivered; Revision → started
// or delivered modules. Batch 20 has delivered Module 1; batch 21 has delivered nothing;
// batch 22 has delivered everything.
const M1 = { moduleId: 1001, sequenceNumber: 1, moduleName: "React.js Fundamentals", status: "Completed", topics: [] };
const M2 = {
  moduleId: 1002, sequenceNumber: 2, moduleName: "Components, Props and State", status: "InProgress",
  topics: [
    { topicId: 2001, topicNumber: 1, topicName: "Props", isMandatory: true, isCovered: true },
    { topicId: 2002, topicNumber: 2, topicName: "State", isMandatory: true, isCovered: false },
    { topicId: 2003, topicNumber: 3, topicName: "Context", isMandatory: false, isCovered: false },
  ],
};
const M3 = { moduleId: 1003, sequenceNumber: 3, moduleName: "Hooks and Routing", status: "Pending", topics: [] };
const pending = (module) => ({ ...module, status: "Pending", topics: module.topics.map((topic) => ({ ...topic, isCovered: false })) });
const SERVER = {
  "20|Regular": { modules: [M2, M3], emptyReason: "" },
  "20|Revision": { modules: [M1, M2], emptyReason: "" },
  "21|Regular": { modules: [pending(M1), pending(M2), pending(M3)], emptyReason: "" },
  "21|Revision": { modules: [], emptyReason: "No module of this batch has been started yet, so there is nothing to revise." },
  "22|Regular": { modules: [], emptyReason: "Every module of this batch's syllabus has been delivered. Schedule a revision class instead." },
};

beforeEach(() => {
  vi.clearAllMocks();
  getMentorDashboardCourses.mockResolvedValue([{ courseId: 10, courseName: "React" }, { courseId: 11, courseName: "Node" }]);
  getMentorDashboardBatches.mockResolvedValue([
    { batchId: 20, batchName: "React Morning", courseId: 10, mentorId: 7 },
    { batchId: 21, batchName: "React Evening", courseId: 10, mentorId: 7 },
    { batchId: 22, batchName: "Node Weekend", courseId: 11, mentorId: 7 },
  ]);
  liveClassService.dropdowns.mockResolvedValue({ courses: [], batches: [], mentors: [], platforms: [], statuses: [] });
  liveClassService.list.mockResolvedValue([]);
  liveClassService.create.mockResolvedValue({ liveClassId: 900 });
  moduleProgressApi.moduleOptions.mockImplementation(async (batchId, classType) => SERVER[`${batchId}|${classType}`]);
});
afterEach(cleanup);

const field = (dialog, label) => within(dialog).getByLabelText(label);
const set = (dialog, label, value) => fireEvent.change(field(dialog, label), { target: { value } });
const optionsOf = (select) => Array.from(select.options).filter((option) => option.value).map((option) => option.value);

const open = async () => {
  render(<MemoryRouter><MentorCalendar /></MemoryRouter>);
  fireEvent.click(screen.getByRole("button", { name: "Open scheduler" }));
  const dialog = await screen.findByRole("dialog");
  await waitFor(() => expect(field(dialog, /^Course/)).not.toBeDisabled());
  return dialog;
};
const openWith = async (course, batch, classType) => {
  const dialog = await open();
  set(dialog, /^Course/, course);
  if (batch) set(dialog, /^Batch/, batch);
  if (classType) set(dialog, /^Class Type/, classType);
  if (batch) await waitFor(() => expect(field(dialog, /^Module/)).not.toHaveAttribute("aria-busy"));
  return dialog;
};
const fillRest = (dialog) => {
  set(dialog, /Class Title/, "Next session");
  set(dialog, /^Date/, "2026-12-08");
  set(dialog, /Start Time/, "10:00");
  set(dialog, /End Time/, "11:00");
  set(dialog, /Meeting Platform/, "Zoom");
  set(dialog, /Meeting URL/, "https://zoom.us/j/555");
};

describe("Regular classes", () => {
  it("offers only the modules the server lists for the batch and never a delivered one", async () => {
    const dialog = await openWith("10", "20");
    expect(field(dialog, /^Class Type/)).toHaveValue("Regular");
    expect(moduleProgressApi.moduleOptions).toHaveBeenLastCalledWith("20", "Regular");
    expect(optionsOf(field(dialog, /^Module/))).toEqual(["1002", "1003"]);
    expect(within(dialog).getByRole("option", { name: "Module 2 — Components, Props and State (in progress)" })).toBeTruthy();
  });

  it("schedules a module with a topic and sends classType and topicId", async () => {
    const dialog = await openWith("10", "20");
    set(dialog, /^Module/, "1002");
    expect(optionsOf(field(dialog, /^Topic/))).toEqual(["2001", "2002", "2003"]);
    expect(within(dialog).getByRole("option", { name: "1. Props (covered)" })).toBeTruthy();
    expect(within(dialog).getByRole("option", { name: "3. Context (optional)" })).toBeTruthy();
    set(dialog, /^Topic/, "2002");
    fillRest(dialog);
    fireEvent.submit(dialog);
    await waitFor(() => expect(liveClassService.create).toHaveBeenCalledTimes(1));
    expect(liveClassService.create.mock.calls[0][0]).toMatchObject({ courseId: 10, batchId: 20, moduleId: 1002, classType: "Regular", topicId: 2002 });
  });

  it("refetches per batch: a module delivered in one batch is still offered in another", async () => {
    const dialog = await openWith("10", "21");
    expect(optionsOf(field(dialog, /^Module/))).toEqual(["1001", "1002", "1003"]);
    set(dialog, /^Module/, "1001");
    set(dialog, /^Batch/, "20");
    // Changing the batch clears the module and topic.
    expect(field(dialog, /^Module/)).toHaveValue("");
    await waitFor(() => expect(optionsOf(field(dialog, /^Module/))).toEqual(["1002", "1003"]));
    expect(moduleProgressApi.moduleOptions).toHaveBeenLastCalledWith("20", "Regular");
  });

  it("explains with the server's reason and blocks submit when no module can be scheduled", async () => {
    const dialog = await openWith("11", "22");
    const reason = SERVER["22|Regular"].emptyReason;
    expect(field(dialog, /^Module/)).toBeDisabled();
    expect(within(dialog).getByText(reason)).toBeTruthy();
    fillRest(dialog);
    fireEvent.submit(dialog);
    await waitFor(() => expect(field(dialog, /^Module/)).toHaveAttribute("aria-invalid", "true"));
    expect(within(dialog).getByText(reason)).toBeTruthy();
    expect(liveClassService.create).not.toHaveBeenCalled();
  });

  it("requires a module", async () => {
    const dialog = await openWith("10", "21");
    fillRest(dialog);
    fireEvent.submit(dialog);
    expect(await within(dialog).findByText("Select a module.")).toBeTruthy();
    expect(liveClassService.create).not.toHaveBeenCalled();
  });
});

describe("Revision classes", () => {
  it("offers delivered and in-progress modules, and switching type clears the module", async () => {
    const dialog = await openWith("10", "20");
    set(dialog, /^Module/, "1002");
    set(dialog, /^Class Type/, "Revision");
    expect(field(dialog, /^Module/)).toHaveValue("");
    await waitFor(() => expect(optionsOf(field(dialog, /^Module/))).toEqual(["1001", "1002"]));
    expect(moduleProgressApi.moduleOptions).toHaveBeenLastCalledWith("20", "Revision");
    set(dialog, /^Module/, "1001");
    fillRest(dialog);
    fireEvent.submit(dialog);
    await waitFor(() => expect(liveClassService.create).toHaveBeenCalledTimes(1));
    expect(liveClassService.create.mock.calls[0][0]).toMatchObject({ moduleId: 1001, classType: "Revision" });
  });

  it("shows why there is nothing to revise", async () => {
    const dialog = await openWith("10", "21", "Revision");
    expect(within(dialog).getByText(SERVER["21|Revision"].emptyReason)).toBeTruthy();
  });
});

describe("module loading states do not crash the form", () => {
  it("asks for a batch before loading modules", async () => {
    const dialog = await openWith("10");
    expect(within(dialog).getByRole("option", { name: "Select a batch first" })).toBeTruthy();
    expect(moduleProgressApi.moduleOptions).not.toHaveBeenCalled();
  });

  it("shows loading while the options are fetched", async () => {
    moduleProgressApi.moduleOptions.mockReturnValue(new Promise(() => {}));
    const dialog = await open();
    set(dialog, /^Course/, "10");
    set(dialog, /^Batch/, "20");
    expect(await within(dialog).findByRole("option", { name: "Loading modules…" })).toBeTruthy();
    expect(field(dialog, /^Module/)).toBeDisabled();
  });

  it("shows the server's error when the request fails", async () => {
    moduleProgressApi.moduleOptions.mockRejectedValue(new Error("You are not assigned to this batch."));
    const dialog = await openWith("10", "20");
    expect(within(dialog).getByRole("option", { name: "Couldn't load modules" })).toBeTruthy();
    expect(within(dialog).getByText("You are not assigned to this batch.")).toBeTruthy();
    expect(field(dialog, /^Module/)).toBeDisabled();
  });
});

describe("toScheduleModuleOptions", () => {
  it("maps the server response without inventing modules", () => {
    expect(toScheduleModuleOptions(undefined)).toEqual([]);
    expect(toScheduleModuleOptions({ modules: [{ moduleName: "No id" }] })).toEqual([]);
    const [option] = toScheduleModuleOptions({ modules: [M2] });
    expect(option).toMatchObject({ value: "1002", status: "InProgress" });
    expect(option.description).toBe("Status: In progress · 1 of 2 mandatory topics covered");
    expect(option.topics.map((topic) => topic.value)).toEqual(["2001", "2002", "2003"]);
  });
});
