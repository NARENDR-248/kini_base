import { useEffect } from "react";
import Lenis from "lenis";
import "lenis/dist/lenis.css";
import { gsap, ScrollTrigger } from "./motion";

/** The page's Lenis instance while /platform is open, so controls can scroll through it. */
let current = null;

/** Ease in and out, so a long trip neither lurches off nor crawls the last few hundred pixels. */
const easeInOutCubic = (t) => (t < 0.5 ? 4 * t * t * t : 1 - (-2 * t + 2) ** 3 / 2);
/** Long trips get a little longer, but never more than 1.4s, so "back to top" always lands promptly. */
const tripDuration = (distance) => Math.min(1.4, 0.6 + Math.abs(distance) / 6000);

/** Back to the top: one fixed-length eased trip through Lenis when it runs, otherwise a native jump. */
export function scrollToTop() {
  if (current) { current.scrollTo(0, { duration: tripDuration(current.scroll), easing: easeInOutCubic }); return; }
  const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  window.scrollTo({ top: 0, behavior: reduce ? "auto" : "smooth" });
}

/**
 * Smooth, natural scrolling for the /platform page (Lenis, driven by GSAP's ticker so ScrollTrigger reads
 * the same scroll position every frame) and a thin reading-progress bar. No scroll-jacking: the wheel keeps
 * its normal distance, touch scrolling stays native, and in-page anchor links keep the header offset.
 * Visitors who prefer reduced motion get native scrolling; the progress bar still tracks.
 */
export default function usePageScroll(progressRef) {
  useEffect(() => {
    const reduced = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    let lenis = null;
    let tick = null;
    if (!reduced) {
      // Wheel smoothing by lerp (each frame closes 14% of the gap) settles in well under half a second, without the
      // long exponential tail that a fixed duration with Lenis's default easing gives. Anchor jumps use the same
      // bounded, eased trip as "back to top".
      lenis = new Lenis({
        lerp: 0.14, smoothWheel: true, wheelMultiplier: 1, autoRaf: false,
        anchors: { offset: -80, duration: 1, easing: easeInOutCubic },
      });
      lenis.on("scroll", ScrollTrigger.update);
      current = lenis;
      tick = (time) => lenis.raf(time * 1000);
      gsap.ticker.add(tick);
      gsap.ticker.lagSmoothing(0);
    }

    const bar = progressRef.current;
    const progress = bar ? gsap.fromTo(bar, { scaleX: 0 }, {
      scaleX: 1, ease: "none",
      scrollTrigger: { trigger: document.documentElement, start: 0, end: "max", scrub: reduced ? true : 0.3 },
    }) : null;

    return () => {
      progress?.scrollTrigger?.kill();
      progress?.kill();
      if (tick) gsap.ticker.remove(tick);
      gsap.ticker.lagSmoothing(500, 33);
      lenis?.destroy();
      if (current === lenis) current = null;
    };
  }, [progressRef]);
}
