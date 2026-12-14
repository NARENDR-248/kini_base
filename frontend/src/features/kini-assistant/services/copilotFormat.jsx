/** Shared Copilot styling and code highlighting (no components here, so fast refresh keeps working). */

// Accent classes per role, written out in full so Tailwind keeps them.
export const COPILOT_ACCENTS = {
  blue: {
    gradient: "from-[#0B4F8A] to-[#2F80ED]", soft: "bg-blue-50 text-blue-700 dark:bg-blue-500/10 dark:text-blue-300",
    ring: "focus-within:border-blue-400/50 focus-within:ring-blue-500/15", text: "text-blue-700 dark:text-blue-300",
    bubble: "from-[#0B4F8A] to-[#2F80ED]", bar: "bg-blue-500", chip: "hover:border-blue-300 hover:text-blue-700 dark:hover:text-blue-300",
  },
  purple: {
    gradient: "from-[#4C1D95] to-[#8B5CF6]", soft: "bg-violet-50 text-violet-700 dark:bg-violet-500/10 dark:text-violet-300",
    ring: "focus-within:border-violet-400/50 focus-within:ring-violet-500/15", text: "text-violet-700 dark:text-violet-300",
    bubble: "from-[#5B21B6] to-[#8B5CF6]", bar: "bg-violet-500", chip: "hover:border-violet-300 hover:text-violet-700 dark:hover:text-violet-300",
  },
  emerald: {
    gradient: "from-[#065F46] to-[#10B981]", soft: "bg-emerald-50 text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300",
    ring: "focus-within:border-emerald-400/50 focus-within:ring-emerald-500/15", text: "text-emerald-700 dark:text-emerald-300",
    bubble: "from-[#047857] to-[#10B981]", bar: "bg-emerald-500", chip: "hover:border-emerald-300 hover:text-emerald-700 dark:hover:text-emerald-300",
  },
};
export const accentOf = (name) => COPILOT_ACCENTS[name] || COPILOT_ACCENTS.blue;

// ── Code highlighting (small and dependency-free: keywords, strings, numbers, comments) ─────────────
const KEYWORDS = new Set(("abstract async await break case catch class const continue def default delete do elif else enum export extends false final finally for from function if implements import in interface is lambda let new None not null or pass private protected public raise return self static struct super switch this throw true try typeof using var void while with yield SELECT FROM WHERE JOIN GROUP BY ORDER INSERT UPDATE DELETE INTO VALUES AND OR NOT AS ON public").split(" "));
const TOKEN = /(\/\/[^\n]*|#[^\n]*|\/\*[\s\S]*?\*\/|"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'|`(?:\\.|[^`\\])*`|\b\d+(?:\.\d+)?\b|\b[A-Za-z_][A-Za-z0-9_]*\b)/g;

export function highlight(code, language = "") {
  const hashComments = /^(py|python|sh|bash|shell|yaml|yml|ruby|rb)$/i.test(language);
  const parts = [];
  let last = 0;
  for (const match of code.matchAll(TOKEN)) {
    const token = match[0];
    if (match.index > last) parts.push(code.slice(last, match.index));
    let cls = null;
    if (token.startsWith("//") || token.startsWith("/*") || (token.startsWith("#") && hashComments)) cls = "text-slate-400 italic";
    else if (token.startsWith("#")) { parts.push(token); last = match.index + token.length; continue; }
    else if (/^["'`]/.test(token)) cls = "text-emerald-300";
    else if (/^\d/.test(token)) cls = "text-amber-300";
    else if (KEYWORDS.has(token)) cls = "text-sky-300 font-semibold";
    parts.push(cls ? <span key={match.index} className={cls}>{token}</span> : token);
    last = match.index + token.length;
  }
  if (last < code.length) parts.push(code.slice(last));
  return parts;
}
