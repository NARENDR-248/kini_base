import { useEffect } from "react";
import { useLocation } from "react-router-dom";
 
const ScrollToTop = () => {
  const { pathname } = useLocation();

  useEffect(() => {
    // A link to a section (/platform#pricing) is scrolled by its page; don't pull it back to the top.
    if (window.location.hash) return;
    window.scrollTo({
      top: 0,
      left: 0,
      behavior: "smooth",
    });
  }, [pathname]);
 
  return null;
};
 
export default ScrollToTop;