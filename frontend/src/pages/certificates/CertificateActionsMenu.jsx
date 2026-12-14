import { useEffect, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { MoreHorizontal } from "lucide-react";
import { certificateMenuItems } from "./certificateActions";

const MENU_WIDTH = 208;

/**
 * Row "More actions" menu. Rendered in a portal with fixed positioning so the table's horizontal
 * scroll container can't clip it; closes on outside click, Escape, scroll or resize.
 */
export default function CertificateActionsMenu({ record, onAction }) {
  const [open, setOpen] = useState(false);
  const [position, setPosition] = useState(null);
  const buttonRef = useRef(null);
  const menuRef = useRef(null);
  const items = certificateMenuItems(record);

  useEffect(() => {
    if (!open) return undefined;
    const close = (event) => {
      if (menuRef.current?.contains(event.target) || buttonRef.current?.contains(event.target)) return;
      setOpen(false);
    };
    const onKey = (event) => {
      if (event.key === "Escape") { setOpen(false); buttonRef.current?.focus(); }
    };
    const dismiss = () => setOpen(false);
    document.addEventListener("mousedown", close);
    document.addEventListener("keydown", onKey);
    window.addEventListener("resize", dismiss);
    window.addEventListener("scroll", dismiss, true);
    return () => {
      document.removeEventListener("mousedown", close);
      document.removeEventListener("keydown", onKey);
      window.removeEventListener("resize", dismiss);
      window.removeEventListener("scroll", dismiss, true);
    };
  }, [open]);

  useEffect(() => {
    if (open && position) menuRef.current?.querySelector("[role=menuitem]")?.focus();
  }, [open, position]);

  if (!items.length) return null;

  const choose = (key) => {
    setOpen(false);
    onAction(key, record);
  };

  const moveFocus = (event) => {
    if (event.key !== "ArrowDown" && event.key !== "ArrowUp") return;
    event.preventDefault();
    const options = [...(menuRef.current?.querySelectorAll("[role=menuitem]") ?? [])];
    const index = options.indexOf(document.activeElement);
    options[(index + (event.key === "ArrowDown" ? 1 : -1) + options.length) % options.length]?.focus();
  };

  return (
    <>
      <button
        ref={buttonRef}
        type="button"
        aria-label={`More actions for ${record.name}`}
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={() => {
          if (open) return setOpen(false);
          // Placed under the button (or above it near the bottom of the window).
          const rect = buttonRef.current.getBoundingClientRect();
          const height = items.length * 40 + 12;
          const below = rect.bottom + 6 + height <= window.innerHeight;
          setPosition({
            top: below ? rect.bottom + 6 : Math.max(8, rect.top - 6 - height),
            left: Math.min(Math.max(8, rect.right - MENU_WIDTH), window.innerWidth - MENU_WIDTH - 8),
          });
          setOpen(true);
        }}
        className="rounded-lg border p-2 text-slate-500 transition hover:bg-slate-100 hover:text-slate-800 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-blue-500"
      >
        <MoreHorizontal className="h-4 w-4" />
      </button>
      {open && position && createPortal(
        <div
          ref={menuRef}
          role="menu"
          aria-label={`Actions for ${record.name}`}
          onKeyDown={moveFocus}
          style={{ top: position.top, left: position.left, width: MENU_WIDTH }}
          className="fixed z-[900] flex flex-col rounded-xl border border-slate-200 bg-white p-1.5 text-sm shadow-xl dark:border-slate-700 dark:bg-slate-900"
        >
          {items.map(({ key, label, icon: Icon, danger }) => (
            <button
              key={key}
              type="button"
              role="menuitem"
              onClick={() => choose(key)}
              className={`flex items-center gap-2 rounded-lg px-2.5 py-2 text-left hover:bg-slate-50 focus:bg-slate-50 focus:outline-none dark:hover:bg-slate-800 ${danger ? "text-red-600" : "text-slate-700 dark:text-slate-200"}`}
            >
              <Icon className="h-4 w-4" /> {label}
            </button>
          ))}
        </div>,
        document.body,
      )}
    </>
  );
}
