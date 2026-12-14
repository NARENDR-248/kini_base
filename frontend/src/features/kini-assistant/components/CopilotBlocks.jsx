import { useState } from "react";
import { Link } from "react-router-dom";
import ReactMarkdown from "react-markdown";
import remarkGfm from "remark-gfm";
import { ArrowUpRight, Check, Copy, FileText, Info } from "lucide-react";
import { accentOf, highlight } from "../services/copilotFormat";

function CodeBlock({ language, code }) {
  const [copied, setCopied] = useState(false);
  const copy = async () => {
    try { await navigator.clipboard.writeText(code); setCopied(true); setTimeout(() => setCopied(false), 1500); } catch { /* best effort */ }
  };
  return (
    <div className="my-2 overflow-hidden rounded-2xl bg-slate-950 text-slate-100">
      <div className="flex items-center justify-between border-b border-white/10 px-3 py-1.5 text-[11px] text-slate-400">
        <span>{language || "code"}</span>
        <button type="button" onClick={copy} className="inline-flex items-center gap-1 rounded-md px-1.5 py-0.5 hover:bg-white/10 hover:text-white" aria-label="Copy code">
          {copied ? <Check className="h-3 w-3" /> : <Copy className="h-3 w-3" />}{copied ? "Copied" : "Copy"}
        </button>
      </div>
      <pre className="overflow-x-auto p-3 text-[13px] leading-5"><code>{highlight(code, language)}</code></pre>
    </div>
  );
}

