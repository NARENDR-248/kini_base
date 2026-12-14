import { ROUTES } from "@shared/constants/routeConstants";

export const sessionPath = (id) => ROUTES.STUDENT.INTERVIEW_SESSION.replace(":sessionId", String(id));
export const reportPath = (id) => ROUTES.STUDENT.INTERVIEW_REPORT.replace(":sessionId", String(id));
export const mentorStudentPath = (id) => ROUTES.MENTOR.INTERVIEW_STUDENT.replace(":studentId", String(id));
export const mentorReviewPath = (id) => ROUTES.MENTOR.INTERVIEW_REVIEW.replace(":sessionId", String(id));

/** The setup page prefilled with a mentor's recommendation (mode, and optionally difficulty and topic). */
export const recommendedSetupPath = ({ recommendedMode, recommendedDifficulty, recommendedTopic } = {}) => {
  const q = new URLSearchParams();
  if (recommendedMode) q.set("mode", recommendedMode);
  if (recommendedDifficulty) q.set("difficulty", recommendedDifficulty);
  if (recommendedTopic) q.set("topic", recommendedTopic);
  const qs = q.toString();
  return qs ? `${ROUTES.STUDENT.INTERVIEW_SETUP}?${qs}` : ROUTES.STUDENT.INTERVIEW_SETUP;
};
