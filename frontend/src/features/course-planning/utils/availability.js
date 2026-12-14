import { WEEK_DAYS, isoDate, newKey, toMinutes } from "./planning";

/** Converts the server's availability into the editable draft: Monday-first days, each with keyed slots. */
export const toAvailabilityDraft = (availability) =>
  WEEK_DAYS.map(({ day }) => ({
    day,
    slots: (availability?.days?.find((d) => d.dayOfWeek === day)?.slots ?? []).map((s) => ({ key: newKey(), ...s })),
  }));

export const fromAvailabilityDraft = (draft) =>
  draft.map((d) => ({ dayOfWeek: d.day, slots: d.slots.map(({ start, end, kind }) => ({ start, end, kind })) }));

const hhmm = (m) => `${String(Math.floor(m / 60)).padStart(2, "0")}:${String(m % 60).padStart(2, "0")}`;

/**
 * Free intervals ["HH:mm", "HH:mm"] on a date, the same rule the server applies: weekly free slots minus breaks,
 * plus extra availability, minus unavailable time and leave. Display only; the server decides.
 */
export const availableIntervals = (date, availability) => {
  const day = date.getDay();
  const iso = isoDate(date);
  const weekly = availability?.days?.find((d) => d.dayOfWeek === day)?.slots ?? [];
  const onDate = (availability?.exceptions ?? []).filter((e) => e.startDate <= iso && iso <= e.endDate);

  const open = [
    ...weekly.filter((s) => s.kind === "Available").map((s) => [toMinutes(s.start), toMinutes(s.end)]),
    ...onDate.filter((e) => e.kind === "ExtraAvailability" && e.start && e.end).map((e) => [toMinutes(e.start), toMinutes(e.end)]),
  ].sort((a, b) => a[0] - b[0]);
  const closed = [
    ...weekly.filter((s) => s.kind === "Break").map((s) => [toMinutes(s.start), toMinutes(s.end)]),
    ...onDate.filter((e) => e.kind !== "ExtraAvailability").map((e) => (e.start && e.end ? [toMinutes(e.start), toMinutes(e.end)] : [0, 24 * 60])),
  ];

  let merged = [];
  for (const [s, e] of open) {
    const last = merged[merged.length - 1];
    if (last && s <= last[1]) last[1] = Math.max(last[1], e);
    else merged.push([s, e]);
  }
  for (const [cs, ce] of closed) {
    merged = merged.flatMap(([s, e]) => {
      if (ce <= s || cs >= e) return [[s, e]];
      const parts = [];
      if (cs > s) parts.push([s, cs]);
      if (ce < e) parts.push([ce, e]);
      return parts;
    });
  }
  return merged.map(([s, e]) => [hhmm(s), hhmm(e)]);
};
