import { createAsyncThunk, createSlice } from "@reduxjs/toolkit";
import { careerProfileService } from "@shared/services/careerProfileService";
import { describeRequestError } from "@shared/services/requestErrors";

// AI Career Intelligence (Phase 1): the signed-in student's career profile and its completion.
// Saving sends the whole profile: POST the first time, PUT after that.

const failure = (error, fallback) => {
  const { message, fieldErrors, code, status } = describeRequestError(error, fallback);
  return { message, fieldErrors, code: code ?? null, status: status ?? null };
};

export const loadCareerProfile = createAsyncThunk("careerProfile/load", async (_, { rejectWithValue }) => {
  try {
    const [profile, completion] = await Promise.all([careerProfileService.get(), careerProfileService.completion()]);
    return { profile, completion };
  } catch (error) {
    return rejectWithValue(failure(error, "Couldn't load your career profile."));
  }
});

export const saveCareerProfile = createAsyncThunk("careerProfile/save", async (input, { getState, rejectWithValue }) => {
  try {
    const exists = Boolean(getState().careerProfile.profile);
    const profile = exists ? await careerProfileService.update(input) : await careerProfileService.create(input);
    const completion = await careerProfileService.completion();
    return { profile, completion, created: !exists };
  } catch (error) {
    return rejectWithValue(failure(error, "Couldn't save your career profile."));
  }
});

const initialState = {
  profile: null,
  completion: null,
  status: "idle", // idle | loading | ready | error
  error: null,
  saving: false,
};

const careerProfileSlice = createSlice({
  name: "careerProfile",
  initialState,
  reducers: {
    resetCareerProfile: () => initialState,
  },
  extraReducers: (builder) => {
    builder
      .addCase(loadCareerProfile.pending, (state) => {
        state.status = "loading";
        state.error = null;
      })
      .addCase(loadCareerProfile.fulfilled, (state, { payload }) => {
        state.status = "ready";
        state.profile = payload.profile;
        state.completion = payload.completion;
      })
      .addCase(loadCareerProfile.rejected, (state, { payload, error }) => {
        state.status = "error";
        state.error = payload ?? { message: error.message, fieldErrors: {} };
      })
      .addCase(saveCareerProfile.pending, (state) => {
        state.saving = true;
      })
      .addCase(saveCareerProfile.fulfilled, (state, { payload }) => {
        state.saving = false;
        state.profile = payload.profile;
        state.completion = payload.completion;
      })
      .addCase(saveCareerProfile.rejected, (state) => {
        state.saving = false;
      });
  },
});

export const { resetCareerProfile } = careerProfileSlice.actions;
export const selectCareerProfile = (state) => state.careerProfile;
export default careerProfileSlice.reducer;
