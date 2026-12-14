const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const PHONE = /^\+?[0-9\s\-()]+$/;

/** The same rules the server applies to a counselor request, so most mistakes are caught before sending. */
export const validateLead = (v) => {
  const errors = {};
  const digits = v.phone.replace(/\D/g, "").length;
  if (v.name.trim().length < 2) errors.name = "Enter your name.";
  if (!v.email.trim() && !v.phone.trim()) errors.contact = "Enter an email address or a phone number.";
  if (v.email.trim() && !EMAIL.test(v.email.trim())) errors.email = "Enter a valid email address.";
  if (v.phone.trim() && (!PHONE.test(v.phone.trim()) || digits < 7 || digits > 15)) errors.phone = "Enter a valid phone number (7–15 digits).";
  if (!v.consent) errors.consent = "Please agree to be contacted.";
  return errors;
};
