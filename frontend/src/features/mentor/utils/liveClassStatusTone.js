// One colour per live-class status, used by every My Classes element that shows a status
// (summary cards, filter chips). Each tone is a CSS modifier defined for both
// .mv17-lkpi--<tone> and .mv17-chip--<tone> in styles/kini-mentor-v17.css.
export const LIVE_CLASS_STATUS_TONE = Object.freeze({
  all: "navy",
  live: "green",
  today: "orange",
  scheduled: "blue",
  upcoming: "purple",
  completed: "mint",
  cancelled: "rose",
});

export const liveClassStatusTone = (status) =>
  LIVE_CLASS_STATUS_TONE[String(status ?? "").trim().toLowerCase()] ?? LIVE_CLASS_STATUS_TONE.all;
