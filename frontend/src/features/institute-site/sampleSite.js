/**
 * Sample content for previewing institute website templates (registration and thumbnails).
 * The institute is fictional and every template says "sample content" around it. A live institute
 * site uses the same shape, filled from that institute's own profile, courses and batches.
 */
export const SAMPLE_SITE = {
  sample: true,
  institute: {
    name: "Sai Tech Academy",
    shortName: "Sai Tech",
    tagline: "Job-ready software skills, taught by working engineers.",
    about:
      "Sai Tech Academy has trained developers in Hyderabad since 2016. Small batches, a mentor for every learner, and projects you can show in an interview.",
    city: "Hyderabad",
    address: "2nd floor, Plot 14, Madhapur, Hyderabad 500081",
    phone: "+91 98765 43210",
    email: "admissions@saitech.example",
    founded: 2016,
    logoUrl: null,
  },
  highlights: [
    { title: "Small batches", text: "At most 25 learners in a batch, so every question gets an answer." },
    { title: "Mentor for every learner", text: "Weekly one-to-one reviews of your code and progress." },
    { title: "Real projects", text: "Build and deploy three projects you can show employers." },
    { title: "Weekend and evening batches", text: "Learn around college or a full-time job." },
  ],
  courses: [
    { id: 1, title: "Full Stack .NET", category: "Web development", level: "Beginner to job-ready", duration: "24 weeks", mode: "Classroom + online", fee: 14999 },
    { id: 2, title: "AWS & DevOps", category: "Cloud", level: "Intermediate", duration: "16 weeks", mode: "Online", fee: 12499 },
    { id: 3, title: "React Mastery", category: "Frontend", level: "Intermediate", duration: "10 weeks", mode: "Online", fee: 8999 },
    { id: 4, title: "Python Full Stack", category: "Web development", level: "Beginner", duration: "20 weeks", mode: "Classroom", fee: 11999 },
    { id: 5, title: "Data Analytics with SQL", category: "Data", level: "Beginner", duration: "12 weeks", mode: "Classroom + online", fee: 9999 },
    { id: 6, title: "Java & Spring Boot", category: "Backend", level: "Beginner to job-ready", duration: "22 weeks", mode: "Classroom", fee: 13999 },
  ],
  batches: [
    { id: 11, course: "Full Stack .NET", start: "2026-12-07", timing: "Mon–Fri · 7:00–9:00 PM", mode: "Online", seatsLeft: 6 },
    { id: 12, course: "AWS & DevOps", start: "2026-12-12", timing: "Sat–Sun · 10:00 AM–1:00 PM", mode: "Online", seatsLeft: 11 },
    { id: 13, course: "Python Full Stack", start: "2026-12-14", timing: "Mon–Fri · 9:00–11:00 AM", mode: "Classroom", seatsLeft: 4 },
    { id: 14, course: "React Mastery", start: "2027-01-04", timing: "Tue & Thu · 7:30–9:30 PM", mode: "Online", seatsLeft: 18 },
  ],
  mentors: [
    { name: "Ravi Shankar", role: ".NET & Azure", experience: "11 years building banking systems" },
    { name: "Meera Iyer", role: "Cloud & DevOps", experience: "8 years running production on AWS" },
    { name: "Arjun Patel", role: "Frontend", experience: "7 years shipping React apps" },
  ],
  // No sample testimonials: quotes are never invented, so templates show this section only for real ones.
  testimonials: [],
  admissions: [
    { title: "Choose a course", text: "Pick a course and an upcoming batch that fits your time." },
    { title: "Apply and pay", text: "Apply online and pay the fee by UPI. No account needed to apply." },
    { title: "Get confirmed", text: "We verify your payment and send your login for the student portal." },
  ],
};