const markdownComponents = {
  p: ({ children }) => <p className="mb-2 last:mb-0">{children}</p>,
  ul: ({ children }) => <ul className="mb-2 ml-5 list-disc space-y-1">{children}</ul>,
  ol: ({ children }) => <ol className="mb-2 ml-5 list-decimal space-y-1">{children}</ol>,
  h1: ({ children }) => <h3 className="mb-1 mt-2 text-sm font-semibold">{children}</h3>,
  h2: ({ children }) => <h3 className="mb-1 mt-2 text-sm font-semibold">{children}</h3>,
  h3: ({ children }) => <h3 className="mb-1 mt-2 text-sm font-semibold">{children}</h3>,
  table: ({ children }) => <div className="my-2 overflow-x-auto rounded-xl border border-slate-200 dark:border-slate-800"><table className="min-w-full text-left text-xs">{children}</table></div>,
  th: ({ children }) => <th className="border-b border-slate-200 bg-slate-50 px-2.5 py-1.5 font-semibold dark:border-slate-800 dark:bg-slate-900">{children}</th>,
  td: ({ children }) => <td className="border-b border-slate-100 px-2.5 py-1.5 dark:border-slate-800">{children}</td>,
  // Links in AI text: internal paths only; anything else is shown as plain text.
  a: ({ children, href }) => (typeof href === "string" && href.startsWith("/") && !href.startsWith("//")
    ? <Link to={href} className="font-semibold underline underline-offset-4">{children}</Link>
    : <span>{children}</span>),
  pre: ({ children }) => <>{children}</>,
  code: ({ className, children }) => {
    const text = String(children ?? "");
    const language = /language-([\w+#-]+)/.exec(className || "")?.[1] || "";
    if (language || text.includes("\n")) return <CodeBlock language={language} code={text.replace(/\n$/, "")} />;
    return <code className="rounded bg-slate-100 px-1.5 py-0.5 font-mono text-[0.9em] dark:bg-slate-800">{text}</code>;
  },
};

export function CopilotMarkdown({ content }) {
  return <ReactMarkdown remarkPlugins={[remarkGfm]} skipHtml components={markdownComponents}>{content}</ReactMarkdown>;
}

// ── Data blocks (built by the server from Kini data, never by the model) ────────────────────────────

function Card({ title, children, icon: Icon }) {
  return (
    <section className="rounded-2xl border border-slate-200 bg-white p-3 dark:border-slate-800 dark:bg-slate-900">
      {title ? <h4 className="mb-2 flex items-center gap-1.5 text-xs font-semibold text-slate-700 dark:text-slate-200">{Icon ? <Icon className="h-3.5 w-3.5" /> : null}{title}</h4> : null}
      {children}
    </section>
  );
}

function DraftBlock({ block }) {
  const [copied, setCopied] = useState(false);
  const copy = async () => {
    try { await navigator.clipboard.writeText(block.text || ""); setCopied(true); setTimeout(() => setCopied(false), 1500); } catch { /* best effort */ }
  };
  return (
    <section className="rounded-2xl border border-dashed border-amber-300 bg-amber-50/60 p-3 dark:border-amber-500/40 dark:bg-amber-500/5">
      <div className="mb-2 flex items-center justify-between gap-2">
        <h4 className="flex items-center gap-1.5 text-xs font-semibold text-amber-800 dark:text-amber-200"><FileText className="h-3.5 w-3.5" />{block.title}</h4>
        <button type="button" onClick={copy} className="inline-flex items-center gap-1 rounded-full border border-amber-300 bg-white px-2 py-0.5 text-[11px] font-semibold text-amber-800 hover:bg-amber-100 dark:border-amber-500/40 dark:bg-transparent dark:text-amber-200" aria-label="Copy draft">
          {copied ? <Check className="h-3 w-3" /> : <Copy className="h-3 w-3" />}{copied ? "Copied" : "Copy draft"}
        </button>
      </div>
      <div className="text-sm text-slate-800 dark:text-slate-100"><CopilotMarkdown content={block.text || ""} /></div>
      {block.note ? <p className="mt-2 text-[11px] font-medium text-amber-800 dark:text-amber-300">{block.note}</p> : null}
    </section>
  );
}

export function CopilotBlock({ block, accent }) {
  const a = accentOf(accent);
  switch (block.type) {
    case "stats":
      return (
        <Card title={block.title}>
          <dl className="grid grid-cols-2 gap-2 sm:grid-cols-4">
            {(block.stats || []).map((s) => (
              <div key={s.label} className="rounded-xl bg-slate-50 px-2.5 py-2 dark:bg-slate-950">
                <dt className="text-[11px] text-slate-500 dark:text-slate-400">{s.label}</dt>
                <dd className="text-base font-semibold text-slate-900 dark:text-white">{s.value}</dd>
                {s.hint ? <dd className="text-[10px] text-slate-500 dark:text-slate-400">{s.hint}</dd> : null}
              </div>
            ))}
          </dl>
        </Card>
      );
    case "table":
      return (
        <Card title={block.title}>
          <div className="overflow-x-auto">
            <table className="min-w-full text-left text-xs">
              <thead><tr>{(block.columns || []).map((c) => <th key={c} scope="col" className="whitespace-nowrap border-b border-slate-200 px-2 py-1.5 font-semibold text-slate-600 dark:border-slate-800 dark:text-slate-300">{c}</th>)}</tr></thead>
              <tbody>
                {(block.rows || []).map((row, i) => (
                  <tr key={i} className="odd:bg-slate-50/60 dark:odd:bg-slate-950/40">
                    {row.map((cell, j) => <td key={j} className="whitespace-nowrap px-2 py-1.5 text-slate-700 dark:text-slate-200">{cell}</td>)}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {block.note ? <p className="mt-2 text-[11px] text-slate-500">{block.note}</p> : null}
        </Card>
      );
    case "bars":
      return (
        <Card title={block.title}>
          <ul className="space-y-1.5">
            {(block.bars || []).map((b) => {
              const value = Math.max(0, Math.min(100, Number(b.value) || 0));
              return (
                <li key={b.label} className="grid grid-cols-[minmax(0,9rem)_1fr_2.5rem] items-center gap-2 text-xs">
                  <span className="truncate text-slate-600 dark:text-slate-300" title={b.label}>{b.label}</span>
                  <span className="h-2 overflow-hidden rounded-full bg-slate-100 dark:bg-slate-800" role="img" aria-label={`${b.label}: ${value}`}>
                    <span className={`block h-full rounded-full ${a.bar}`} style={{ width: `${value}%` }} />
                  </span>
                  <span className="text-right font-semibold tabular-nums text-slate-700 dark:text-slate-200">{Math.round(value)}</span>
                </li>
              );
            })}
          </ul>
          {block.note ? <p className="mt-2 text-[11px] text-slate-500">{block.note}</p> : null}
        </Card>
      );
    case "links":
      return (
        <nav aria-label="Related pages" className="flex flex-wrap gap-1.5">
          {(block.links || []).filter((l) => typeof l.path === "string" && l.path.startsWith("/") && !l.path.startsWith("//")).map((l) => (
            <Link key={l.path} to={l.path} className={`inline-flex items-center gap-1 rounded-full px-2.5 py-1 text-[11px] font-semibold ${a.soft}`}>
              {l.label}<ArrowUpRight className="h-3 w-3" />
            </Link>
          ))}
        </nav>
      );
    case "draft":
      return <DraftBlock block={block} />;
    case "notice":
      return (
        <p className="flex items-start gap-1.5 rounded-xl bg-slate-100 px-2.5 py-2 text-xs text-slate-600 dark:bg-slate-900 dark:text-slate-300">
          <Info className="mt-0.5 h-3.5 w-3.5 shrink-0" />{block.text}
        </p>
      );
    default:
      return null;
  }
}

export default function CopilotBlocks({ blocks, accent }) {
  if (!blocks?.length) return null;
  return <div className="flex w-full flex-col gap-2">{blocks.map((block, i) => <CopilotBlock key={`${block.type}-${i}`} block={block} accent={accent} />)}</div>;
}
