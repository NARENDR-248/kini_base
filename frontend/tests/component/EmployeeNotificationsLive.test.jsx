import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router-dom";

/** HRMS Phase 2, Step 4: the staff Notifications page reads the signed-in staff member's own notifications. */

const api = vi.hoisted(() => ({ list: vi.fn(), unreadCount: vi.fn(), markRead: vi.fn(), markAllRead: vi.fn(), remove: vi.fn() }));
vi.mock("@shared/services/attendanceCorrectionsApi", () => ({ staffNotificationsApi: api, correctionsApi: {} }));
vi.mock("react-hot-toast", () => ({ default: { success: vi.fn(), error: vi.fn() } }));

import EmployeeNotifications from "@features/employee/pages/EmployeeNotifications";

const note = (over) => ({
  notificationId: 1, title: "Attendance correction approved", message: "Your attendance correction for 08 Jun 2027 was approved and applied.",
  notificationType: "AttendanceCorrectionApproved", referenceId: 7, referenceType: "AttendanceCorrection",
  isRead: false, createdAt: "2027-06-10T06:30:00", link: "/employee/attendance", ...over,
});

const renderPage = () => render(
  <MemoryRouter initialEntries={["/employee/notifications"]}>
    <Routes>
      <Route path="/employee/notifications" element={<EmployeeNotifications />} />
      <Route path="/employee/attendance" element={<p>Attendance page</p>} />
    </Routes>
  </MemoryRouter>,
);

beforeEach(() => { Object.values(api).forEach((fn) => fn.mockReset()); api.markRead.mockResolvedValue({}); api.markAllRead.mockResolvedValue({}); });
afterEach(cleanup);

it("shows the real notifications with the unread total, not sample data", async () => {
  api.list.mockResolvedValue([note(), note({ notificationId: 2, title: "Attendance correction rejected", isRead: true })]);
  renderPage();
  expect(await screen.findByText("Attendance correction approved")).toBeInTheDocument();
  expect(screen.getByText("1 unread · 2 total")).toBeInTheDocument();
  expect(screen.queryByText("New assignment posted")).toBeNull();
});

it("marks a notification read and opens its screen", async () => {
  api.list.mockResolvedValue([note()]);
  renderPage();
  fireEvent.click(await screen.findByText("Attendance correction approved"));
  await waitFor(() => expect(api.markRead).toHaveBeenCalledWith(1));
  expect(await screen.findByText("Attendance page")).toBeInTheDocument();
});

it("marks all read", async () => {
  api.list.mockResolvedValue([note()]);
  renderPage();
  fireEvent.click(await screen.findByRole("button", { name: /Mark all read/ }));
  await waitFor(() => expect(api.markAllRead).toHaveBeenCalled());
});

it("shows an empty page for someone without a staff record, and an error with retry otherwise", async () => {
  api.list.mockRejectedValueOnce({ response: { status: 403 } });
  renderPage();
  expect(await screen.findByText("No notifications")).toBeInTheDocument();
  cleanup();
  api.list.mockRejectedValueOnce({ response: { status: 500 } }).mockResolvedValueOnce([]);
  renderPage();
  fireEvent.click(await screen.findByRole("button", { name: "Try again" }));
  expect(await screen.findByText("No notifications")).toBeInTheDocument();
});
