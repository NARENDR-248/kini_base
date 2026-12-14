import { useCallback, useEffect, useState } from "react";
import { describeRequestError } from "@shared/services/requestErrors";

/**
 * Loads data for one Interview Coach screen. `load` must be memoised (useCallback); when it changes the
 * screen goes back to "loading" and loads again. Errors keep the server's code (e.g. SESSION_NOT_COMPLETED).
 */
export function useInterviewData(load) {
  const [state, setState] = useState({ status: "loading", data: null, error: null, load, attempt: 0 });
  const [attempt, setAttempt] = useState(0);

  // A new request (different loader or a retry) resets the screen during render, not in an effect.
  if (state.load !== load || state.attempt !== attempt) {
    setState({ status: "loading", data: state.load === load ? state.data : null, error: null, load, attempt });
  }

  useEffect(() => {
    let alive = true;
    Promise.resolve().then(load).then(
      (data) => alive && setState({ status: "ready", data, error: null, load, attempt }),
      (error) => alive && setState({ status: "error", data: null, error: describeRequestError(error, "We couldn't load this page."), load, attempt }),
    );
    return () => {
      alive = false;
    };
  }, [load, attempt]);

  const reload = useCallback(() => setAttempt((a) => a + 1), []);
  const setData = useCallback((update) => setState((s) => ({ ...s, data: typeof update === "function" ? update(s.data) : update })), []);

  return { ...state, reload, setData };
}

export default useInterviewData;
