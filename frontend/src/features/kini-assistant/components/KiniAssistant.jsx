import { lazy, Suspense, useState } from "react";
import { useLocation } from "react-router-dom";
import { AssistantProvider } from "../contexts/AssistantContext";
import { useKiniAssistantState } from "../hooks/useKiniAssistant";
import { useKiniCopilot } from "../hooks/useKiniCopilot";
import ChatWindow from "./ChatWindow";
import CopilotWindow from "./CopilotWindow";
import { useAuth } from '@shared/hooks/useAuth';
import { instituteSlugOf, showsMainSiteAssistant } from "@features/public-assistant/assistantRoutes";

// Visitors get the institute's own public admission assistant (one component, configured per institute).
const PublicAssistant = lazy(() => import("@features/public-assistant/PublicAssistant"));

// Roles served by the server-side Kini AI Copilot. Everyone else (guests, employees, HR) keeps the
// existing assistant unchanged.
const COPILOT_ROLES = new Set(['student', 'mentor', 'org-admin']);

function AssistantSession() {
  const assistant = useKiniAssistantState();

  return (
    <AssistantProvider value={assistant}>
      <ChatWindow />
    </AssistantProvider>
  );
}

function CopilotSession() {
  const [open, setOpen] = useState(false);
  const copilot = useKiniCopilot({ open });
  // The server decides who the Copilot serves; if it declines this account, use the existing assistant.
  if (copilot.unsupported) return <AssistantSession />;
  return <CopilotWindow copilot={copilot} open={open} setOpen={setOpen} />;
}

/**
 * Which assistant a page gets:
 * - an institute's website (/institute/{slug}): that institute's public assistant, for everyone;
 * - a visitor who is not signed in, elsewhere: the main site institute's public assistant;
 * - signed-in students, mentors and organization admins: the Kini AI Copilot;
 * - other signed-in roles: the existing assistant.
 */
export default function KiniAssistant() {
  const { user, role, isAuthenticated, loading } = useAuth();
  const { pathname } = useLocation();
  const slug = instituteSlugOf(pathname);
  if (slug) return <Suspense fallback={null}><PublicAssistant key={slug} slug={slug} /></Suspense>;
  if (loading) return null;
  if (!isAuthenticated) {
    if (!showsMainSiteAssistant(pathname)) return null;
    return <Suspense fallback={null}><PublicAssistant key="main" /></Suspense>;
  }
  const identity = `${role}:${user?.userId ?? user?.id ?? user?.email}`;
  return COPILOT_ROLES.has(role) ? <CopilotSession key={identity} /> : <AssistantSession key={identity} />;
}
