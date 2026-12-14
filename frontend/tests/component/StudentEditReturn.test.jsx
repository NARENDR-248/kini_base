import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, Route, Routes, useLocation } from "react-router-dom";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import StudentsPage from "../../src/pages/students/StudentsPage";
import { studentsApi } from "../../src/api/students";

vi.mock("../../src/api/students", () => ({
  studentsApi: { list: vi.fn(), getById: vi.fn(), approve: vi.fn(), reject: vi.fn(), getErrorMessage: (error) => error?.message || "error" },
}));
vi.mock("../../src/shared/services/invoiceService", () => ({ invoiceService: { list: vi.fn().mockResolvedValue([]) }, default: { list: vi.fn().mockResolvedValue({ data: [] }) } }));
vi.mock("../../src/pages/students/StudentList", () => ({
  default: ({ students, onEdit }) => <div>{students.map((s) => <button key={s.id} type="button" onClick={() => onEdit(s)}>Edit {s.name}</button>)}</div>,
}));
// The real form calls onClose after Cancel, Discard and a successful save.
vi.mock("../../src/pages/students/StudentForm", () => ({
  default: ({ open, student, onClose }) => (open ? <div data-testid="student-form">Editing {student?.name}<button type="button" onClick={onClose}>Close form</button></div> : null),
}));

const STUDENT = { id: 5, studentId: 5, firstName: "Test", lastName: "Student", name: "Test Student", email: "t@example.com", status: "Active" };

function LocationProbe() {
  const location = useLocation();
  return <p data-testid="location">{`${location.pathname}${location.search}`}</p>;
}
const renderAt = (entry) => render(
  <MemoryRouter initialEntries={[entry]}>
    <LocationProbe />
    <Routes>
      <Route path="/organization/students" element={<StudentsPage />} />
      <Route path="/organization/students/:studentId" element={<p>Profile page</p>} />
    </Routes>
  </MemoryRouter>,
);
const location = () => screen.getByTestId("location").textContent;

beforeEach(() => {
  sessionStorage.clear();
  studentsApi.list.mockResolvedValue({ data: [STUDENT] });
  studentsApi.getById.mockResolvedValue({ data: STUDENT });
});
afterEach(() => { cleanup(); vi.clearAllMocks(); });

it("closing an edit opened from the Student Profile returns to that profile", async () => {
  sessionStorage.setItem("organization-student-edit-return", "/organization/students/5");
  renderAt({ pathname: "/organization/students", search: "?edit=5&returnTo=%2Forganization%2Fstudents%2F5", state: { returnTo: "/organization/students/5" } });
  await screen.findByTestId("student-form");
  fireEvent.click(screen.getByRole("button", { name: "Close form" }));
  await waitFor(() => expect(location()).toBe("/organization/students/5"));
  expect(screen.getByText("Profile page")).toBeTruthy();
  expect(sessionStorage.getItem("organization-student-edit-return")).toBeNull();
});

it("never follows a returnTo that points outside the app, and clears the edit parameters", async () => {
  renderAt("/organization/students?edit=5&returnTo=%2F%2Fevil.example");
  await screen.findByTestId("student-form");
  fireEvent.click(screen.getByRole("button", { name: "Close form" }));
  await waitFor(() => expect(location()).toBe("/organization/students"));
  expect(screen.queryByTestId("student-form")).toBeNull();
});

it("an edit opened from the list stays on the list when closed", async () => {
  sessionStorage.setItem("organization-student-edit-return", "/organization/students/5");   // stale value from an earlier visit
  renderAt("/organization/students");
  fireEvent.click(await screen.findByRole("button", { name: "Edit Test Student" }));
  fireEvent.click(screen.getByRole("button", { name: "Close form" }));
  await waitFor(() => expect(screen.queryByTestId("student-form")).toBeNull());
  expect(location()).toBe("/organization/students");
});
