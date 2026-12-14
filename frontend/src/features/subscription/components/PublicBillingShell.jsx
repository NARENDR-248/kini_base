import PlatformHeader from "@features/platform/components/PlatformHeader";
import PlatformFooter from "@features/platform/components/PlatformFooter";
import useSupportEmail from "@features/platform/components/useSupportEmail";

/** Public page frame for the institute subscription pages: the Kini EduHub header and footer (KINI's site keeps its own). */
export default function PublicBillingShell({ eyebrow, title, description, children, wide = false }) {
  const email = useSupportEmail();
  return (
    <div className="min-h-screen bg-slate-50 dark:bg-slate-950">
      <PlatformHeader />
      <main className={`mx-auto w-full px-4 pb-16 pt-12 sm:px-6 ${wide ? "max-w-6xl" : "max-w-4xl"}`}>
        <header className="mb-8 text-center">
          {eyebrow && <p className="text-xs font-bold uppercase tracking-[0.2em] text-[#D97706]">{eyebrow}</p>}
          <h1 className="mt-2 text-3xl font-extrabold tracking-tight text-[#0B1F4D] sm:text-4xl dark:text-white">{title}</h1>
          {description && <p className="mx-auto mt-3 max-w-2xl text-base text-slate-600 dark:text-slate-300">{description}</p>}
        </header>
        {children}
      </main>
      <PlatformFooter email={email} />
    </div>
  );
}
