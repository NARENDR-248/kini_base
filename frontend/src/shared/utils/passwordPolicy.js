// Mirrors backend ChangePasswordValidator so the user sees the rule before the round trip.
// The server still enforces every rule.
export const PASSWORD_RULES = [
  ["At least 8 characters", (v) => v.length >= 8],
  ["One uppercase letter", (v) => /[A-Z]/.test(v)],
  ["One lowercase letter", (v) => /[a-z]/.test(v)],
  ["One number", (v) => /[0-9]/.test(v)],
  ["One special character", (v) => /[^a-zA-Z0-9]/.test(v)],
];

export function passwordPolicyError({ current, next, confirm }) {
  if (!current) return "Enter your current password.";
  if (!next) return "Enter a new password.";
  const missing = PASSWORD_RULES.filter(([, test]) => !test(next)).map(([label]) => label.toLowerCase());
  if (missing.length) return `New password needs: ${missing.join(", ")}.`;
  if (next === current) return "New password must be different from your current password.";
  if (next !== confirm) return "New password and confirmation do not match.";
  return "";
}
