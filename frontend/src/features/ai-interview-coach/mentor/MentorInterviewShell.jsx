import PropTypes from "prop-types";
import { INTERVIEW_BRAND } from "../constants/interviewOptions";

/**
 * Gives the mentor Interview Coach screens the same brand tokens (--ci-primary, --ci-accent, --ci-bg) that the
 * student screens get from InterviewLayout. Without them, buttons and accents that use the tokens render transparent.
 */
export default function MentorInterviewShell({ children, wide = false }) {
  return (
    <div className="w-full font-[Sora,sans-serif]" style={INTERVIEW_BRAND} data-ui="interview-coach-mentor">
      <div className={wide ? "w-full" : "mx-auto max-w-6xl"}>{children}</div>
    </div>
  );
}

MentorInterviewShell.propTypes = { children: PropTypes.node, wide: PropTypes.bool };
