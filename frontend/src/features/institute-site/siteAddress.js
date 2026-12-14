/**
 * Website address helpers (Phase 6D). The same format rule as the server's SlugRules; the server stays the
 * authority (it also refuses reserved words and addresses already used).
 */
const PATTERN = /^[a-z0-9](?:[a-z0-9]|-(?=[a-z0-9])){2,29}$/;

/** NULL when the format is fine, otherwise what to fix. */
export const addressProblem = (value) =>
  PATTERN.test(value) ? null : "Use 3 to 30 lowercase letters, numbers or single hyphens (not at the start or end).";

/** "Sri Sai Tech Academy (Mysuru)" → "sri-sai-tech-academy-mysuru"; "" when too short to suggest. */
export const suggestAddress = (name = "") => {
  const slug = name.normalize("NFKD").replace(/[̀-ͯ]/g, "").toLowerCase()
    .replace(/&/g, " and ").replace(/[^a-z0-9]+/g, "-").replace(/^-+|-+$/g, "")
    .slice(0, 30).replace(/-+$/g, "");
  return slug.length >= 3 ? slug : "";
};
