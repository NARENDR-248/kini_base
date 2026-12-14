import usePermission from "@shared/hooks/usePermission";
import { myEnquiriesApi } from "@shared/services/instituteSiteApi";
import EnquiryWorkspace from "../components/EnquiryWorkspace";

/**
 * Employee → My Enquiries: website enquiries the institute assigned to this staff member. Changing status and
 * follow-ups needs edit rights on "Website Enquiries"; assignment stays with the institute admin.
 */
export default function MyWebsiteEnquiries() {
  const { hasPermission } = usePermission();
  return (
    <EnquiryWorkspace
      api={myEnquiriesApi}
      canAssign={false}
      canEdit={hasPermission("website-enquiries.edit")}
      title="My Enquiries"
      subtitle="Website enquiries assigned to you. Update the status and keep follow-ups on track."
      emptyText="Nothing is assigned to you right now. New enquiries appear here when your institute assigns them to you."
    />
  );
}
