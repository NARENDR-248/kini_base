import { Link } from "react-router-dom";
import { ROUTES } from "@shared/constants/routeConstants";
import { PlatformWordmark } from "./PlatformHeader";
import { PLATFORM_OWNER } from "@shared/hooks/usePlatformLogo";
import { PIRNAV_SERVICES } from "../pirnav";
import "../platform.css";

function SectionLink({ onPlatform, hash, children }) {
  return onPlatform ? <a href={`#${hash}`}>{children}</a> : <Link to={`${ROUTES.PLATFORM}#${hash}`}>{children}</Link>;
}

/**
 * The platform (PIRNAV) footer, shared by /platform and the institute sign-up pages (register institute, plans,
 * checkout, subscription status). KINI's own site keeps its footer. Off /platform, section links open /platform.
 * The support email shows only when one is set in Platform Settings; there are no social or legal links
 * or phone numbers until real ones exist.
 */
export default function PlatformFooter({ email = "", onPlatform = false }) {
  const year = new Date().getFullYear();
  return (
    <div className="kp">
      <footer className="kp-footer">
        <div className="kp-wrap">
          <div className="kp-footer-cols">
            <div className="kp-footer-about">
              <PlatformWordmark light onPlatform={onPlatform} />
              <p className="kp-footer-co">{PLATFORM_OWNER} Software Solutions Pvt. Ltd.</p>
              <p>We design, build and run software for businesses and institutions: SaaS platforms, custom software, and web and mobile applications.</p>
            </div>
            <div>
              <p className="kp-footer-h">Services</p>
              {PIRNAV_SERVICES.map((s) => <SectionLink key={s} onPlatform={onPlatform} hash="services">{s}</SectionLink>)}
            </div>
            <div>
              <p className="kp-footer-h">Useful links</p>
              <SectionLink onPlatform={onPlatform} hash="products">Products</SectionLink>
              <SectionLink onPlatform={onPlatform} hash="plans">Plans &amp; pricing</SectionLink>
              <SectionLink onPlatform={onPlatform} hash="faq">FAQs</SectionLink>
              <Link to={ROUTES.AUTH.REGISTER_INSTITUTE}>Register institute</Link>
              <Link to={ROUTES.ORG_ADMIN.LOGIN}>Login</Link>
            </div>
            <div>
              <p className="kp-footer-h">Contact</p>
              <span>Bengaluru, Karnataka, India</span>
              {email ? <a href={`mailto:${email}`}>{email}</a> : null}
              <SectionLink onPlatform={onPlatform} hash="contact">Get in touch</SectionLink>
            </div>
          </div>
          <div className="kp-footer-bottom">
            <p>© {year} {PLATFORM_OWNER} Software Solutions Pvt. Ltd. All rights reserved. Student fees are paid to each institute directly.</p>
          </div>
        </div>
      </footer>
    </div>
  );
}
