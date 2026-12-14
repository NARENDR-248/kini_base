import { useCallback, useMemo, useState } from "react";
import { useDispatch, useSelector } from "react-redux";
import { toast } from "sonner";
import { loadCareerProfile, saveCareerProfile, selectCareerProfile } from "../store/careerProfileSlice";
import { errorsFor, toDraft, toInput, validateProfile } from "../utils/careerProfile";

/** The loaded career profile and completion (loaded by CareerLayout). */
export const useCareerProfile = () => {
  const dispatch = useDispatch();
  const state = useSelector(selectCareerProfile);
  const reload = useCallback(() => dispatch(loadCareerProfile()), [dispatch]);
  return { ...state, reload };
};

/**
 * A form over part of the profile. `fields` are the top-level keys this screen edits; only their
 * errors block saving here. Saving sends the whole profile (PUT replaces it): the other sections go
 * back exactly as they were saved.
 */
export const useCareerForm = (fields) => {
  const dispatch = useDispatch();
  const { profile, saving } = useSelector(selectCareerProfile);
  const saved = useMemo(() => toDraft(profile), [profile]);
  const fieldsKey = fields.join("|");

  const [base, setBase] = useState(saved);
  const [draft, setDraft] = useState(saved);
  const [submitted, setSubmitted] = useState(false);
  const [serverErrors, setServerErrors] = useState({});

  // A new profile from the server (after a save or a reload) becomes the form's starting point.
  if (base !== saved) {
    setBase(saved);
    setDraft(saved);
    setSubmitted(false);
    setServerErrors({});
  }

  // Errors show after the first save attempt and follow the student's edits from then on.
  const errors = useMemo(
    () => (submitted ? { ...serverErrors, ...errorsFor(validateProfile(draft), fieldsKey.split("|")) } : serverErrors),
    [submitted, serverErrors, draft, fieldsKey],
  );

  const dirty = useMemo(
    () => fieldsKey.split("|").some((f) => JSON.stringify(draft[f]) !== JSON.stringify(saved[f])),
    [draft, saved, fieldsKey],
  );

  const update = useCallback((patch) => {
    setServerErrors({});
    setDraft((d) => ({ ...d, ...(typeof patch === "function" ? patch(d) : patch) }));
  }, []);

  const discard = useCallback(() => {
    setDraft(saved);
    setSubmitted(false);
    setServerErrors({});
  }, [saved]);

  const save = useCallback(async () => {
    setSubmitted(true);
    const own = errorsFor(validateProfile(draft), fieldsKey.split("|"));
    if (Object.keys(own).length > 0) {
      toast.error("Please correct the highlighted fields.");
      return false;
    }
    const edited = Object.fromEntries(fieldsKey.split("|").map((f) => [f, draft[f]]));
    const result = await dispatch(saveCareerProfile(toInput({ ...saved, ...edited })));
    if (saveCareerProfile.fulfilled.match(result)) {
      toast.success(result.payload.created ? "Career profile created." : "Career profile saved.");
      return true;
    }
    const failure = result.payload ?? { message: "Couldn't save your career profile.", fieldErrors: {} };
    setServerErrors(failure.fieldErrors || {});
    toast.error(failure.message);
    return false;
  }, [dispatch, draft, saved, fieldsKey]);

  return { draft, update, errors, dirty, saving, save, discard };
};
