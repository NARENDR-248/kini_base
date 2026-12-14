import { initials } from "./siteFormat";

/** Helpers every institute website template uses, so each template only decides its look. */

/**
 * "Enroll" link for a course. On a live site `links.enroll(course)` returns the existing enrollment URL;
 * in a preview there is none, so the button scrolls to the course list instead of going anywhere.
 */
export function EnrollLink({ course, links, className, children = "Enroll now" }) {
  const href = links?.enroll?.(course) ?? "#courses";
  const onClick = links?.onEnroll ? (event) => { event.preventDefault(); links.onEnroll(course); } : undefined;
  return <a href={href} onClick={onClick} className={className}>{children}</a>;
}

/** Logo mark: the institute's uploaded logo, or its initials. */
export function LogoMark({ institute, className = "", imgClassName = "h-9 w-auto" }) {
  return institute.logoUrl
    ? <img src={institute.logoUrl} alt="" className={imgClassName} />
    : <span aria-hidden="true" className={className}>{initials(institute.shortName || institute.name)}</span>;
}

/** Credit line for sample photos (their licences require it). Live sites credit their own images. */
export function PhotoCredit({ credit, className = "" }) {
  return credit ? <p className={className}>Photo: {credit}</p> : null;
}
