// Indian mobile number: exactly 10 digits, first digit 6-9.
// Mirrors backend UpdatePersonalInfoDtoValidator; the server enforces the same rule.
export const INDIAN_MOBILE_PATTERN = /^[6-9]\d{9}$/;

export const INDIAN_MOBILE_MESSAGE = "Enter a valid 10-digit Indian mobile number starting with 6, 7, 8 or 9.";

/** Removes spaces (leading, trailing and between digit groups) the user may type or paste. */
export const normalizeIndianMobile = (value) => String(value ?? "").replace(/\s+/g, "");

/** Returns an error message, or "" when the number is valid (or empty and not required). */
export const indianMobileError = (value, { required = false } = {}) => {
  const mobile = normalizeIndianMobile(value);
  if (!mobile) return required ? "Mobile number is required." : "";
  if (!/^\d+$/.test(mobile)) return "Mobile number can contain digits only.";
  if (mobile.length !== 10) return "Mobile number must be exactly 10 digits.";
  if (!INDIAN_MOBILE_PATTERN.test(mobile)) return "Mobile number must start with 6, 7, 8 or 9.";
  return "";
};
