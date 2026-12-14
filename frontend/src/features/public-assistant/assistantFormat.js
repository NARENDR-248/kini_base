const HEX = /^#[0-9a-f]{6}$/i;
export const DEFAULT_PRIMARY = "#133B5D";
export const DEFAULT_ACCENT = "#F39924";

export const safeHex = (value, fallback) => (HEX.test(value || "") ? value : fallback);

const luminance = (hex) => {
  const channel = (i) => {
    const v = parseInt(hex.slice(i, i + 2), 16) / 255;
    return v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4;
  };
  return 0.2126 * channel(1) + 0.7152 * channel(3) + 0.0722 * channel(5);
};

/** White or near-black, whichever reads better on the colour (WCAG contrast). */
export const readableOn = (hex) => {
  const l = luminance(safeHex(hex, DEFAULT_PRIMARY));
  return (1.05) / (l + 0.05) >= (l + 0.05) / 0.07 ? "#FFFFFF" : "#0F172A";
};

/** The institute's colours as CSS variables for the panel. */
export const brandStyle = (config) => {
  const primary = safeHex(config?.primaryColor, DEFAULT_PRIMARY);
  const accent = safeHex(config?.accentColor, DEFAULT_ACCENT);
  return {
    "--pa-primary": primary,
    "--pa-on-primary": readableOn(primary),
    "--pa-accent": accent,
    "--pa-on-accent": readableOn(accent),
  };
};

const rupees = new Intl.NumberFormat("en-IN", { style: "currency", currency: "INR", maximumFractionDigits: 2, minimumFractionDigits: 0 });
/** "₹4,999.50". A fee of 0 or less is not shown as a price. */
export const formatFee = (fee) => (Number(fee) > 0 ? rupees.format(Number(fee)) : "Ask for fee");

export const formatDate = (value) => {
  const date = value ? new Date(value) : null;
  return date && !Number.isNaN(date.getTime()) ? date.toLocaleDateString("en-IN", { day: "numeric", month: "short", year: "numeric" }) : "";
};

const MODES = { Online: "Online", Offline: "Classroom", Hybrid: "Classroom + online" };
export const formatMode = (mode) => MODES[mode] || mode || "";

export const initials = (name) => String(name || "").split(/\s+/).filter(Boolean).slice(0, 2).map((w) => w[0]?.toUpperCase()).join("") || "AI";

/** Settings page: what visitors would see with the form as it is now (typed values, else the institute's defaults). */
export const previewConfig = (form, defaults) => ({
  ...defaults,
  assistantName: form.assistantName.trim() || defaults.assistantName,
  subtitle: form.subtitle.trim() || defaults.subtitle,
  welcomeMessage: form.welcomeMessage.trim() || defaults.welcomeMessage,
  placeholder: form.placeholder.trim() || defaults.placeholder,
  primaryColor: safeHex(form.primaryColor, defaults.primaryColor),
  accentColor: safeHex(form.accentColor, defaults.accentColor),
  suggestedQuestions: form.suggestedQuestions.map((q) => q.trim()).filter(Boolean),
  leadCapture: form.leadCaptureEnabled,
});
