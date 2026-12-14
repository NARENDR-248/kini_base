/** Formatting and status vocabulary for subscription billing screens. */

const inr = new Intl.NumberFormat("en-IN", { style: "currency", currency: "INR", minimumFractionDigits: 0, maximumFractionDigits: 2 });

export const money = (amount, currency = "INR") => {
  const value = Number(amount || 0);
  if (currency === "INR") return inr.format(value);
  try {
    return new Intl.NumberFormat("en-IN", { style: "currency", currency, maximumFractionDigits: 2 }).format(value);
  } catch {
    return `${value.toFixed(2)} ${currency}`;
  }
};

const asUtc = (value) => (value && !String(value).endsWith("Z") && !/[+-]\d\d:\d\d$/.test(String(value)) ? `${value}Z` : value);

/** Dates are stored in UTC and shown in the organization's time zone (default India). */
export const formatDate = (value, timeZone = "Asia/Kolkata") => {
  if (!value) return "—";
  const date = new Date(asUtc(value));
  if (Number.isNaN(date.getTime())) return "—";
  try {
    return date.toLocaleDateString("en-IN", { day: "2-digit", month: "short", year: "numeric", timeZone });
  } catch {
    return date.toLocaleDateString("en-IN", { day: "2-digit", month: "short", year: "numeric" });
  }
};

export const formatDateTime = (value, timeZone = "Asia/Kolkata") => {
  if (!value) return "—";
  const date = new Date(asUtc(value));
  if (Number.isNaN(date.getTime())) return "—";
  try {
    return date.toLocaleString("en-IN", { day: "2-digit", month: "short", year: "numeric", hour: "numeric", minute: "2-digit", timeZone });
  } catch {
    return date.toLocaleString("en-IN");
  }
};

/** Status → label + tone (tone keys are mapped to classes by StatusPill). */
export const SUBSCRIPTION_STATUS = {
  Active: { label: "Active", tone: "good" },
  Trial: { label: "Trial", tone: "info" },
  GracePeriod: { label: "Grace period", tone: "warning" },
  Expired: { label: "Expired", tone: "critical" },
  Suspended: { label: "Suspended", tone: "critical" },
  Cancelled: { label: "Cancelled", tone: "neutral" },
  PendingPayment: { label: "Pending payment", tone: "warning" },
  PendingVerification: { label: "Pending verification", tone: "warning" },
};

export const PAYMENT_STATUS = {
  PendingVerification: { label: "Pending verification", tone: "warning" },
  Verified: { label: "Verified", tone: "good" },
  Rejected: { label: "Rejected", tone: "critical" },
};

export const PLAN_STATUS = {
  Active: { label: "Active", tone: "good" },
  Inactive: { label: "Inactive", tone: "neutral" },
  Archived: { label: "Archived", tone: "neutral" },
};

export const ORDER_STATUS = {
  AwaitingPayment: { label: "Awaiting payment", tone: "warning" },
  PendingVerification: { label: "Pending verification", tone: "warning" },
  Paid: { label: "Verified, awaiting approval", tone: "info" },
  Completed: { label: "Paid", tone: "good" },
  Rejected: { label: "Payment rejected", tone: "critical" },
  Expired: { label: "Checkout expired", tone: "neutral" },
  Cancelled: { label: "Cancelled", tone: "neutral" },
};

export const HISTORY_LABEL = {
  Created: "Subscription created",
  CheckoutStarted: "Checkout started",
  Activated: "Subscription activated",
  TrialStarted: "Free trial started",
  Renewed: "Renewed",
  Upgraded: "Upgraded",
  DowngradeScheduled: "Plan change scheduled for renewal",
  GraceStarted: "Grace period started",
  Expired: "Expired",
  Cancelled: "Cancelled",
  Suspended: "Suspended",
  Reactivated: "Reactivated",
  TrialExtended: "Trial extended",
};

export const limitText = (value, unit = "") => (value === null || value === undefined ? "Unlimited" : `${Number(value).toLocaleString("en-IN")}${unit}`);

export const storageText = (mb) => {
  if (mb === null || mb === undefined) return "Unlimited";
  return mb >= 1024 ? `${(mb / 1024).toFixed(mb % 1024 === 0 ? 0 : 1)} GB` : `${mb} MB`;
};

/** UTR: 12–30 letters/digits, same rule as the server. */
export const normalizeUtr = (value) => String(value || "").replace(/\s+/g, "").toUpperCase();
export const isValidUtr = (value) => /^[A-Z0-9]{12,30}$/.test(normalizeUtr(value));

export const PROOF_TYPES = ["image/png", "image/jpeg", "image/webp"];
export const MAX_PROOF_BYTES = 5 * 1024 * 1024;
export const proofFileError = (file) => {
  if (!file) return "Upload the payment screenshot.";
  if (!PROOF_TYPES.includes(file.type)) return "Only JPG, PNG or WebP images are allowed.";
  if (file.size > MAX_PROOF_BYTES) return "The screenshot must be 5 MB or smaller.";
  return "";
};
