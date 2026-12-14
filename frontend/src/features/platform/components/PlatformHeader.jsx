import { useEffect, useRef, useState } from "react";
import { Link } from "react-router-dom";
import { ArrowRight } from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import usePlatformLogo, { DEFAULT_PLATFORM_LOGO, PLATFORM_OWNER } from "@shared/hooks/usePlatformLogo";
import "../platform.css";

/** The platform owner's logo (Super Admin → Settings → Branding), with the PIRNAV logo as fallback. */
function usePlatformLogoSrc() {
  const saved = usePlatformLogo();
  const [failed, setFailed] = useState("");
  return [saved && saved !== failed ? saved : DEFAULT_PLATFORM_LOGO, () => setFailed(saved)];
}

/** The platform logo. On /platform it scrolls to the top; elsewhere it opens /platform. */
export function PlatformWordmark({ light = false, onPlatform = false }) {
  const [src, onError] = usePlatformLogoSrc();
  const className = `kp-logo${light ? " kp-logo--light" : ""}`;
  const body = <img src={src} onError={onError} alt={PLATFORM_OWNER} width="160" height="28" decoding="async" />;
  return onPlatform
    ? <a className={className} href="#top" aria-label={`${PLATFORM_OWNER}, back to top`}>{body}</a>
    : <Link className={className} to={ROUTES.PLATFORM} aria-label={`${PLATFORM_OWNER} home`}>{body}</Link>;
}

/** While a platform page is open, the tab icon is the platform logo; the app's own icon comes back on leave. */
function usePlatformFavicon() {
  const [src] = usePlatformLogoSrc();
  useEffect(() => {
    const link = document.querySelector("link[rel~='icon']");
    if (!link) return undefined;
    const previous = { href: link.getAttribute("href"), type: link.getAttribute("type") };
    link.setAttribute("href", src);
    link.removeAttribute("type");
    return () => {
      link.setAttribute("href", previous.href);
      if (previous.type) link.setAttribute("type", previous.type);
    };
  }, [src]);
}

/**
 * The platform (PIRNAV) header, shared by /platform and the institute sign-up pages
 * (register institute, plans, checkout, subscription status). KINI's own site keeps its navbar.
 * Off /platform, section links open /platform at that section.
 */
function SectionLink({ onPlatform, hash, children, ...rest }) {
  return onPlatform
    ? <a href={`#${hash}`} {...rest}>{children}</a>
    : <Link to={`${ROUTES.PLATFORM}#${hash}`} {...rest}>{children}</Link>;
}

const SECTIONS = [["products", "Products"], ["solutions", "Solutions"], ["services", "Services"], ["about", "About Us"], ["contact", "Contact"]];

/**
 * On /platform: which section is under the reading line (40% down the viewport). The nav pill slides to its
 * link. Elsewhere there are no sections, so nothing is marked.
 */
function useActiveSection(enabled) {
  const [active, setActive] = useState("");
  useEffect(() => {
    if (!enabled) return undefined;
    // The browser reports when a section crosses a 1px band at 40% of the viewport; no layout reads while scrolling.
    const inBand = new Set();
    const io = new IntersectionObserver((entries) => {
      entries.forEach((e) => (e.isIntersecting ? inBand.add(e.target.id) : inBand.delete(e.target.id)));
      const hit = SECTIONS.find(([id]) => inBand.has(id));
      setActive(hit ? hit[0] : "");
    }, { rootMargin: "-40% 0px -59.9% 0px" });
    // Sections may render a moment after the header; observe them once they exist.
    let frame = requestAnimationFrame(function watch() {
      const els = SECTIONS.map(([id]) => document.getElementById(id)).filter(Boolean);
      if (els.length) els.forEach((el) => io.observe(el));
      else frame = requestAnimationFrame(watch);
    });
    return () => { cancelAnimationFrame(frame); io.disconnect(); };
  }, [enabled]);
  return active;
}

export default function PlatformHeader({ onPlatform = false }) {
  usePlatformFavicon();
  const [scrolled, setScrolled] = useState(false);
  const [open, setOpen] = useState(false);
  const active = useActiveSection(onPlatform);
  const navRef = useRef(null);
  const [pill, setPill] = useState(null);

  useEffect(() => {
    const onScroll = () => setScrolled(window.scrollY > 8);
    onScroll();
    window.addEventListener("scroll", onScroll, { passive: true });
    return () => window.removeEventListener("scroll", onScroll);
  }, []);

  // Slide the pill under the active link, and keep it there when the layout changes width.
  useEffect(() => {
    const place = () => {
      const nav = navRef.current;
      const link = active && nav?.querySelector(`[data-section="${active}"]`);
      if (!link) { setPill(null); return; }
      setPill({ x: link.offsetLeft, w: link.offsetWidth });
    };
    place();
    window.addEventListener("resize", place);
    return () => window.removeEventListener("resize", place);
  }, [active]);

  useEffect(() => {
    if (!open) return undefined;
    const onKey = (e) => { if (e.key === "Escape") setOpen(false); };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [open]);

  const close = () => setOpen(false);
  return (
    <div className="kp kp-header-host">
      <header className={`kp-header${scrolled || !onPlatform ? " is-scrolled" : ""}${open ? " is-open" : ""}`}>
        <div className="kp-wrap kp-header-in">
          <PlatformWordmark onPlatform={onPlatform} />
          <nav className="kp-nav" aria-label="Platform" ref={navRef}>
            <span className="kp-nav-pill" aria-hidden="true" style={pill ? { opacity: 1, width: pill.w, transform: `translateX(${pill.x}px)` } : undefined} />
            {SECTIONS.map(([id, label]) => (
              <SectionLink key={id} onPlatform={onPlatform} hash={id} data-section={id} aria-current={active === id ? "true" : undefined}>{label}</SectionLink>
            ))}
          </nav>
          <div className="kp-header-actions">
            <Link to={ROUTES.ORG_ADMIN.LOGIN} className="kp-login">Login</Link>
            <Link to={ROUTES.AUTH.REGISTER_INSTITUTE} className="kp-btn kp-btn--sm kp-btn--cta">Get Started<ArrowRight aria-hidden="true" /></Link>
            <button type="button" className="kp-menu-btn" aria-expanded={open} aria-controls="kp-mobile-menu"
              aria-label={open ? "Close menu" : "Open menu"} onClick={() => setOpen((o) => !o)}><span /></button>
          </div>
        </div>
        <div className="kp-mobile-menu" id="kp-mobile-menu" inert={!open || undefined}>
          {SECTIONS.map(([id, label]) => <SectionLink key={id} onPlatform={onPlatform} hash={id} onClick={close}>{label}</SectionLink>)}
          <Link to={ROUTES.ORG_ADMIN.LOGIN} onClick={close}>Login</Link>
          <Link to={ROUTES.AUTH.REGISTER_INSTITUTE} className="kp-btn" onClick={close}>Get Started</Link>
        </div>
      </header>
    </div>
  );
}
