import { useEffect, useState } from "react";
import PropTypes from "prop-types";
import { CheckCircle2, Circle, Clock3, GraduationCap, Inbox, MessageSquareText, Percent } from "lucide-react";
import { organizationWebsiteApi } from "@shared/services/instituteSiteApi";
import { EmptyState, Panel, ProgressBar } from "./DashboardPanel";
import { show } from "./dashboardFormat";

const rate = (r) => (r == null ? "—" : `${Number(r).toLocaleString("en-IN", { maximumFractionDigits: 1 })}%`);

/** Phase 7H: website enquiry figures for the last 30 days, from the enquiry analytics API. Hidden if unavailable. */
export function WebsiteEnquiriesCard({ onViewAll }) {
  const [state, setState] = useState({ loaded: false, data: null });

  useEffect(() => {
    let alive = true;
    organizationWebsiteApi.enquiryAnalytics("30d").then(
      (data) => alive && setState({ loaded: true, data }),
      () => alive && setState({ loaded: true, data: null }));
    return () => { alive = false; };
  }, []);

  const a = state.data;
  if (state.loaded && !a) return null;
  const stats = [
    ["Total Enquiries", a?.total, "blue", Inbox],
    ["New", a?.new, "blue", Circle],
    ["In Progress", a?.inProgress, "orange", Clock3],
    ["Resolved", a?.resolved, "green", CheckCircle2],
    ["Converted", a?.converted, "green", GraduationCap],
    ["Conversion Rate", a ? rate(a.conversionRate) : undefined, "purple", Percent],
  ];

  return (
    <Panel icon={MessageSquareText} tone="orange" title="Website Enquiries" subtitle="Last 30 days" action={{ label: "View All", onClick: onViewAll }}>
      {a && a.total === 0 ? (
        <EmptyState icon={Inbox} text="No enquiries from your website in the last 30 days." />
      ) : (
        <>
          <div className="kd-stats">
            {stats.map(([label, value, tone, Icon]) => (
              <div key={label} className={`kd-stat is-${tone}`}>
                <span className="kd-stat__top">
                  <span className={`kd-chip is-small is-${tone}`} aria-hidden="true"><Icon /></span>
                  <b>{show(value)}</b>
                </span>
                <small>{label}</small>
              </div>
            ))}
          </div>
          {a && (
            <>
              <p className="kd-subhead">Converted to admissions: {a.converted} of {a.total}</p>
              <ProgressBar value={a.conversionRate ?? 0} tone="green" label={`Conversion rate ${rate(a.conversionRate)}`} />
            </>
          )}
        </>
      )}
    </Panel>
  );
}

WebsiteEnquiriesCard.propTypes = { onViewAll: PropTypes.func.isRequired };
