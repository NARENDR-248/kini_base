/**
 * Scroll motion for the PIRNAV /platform page: GSAP + ScrollTrigger + SplitText, one set of timings and
 * easings, and small helpers each section composes. Everything here only *animates from* the final layout,
 * so if a script fails or the visitor prefers reduced motion the page simply renders as designed.
 */
import { useLayoutEffect } from "react";
import { gsap } from "gsap";
import { ScrollTrigger } from "gsap/ScrollTrigger";
import { SplitText } from "gsap/SplitText";

gsap.registerPlugin(ScrollTrigger, SplitText);

export { gsap, ScrollTrigger };

/** Shared timing: one easing family and three durations, so every section moves the same way. */
export const MOTION = {
  ease: "power3.out",
  easeInOut: "power2.inOut",
  fast: 0.45,
  base: 0.8,
  slow: 1.1,
  stagger: 0.08,
  /** Where a section's reveal starts: its top crossing 82% of the viewport. */
  start: "top 82%",
};

const QUERIES = {
  motion: "(prefers-reduced-motion: no-preference)",
  desktop: "(min-width: 1025px)",
  tablet: "(min-width: 641px) and (max-width: 1024px)",
  mobile: "(max-width: 640px)",
  wide: "(min-width: 861px)",
};

/**
 * Runs `build` inside a gsap.matchMedia scoped to `ref`, only when the visitor allows motion. Every tween,
 * ScrollTrigger and SplitText made in `build` is reverted on unmount, when `deps` change, and when a media
 * condition flips (so desktop and mobile get their own setups). `build` receives the conditions plus `q`, a
 * selector scoped to the section, and may return a cleanup function.
 */
export function useSectionMotion(ref, build, deps = []) {
  useLayoutEffect(() => {
    const root = ref.current;
    if (!root) return undefined;
    const mm = gsap.matchMedia(root);
    mm.add(QUERIES, (ctx) => {
      if (!ctx.conditions.motion) return undefined;
      return build({ ...ctx.conditions, root, q: gsap.utils.selector(root) });
    });
    return () => mm.revert();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, deps);
}

const once = (trigger, start = MOTION.start) => ({ trigger, start, once: true });
const list = (t) => (t ? gsap.utils.toArray(t).filter(Boolean) : []);

/** Fade and rise a group into place, one after another, the first time it scrolls into view. */
export function revealUp(targets, { trigger, start, x = 0, y = 32, scale = 1, stagger = MOTION.stagger, delay = 0, duration = MOTION.base } = {}) {
  const els = list(targets);
  if (!els.length) return null;
  return gsap.from(els, {
    autoAlpha: 0, x, y, scale, stagger, delay, duration, ease: MOTION.ease,
    clearProps: "transform,opacity,visibility",
    scrollTrigger: once(trigger ?? els[0], start),
  });
}

/**
 * Reveals a heading line by line from behind a mask. SplitText keeps the heading's text for screen readers
 * (aria: "auto") and re-splits on resize and once fonts load, replaying from the same state.
 */
export function maskLines(target, { trigger, start, delay = 0, scroll = true, type = "lines" } = {}) {
  const el = list(target)[0];
  if (!el) return null;
  const words = type === "words";
  return SplitText.create(el, {
    type,
    mask: type,
    linesClass: "kp-line",
    wordsClass: "kp-word",
    autoSplit: true,
    onSplit: (self) => gsap.from(words ? self.words : self.lines, {
      yPercent: 110, duration: words ? 0.9 : MOTION.slow, stagger: words ? 0.07 : 0.1, delay, ease: words ? "expo.out" : "power4.out",
      ...(scroll ? { scrollTrigger: once(trigger ?? el, start) } : {}),
    }),
  });
}

/** A section's centred head: kicker, masked heading, then the lead paragraph. */
export function revealHead(head) {
  const el = list(head)[0];
  if (!el) return;
  const kicker = el.querySelector(".eyebrow, .kp-kicker");
  const h2 = el.querySelector("h2");
  const rest = [...el.children].filter((c) => c !== kicker && c !== h2);
  if (kicker) revealUp(kicker, { trigger: el, y: 12, duration: MOTION.fast });
  if (h2) maskLines(h2, { trigger: el, delay: 0.05 });
  if (rest.length) revealUp(rest, { trigger: el, y: 16, delay: 0.25 });
}

/** Counts a number up into `el`, formatting each frame with `format` (default: Indian digit grouping). */
export function countUp(el, to, { format = (n) => Math.round(n).toLocaleString("en-IN"), trigger, start, duration = 1.6, delay = 0, scroll = true } = {}) {
  if (!el) return null;
  const state = { v: 0 };
  const final = format(to);
  return gsap.to(state, {
    v: to, duration, delay, ease: "power2.out",
    onStart: () => { el.textContent = format(0); },
    onUpdate: () => { el.textContent = format(state.v); },
    onComplete: () => { el.textContent = final; },
    ...(scroll ? { scrollTrigger: once(trigger ?? el, start) } : {}),
  });
}

/** Draws an SVG stroke from nothing to complete. */
export function drawStroke(path, vars = {}) {
  if (!path?.getTotalLength) return null;
  const len = path.getTotalLength();
  return gsap.fromTo(path, { strokeDasharray: len, strokeDashoffset: len }, {
    strokeDashoffset: 0, duration: 1.4, ease: MOTION.easeInOut, clearProps: "strokeDasharray,strokeDashoffset", ...vars,
  });
}

/** A slow, endless drift up and down, for floating product mockups. */
export function float(el, { y = 10, duration = 3.2, delay = 0 } = {}) {
  if (!el) return null;
  return gsap.to(el, { y: -y, duration, delay, ease: "sine.inOut", yoyo: true, repeat: -1 });
}

/** Moves `el` on the y axis in step with scroll while its section passes through the viewport. */
export function parallax(el, { from = -40, to = 40, trigger, prop = "y" } = {}) {
  if (!el) return null;
  return gsap.fromTo(el, { [prop]: from }, {
    [prop]: to, ease: "none",
    scrollTrigger: { trigger: trigger ?? el, start: "top bottom", end: "bottom top", scrub: true },
  });
}
