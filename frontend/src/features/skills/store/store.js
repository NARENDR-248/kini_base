import { configureStore } from "@reduxjs/toolkit";
import skillReducer from "./skillSlice";
import careerProfileReducer from "@features/career-intelligence/store/careerProfileSlice";

export const store = configureStore({
  reducer: {
    skills: skillReducer,
    careerProfile: careerProfileReducer,
  },
});

export default store;
