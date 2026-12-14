/** Class strings shared by the Super Admin form dialogs (FormDialogKit, PlanEditorDialog, AnnouncementEditorDialog). */

export const fieldClass = (invalid) =>
  `h-10 w-full rounded-xl border bg-white pl-10 pr-3 text-sm text-slate-800 outline-none transition placeholder:text-slate-400 focus:border-teal-500 focus:ring-2 focus:ring-teal-500/20 disabled:bg-slate-50 disabled:text-slate-500 dark:bg-slate-950 dark:text-slate-100 ${
    invalid ? "border-rose-400" : "border-slate-200 dark:border-slate-700"
  }`;

export const textareaClass =
  "w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm text-slate-800 outline-none transition placeholder:text-slate-400 focus:border-teal-500 focus:ring-2 focus:ring-teal-500/20 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100";

export const ghostButton =
  "inline-flex items-center gap-2 rounded-xl border border-slate-300 bg-white px-5 py-2.5 text-sm font-bold text-[#0B1F4D] transition hover:border-slate-400 disabled:opacity-50 dark:border-slate-700 dark:bg-slate-900 dark:text-white";
export const outlineTealButton =
  "inline-flex items-center gap-2 rounded-xl border border-teal-600 bg-white px-5 py-2.5 text-sm font-bold text-teal-700 transition hover:bg-teal-50 disabled:opacity-50 dark:bg-slate-900 dark:text-teal-300 dark:hover:bg-teal-500/10";
export const primaryTealButton =
  "inline-flex items-center gap-2 rounded-xl bg-[#0f766e] px-5 py-2.5 text-sm font-bold text-white shadow-md shadow-teal-900/20 transition hover:bg-[#0d6560] disabled:opacity-60";
