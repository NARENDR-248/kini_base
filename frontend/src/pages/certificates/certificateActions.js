import { Ban, ClipboardCheck, Copy, Download, Eye, Send } from "lucide-react";

/** Menu items for a certificate in its current status. Each opens an existing flow. */
export const certificateMenuItems = (record) => {
  switch (record.status) {
    case "Pending Review":
      return [{ key: "review", label: "Review eligibility", icon: ClipboardCheck }];
    case "Approved":
      return [
        { key: "preview", label: "Preview certificate", icon: Eye },
        { key: "issue", label: "Preview & issue", icon: Send },
      ];
    case "Issued":
      return [
        { key: "preview", label: "View / download", icon: Download },
        ...(record.certificateNo ? [{ key: "copy", label: "Copy certificate number", icon: Copy }] : []),
        { key: "revoke", label: "Revoke certificate", icon: Ban, danger: true },
      ];
    case "Revoked":
      return [{ key: "preview", label: "View record", icon: Eye }];
    default:
      return [];
  }
};
