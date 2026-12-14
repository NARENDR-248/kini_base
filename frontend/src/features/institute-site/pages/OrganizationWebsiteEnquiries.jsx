import { Link } from "react-router-dom";
import { Settings2 } from "lucide-react";
import { organizationWebsiteApi } from "@shared/services/instituteSiteApi";
import { ROUTES } from "@shared/constants/routeConstants";
import EnquiryWorkspace from "../components/EnquiryWorkspace";

const staffApi = {
  list: organizationWebsiteApi.enquiries,
  detail: organizationWebsiteApi.enquiry,
  setStatus: organizationWebsiteApi.setEnquiryStatus,
  assignees: organizationWebsiteApi.enquiryAssignees,
  assign: organizationWebsiteApi.assignEnquiry,
  addFollowUp: organizationWebsiteApi.addEnquiryFollowUp,
  closeFollowUp: organizationWebsiteApi.closeEnquiryFollowUp,
  analytics: organizationWebsiteApi.enquiryAnalytics,
  admissionCourses: organizationWebsiteApi.admissionCourses,
  startAdmission: organizationWebsiteApi.startAdmission,
  linkableApplications: organizationWebsiteApi.linkableApplications,
  linkApplication: organizationWebsiteApi.linkApplication,
};

/**
 * Organization → Website Enquiries: every message from this institute's website Contact Us form, with status,
 * assignment to staff, follow-ups and history. The server returns only this institute's messages.
 */
export default function OrganizationWebsiteEnquiries() {
  return (
    <EnquiryWorkspace
      api={staffApi}
      canAssign
      canEdit
      title="Website Enquiries"
      subtitle="Messages visitors sent with the Contact Us form on your website. Assign them to staff and schedule follow-ups."
      actions={<Link to={ROUTES.ORG_ADMIN.WEBSITE} className="inline-flex items-center gap-2 rounded-xl border bg-white px-3 py-2.5 text-sm font-bold dark:border-slate-700 dark:bg-slate-900"><Settings2 className="h-4 w-4" /> Contact Us settings</Link>}
    />
  );
}
