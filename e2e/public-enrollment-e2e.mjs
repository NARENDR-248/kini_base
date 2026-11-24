#!/usr/bin/env node
/**
 * End-to-end API test for the public enrollment + UPI payment workflow.
 *
 * Runs against a REAL backend + MySQL with the AddPublicEnrollmentUpiPayments
 * migration applied. Use a local or staging database — it creates real rows
 * (an enrollment, a payment, a student, a user account).
 *
 * Phase 1 (default): enroll → pay → verify → approve, plus negative checks.
 * Phase 2: after approval, copy the token from the password-setup email link
 *          (…/activate-account#token=XXXX) and run again with SETUP_TOKEN=XXXX.
 *
 * Environment (nothing is hard-coded):
 *   API_BASE_URL     default http://localhost:5148
 *   COURSE_ID        required: a public course with a fee, whose organization has a UPI ID
 *   ORG_EMAIL        organization login email (Organization Admin)
 *   ORG_PASSWORD     organization login password
 *   STUDENT_EMAIL    an inbox you can read (receives the setup link). Plus-addressing
 *                    (you+tag@gmail.com) is used for the extra rejection-path enrollment.
 *   SETUP_TOKEN      phase 2 only
 *   E2E_STATE_FILE   default: <os tmp>/kini-enrollment-e2e.json
 *
 * Usage:
 *   node e2e/public-enrollment-e2e.mjs
 *   SETUP_TOKEN=... node e2e/public-enrollment-e2e.mjs
 */
import { randomBytes, randomInt } from "node:crypto";
import { existsSync, readFileSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";

const API = (process.env.API_BASE_URL || "http://localhost:5148").replace(/\/$/, "");
const STATE_FILE = process.env.E2E_STATE_FILE || join(tmpdir(), "kini-enrollment-e2e.json");
const NGROK = /\.ngrok(-free)?\.(app|dev|io)/i.test(API) ? { "ngrok-skip-browser-warning": "true" } : {};

let passed = 0;
let failed = 0;

function check(name, condition, detail = "") {
  if (condition) {
    passed += 1;
    console.log(`  ✓ ${name}`);
  } else {
    failed += 1;
    console.log(`  ✗ ${name}${detail ? `\n      ${detail}` : ""}`);
  }
  return condition;
}

function required(name) {
  const value = process.env[name];
  if (!value) {
    console.error(`Missing environment variable ${name}. See the header of this script.`);
    process.exit(2);
  }
  return value;
}

async function call(method, path, { body, form, headers = {}, jwt, token, raw = false } = {}) {
  const init = { method, headers: { Accept: "application/json", ...NGROK, ...headers } };
  if (jwt) init.headers.Authorization = `Bearer ${jwt}`;
  if (token !== undefined) init.headers["X-Enrollment-Token"] = token;
  if (form) init.body = form;
  else if (body !== undefined) {
    init.headers["Content-Type"] = "application/json";
    init.body = JSON.stringify(body);
  }
  const response = await fetch(`${API}${path}`, init);
  if (raw) return { status: response.status, headers: response.headers, bytes: (await response.arrayBuffer()).byteLength };
  const text = await response.text();
  let data = null;
  try { data = text ? JSON.parse(text) : null; } catch { data = text; }
  // Standard envelope { success, message, data[, pagination] }: expose data directly.
  if (data && typeof data === "object" && "success" in data && "data" in data) {
    return { status: response.status, data: data.data, body: data };
  }
  return { status: response.status, data, body: data };
}

/** A valid 1x1 PNG followed by random bytes, so every screenshot hash is unique. */
function uniquePng() {
  const png = Buffer.from(
    "89504E470D0A1A0A0000000D49484452000000010000000108060000001F15C4890000000D4944415478DA63F8FFFF3F0005FE02FEA7D6A4B70000000049454E44AE426082",
    "hex",
  );
  return new Blob([Buffer.concat([png, randomBytes(32)])], { type: "image/png" });
}

const randomUtr = () => String(randomInt(100000, 999999)) + String(randomInt(100000, 999999));
const today = () => new Date().toISOString().slice(0, 10);
const plusAddress = (email, tag) => email.replace("@", `+${tag}@`);

function proofForm({ utr, file = uniquePng(), date = today() }) {
  const form = new FormData();
  form.append("utrNumber", utr);
  form.append("paymentDate", date);
  form.append("screenshot", file, "proof.png");
  return form;
}

async function orgLogin() {
  const res = await call("POST", "/api/v1/organization/login", {
    body: { email: required("ORG_EMAIL"), password: required("ORG_PASSWORD") },
  });
  if (!check("organization login", res.status === 200 && res.data?.token, `HTTP ${res.status}`)) process.exit(1);
  return res.data.token;
}

async function enroll(course, batchId, email) {
  return call("POST", "/api/v1/public/enrollments", {
    body: {
      courseId: course.courseId,
      batchId,
      firstName: "E2E",
      lastName: "Student",
      email,
      phone: `9${randomInt(100000000, 999999999)}`,
      highestQualification: "Bachelor's Degree",
    },
  });
}

// =====================================================================
// PHASE 1
// =====================================================================
async function phaseOne() {
  const courseId = required("COURSE_ID");
  const studentEmail = required("STUDENT_EMAIL");

  console.log(`\nAPI ${API}\n\n1. Public course + enrollment (no login)`);
  const courseRes = await call("GET", `/api/v1/courses/public/${courseId}`);
  if (!check("public course detail loads anonymously", courseRes.status === 200, `HTTP ${courseRes.status} ${JSON.stringify(courseRes.data)}`)) process.exit(1);
  const course = courseRes.data;
  check("course has a fee", Number(course.price) > 0, `price=${course.price}`);
  const batchId = course.openBatches?.[0]?.batchId ?? null;
  console.log(`     course "${course.courseName}" · ₹${course.price} · org "${course.organizationName}" · batch ${batchId ?? "(none)"}`);

  const bad = await call("POST", "/api/v1/public/enrollments", { body: { courseId: course.courseId, firstName: "", email: "nope", phone: "123" } });
  check("invalid details are rejected with 400", bad.status === 400, `HTTP ${bad.status}`);

  // A second student's enrollment, used to prove tokens are per-enrollment.
  const other = await enroll(course, batchId, plusAddress(studentEmail, `other${Date.now()}`));
  const created = await enroll(course, batchId, studentEmail);
  if (!check("enrollment created without login (201)", created.status === 201 && created.data?.accessToken,
    `HTTP ${created.status} ${JSON.stringify(created.data)}`)) process.exit(1);
  const { enrollmentId, accessToken, enrollmentNumber } = created.data;
  console.log(`     enrollment ${enrollmentNumber} (#${enrollmentId})`);

  const duplicate = await enroll(course, batchId, studentEmail);
  check("second enrollment for same course+email is blocked (409)", duplicate.status === 409 && duplicate.data?.code === "ENROLLMENT_IN_PROGRESS", `HTTP ${duplicate.status} ${duplicate.data?.code}`);

  console.log("\n2. Enrollment token security");
  const noToken = await call("GET", `/api/v1/public/enrollments/${enrollmentId}/status`);
  check("status without token → 401", noToken.status === 401, `HTTP ${noToken.status}`);
  const wrongToken = await call("GET", `/api/v1/public/enrollments/${enrollmentId}/status`, { token: "x".repeat(43) });
  check("status with wrong token → 404", wrongToken.status === 404, `HTTP ${wrongToken.status}`);
  if (other.status === 201) {
    const crossToken = await call("GET", `/api/v1/public/enrollments/${enrollmentId}/status`, { token: other.data.accessToken });
    check("another student's token cannot open this enrollment → 404", crossToken.status === 404, `HTTP ${crossToken.status}`);
  }

  console.log("\n3. UPI payment page");
  const pay = await call("GET", `/api/v1/public/enrollments/${enrollmentId}/payment`, { token: accessToken });
  check("payment details load with token", pay.status === 200, `HTTP ${pay.status}`);
  check("payment reference is the enrollment number", pay.data?.paymentReference === enrollmentNumber, pay.data?.paymentReference);
  check("QR payload carries tr= reference", String(pay.data?.qrPayload).includes(`tr=${enrollmentNumber}`), pay.data?.qrPayload);
  const details = await call("GET", `/api/v1/public/enrollments/${enrollmentId}`, { token: accessToken });
  check("enrollment details load with token", details.status === 200 && details.data?.student?.email, `HTTP ${details.status}`);
  const detailsNoToken = await call("GET", `/api/v1/public/enrollments/${enrollmentId}`);
  check("enrollment details without token → 401", detailsNoToken.status === 401, `HTTP ${detailsNoToken.status}`);
  check("fee comes from the course (server-side)", Number(pay.data?.feeAmount) === Number(course.price), `fee=${pay.data?.feeAmount} price=${course.price}`);
  check("organization matches the course", pay.data?.organizationName === course.organizationName);
  if (!check("organization UPI is configured", pay.data?.upiConfigured === true, "Set it on Organization → UPI Settings first.")) process.exit(1);
  check("UPI link carries the server amount", String(pay.data?.upiPaymentUri).includes(`am=${Number(course.price).toFixed(2)}`), pay.data?.upiPaymentUri);
  if (pay.data?.hasQrImage) {
    const qr = await call("GET", `/api/v1/public/enrollments/${enrollmentId}/payment/qr`, { token: accessToken, raw: true });
    check("QR image served only with token", qr.status === 200 && /^image\//.test(qr.headers.get("content-type") || ""), `HTTP ${qr.status}`);
  } else {
    console.log("     (no QR image uploaded — skipped QR check)");
  }

  console.log("\n4. Payment proof");
  const fake = new FormData();
  fake.append("utrNumber", randomUtr());
  fake.append("paymentDate", today());
  fake.append("screenshot", new Blob(["<script>alert(1)</script>"], { type: "image/png" }), "evil.png");
  const fakeRes = await call("POST", `/api/v1/public/enrollments/${enrollmentId}/payments`, { token: accessToken, form: fake });
  check("non-image file disguised as PNG → 400", fakeRes.status === 400, `HTTP ${fakeRes.status}`);

  const utr = randomUtr();
  const submit = await call("POST", `/api/v1/public/enrollments/${enrollmentId}/payments`, { token: accessToken, form: proofForm({ utr }) });
  check("UTR + screenshot submitted (201)", submit.status === 201 && submit.data?.stage === "PaymentSubmitted", `HTTP ${submit.status} ${JSON.stringify(submit.data)}`);
  check("submission does NOT verify the payment", submit.data?.paymentStatus === "PendingVerification" && submit.data?.enrollmentStatus === "PendingPayment");
  check("next action is to wait for verification", submit.data?.nextAction === "WaitForVerification", submit.data?.nextAction);

  const again = await call("POST", `/api/v1/public/enrollments/${enrollmentId}/payments`, { token: accessToken, form: proofForm({ utr: randomUtr() }) });
  check("duplicate submission blocked (409)", again.status === 409, `HTTP ${again.status} ${again.data?.code}`);

  console.log("\n5. Organization payment verification");
  const anon = await call("GET", "/api/v1/organization/payments");
  check("payment list requires login (401)", anon.status === 401, `HTTP ${anon.status}`);

  const jwt = await orgLogin();

  const early = await call("POST", `/api/v1/organization/enrollments/${enrollmentId}/approve`, { jwt, body: {} });
  check("approval before verification is refused (409)", early.status === 409 && early.data?.code === "PAYMENT_NOT_VERIFIED", `HTTP ${early.status} ${early.data?.code}`);

  const list = await call("GET", `/api/v1/organization/payments?search=${utr}`, { jwt });
  const payment = list.data?.find((p) => p.utrNumber === utr);
  if (!check("pending payment listed for the organization", list.status === 200 && payment, `HTTP ${list.status}`)) process.exit(1);
  check("list has pagination", typeof list.body?.pagination?.totalRecords === "number");
  const pendingList = await call("GET", "/api/v1/organization/payments/pending", { jwt });
  check("pending endpoint lists it", pendingList.status === 200 && pendingList.data?.some((p) => p.paymentId === payment.paymentId), `HTTP ${pendingList.status}`);
  const one = await call("GET", `/api/v1/organization/payments/${payment.paymentId}`, { jwt });
  check("payment detail endpoint", one.status === 200 && one.data?.utrNumber === utr, `HTTP ${one.status}`);
  check("listed amount = course fee", Number(payment.amount) === Number(course.price));

  const shot = await call("GET", payment.screenshotUrl, { jwt, raw: true });
  check("screenshot preview requires JWT and returns an image", shot.status === 200 && /^image\//.test(shot.headers.get("content-type") || ""), `HTTP ${shot.status}`);
  const shotAnon = await call("GET", payment.screenshotUrl, { raw: true });
  check("screenshot not reachable anonymously (401)", shotAnon.status === 401, `HTTP ${shotAnon.status}`);

  const unconfirmed = await call("POST", `/api/v1/organization/payments/${payment.paymentId}/verify`, { jwt, body: {} });
  check("verify without bank-check confirmation → 400", unconfirmed.status === 400, `HTTP ${unconfirmed.status}`);

  const verify = await call("PUT", `/api/v1/organization/payments/${payment.paymentId}/verify`, {
    jwt, body: { confirmBankTransactionChecked: true, note: "E2E test" },
  });
  check("payment verified", verify.status === 200 && verify.data?.status === "Verified", `HTTP ${verify.status} ${JSON.stringify(verify.data)}`);

  const afterVerify = await call("GET", `/api/v1/public/enrollments/${enrollmentId}/status`, { token: accessToken });
  check("student sees PaymentVerified / PendingApproval", afterVerify.data?.stage === "PaymentVerified" && afterVerify.data?.enrollmentStatus === "PendingApproval");

  console.log("\n6. Rejection path (separate enrollment)");
  const rejectEmail = plusAddress(studentEmail, `reject${Date.now()}`);
  const r = await enroll(course, batchId, rejectEmail);
  if (r.status === 201) {
    const rUtr = randomUtr();
    await call("POST", `/api/v1/public/enrollments/${r.data.enrollmentId}/payments`, { token: r.data.accessToken, form: proofForm({ utr: rUtr }) });
    const rList = await call("GET", `/api/v1/organization/payments?search=${rUtr}`, { jwt });
    const rPay = rList.data?.[0];
    const noReason = await call("POST", `/api/v1/organization/payments/${rPay?.paymentId}/reject`, { jwt, body: { reason: "" } });
    check("reject without reason → 400", noReason.status === 400, `HTTP ${noReason.status}`);
    const rej = await call("POST", `/api/v1/organization/payments/${rPay?.paymentId}/reject`, { jwt, body: { reason: "E2E: no matching transaction" } });
    check("payment rejected", rej.status === 200 && rej.data?.status === "Rejected", `HTTP ${rej.status}`);
    const rStatus = await call("GET", `/api/v1/public/enrollments/${r.data.enrollmentId}/status`, { token: r.data.accessToken });
    check("student sees PaymentRejected with reason and can resubmit",
      rStatus.data?.stage === "PaymentRejected" && rStatus.data?.enrollmentStatus === "PendingPayment" && rStatus.data?.canSubmitPayment && rStatus.data?.paymentRejectionReason);
    const sameUtr = await call("POST", `/api/v1/public/enrollments/${r.data.enrollmentId}/payments`, { token: r.data.accessToken, form: proofForm({ utr: rUtr }) });
    check("a rejected UTR cannot be reused (409 DUPLICATE_UTR)", sameUtr.status === 409 && sameUtr.data?.code === "DUPLICATE_UTR", `HTTP ${sameUtr.status} ${sameUtr.data?.code}`);
    const resubmit = await call("POST", `/api/v1/public/enrollments/${r.data.enrollmentId}/payments`, { token: r.data.accessToken, form: proofForm({ utr: randomUtr() }) });
    check("resubmission with a new UTR allowed after rejection", resubmit.status === 201, `HTTP ${resubmit.status} ${resubmit.data?.code}`);
  } else {
    console.log(`     skipped: could not create the second enrollment (HTTP ${r.status} ${r.data?.code})`);
  }

  console.log("\n7. Enrollment approval + account provisioning");
  const approvals = await call("GET", "/api/v1/organization/enrollments", { jwt });
  const item = approvals.data?.find((a) => a.enrollmentId === enrollmentId);
  check("verified enrollment appears in approval queue", approvals.status === 200 && item, `HTTP ${approvals.status}`);

  const approve = await call("PUT", `/api/v1/organization/enrollments/${enrollmentId}/approve`, {
    jwt, body: item?.batchId ? {} : (batchId ? { batchId } : {}),
  });
  check("enrollment approved", approve.status === 200 && approve.data?.enrollmentStatus === "Approved", `HTTP ${approve.status} ${JSON.stringify(approve.data)}`);
  check("account provisioned (PendingSetup, or Active if an account already existed)",
    ["PendingSetup", "Active"].includes(approve.data?.accountStatus));
  check("setup email sent (check SMTP settings if not)", approve.data?.setupEmailSent === true || approve.data?.linkedExistingAccount === true, approve.data?.message);

  const approveAgain = await call("POST", `/api/v1/organization/enrollments/${enrollmentId}/approve`, { jwt, body: {} });
  check("repeat approval is idempotent", approveAgain.status === 200 && approveAgain.data?.alreadyApproved === true, `HTTP ${approveAgain.status}`);

  const history = await call("GET", `/api/v1/organization/enrollments/${enrollmentId}/history`, { jwt });
  check("status history recorded", Array.isArray(history.data) && history.data.some((h) => h.action.startsWith("Approved")));

  const finalStatus = await call("GET", `/api/v1/public/enrollments/${enrollmentId}/status`, { token: accessToken });
  check("student sees EnrollmentApproved (check email)", ["EnrollmentApproved", "AccountActive"].includes(finalStatus.data?.stage), finalStatus.data?.stage);

  writeFileSync(STATE_FILE, JSON.stringify({ enrollmentId, accessToken, courseId: course.courseId, studentEmail }, null, 2));
  console.log(`\nState saved to ${STATE_FILE}.`);
  console.log("Next: open the password setup email, copy the value after '#token=' and run:");
  console.log("  SETUP_TOKEN=<token> node e2e/public-enrollment-e2e.mjs");
}

// =====================================================================
// PHASE 2
// =====================================================================
async function phaseTwo(setupToken) {
  if (!existsSync(STATE_FILE)) {
    console.error(`No state file at ${STATE_FILE}. Run phase 1 first.`);
    process.exit(2);
  }
  const state = JSON.parse(readFileSync(STATE_FILE, "utf8"));
  const password = `E2e@${randomBytes(6).toString("hex")}`;

  console.log(`\nAPI ${API}\n\n8. Password setup`);
  const before = await call("POST", "/api/Auth/login", { body: { identifier: state.studentEmail, password } });
  check("student cannot log in before setting a password", before.status === 401, `HTTP ${before.status}`);

  const inspect = await call("POST", "/api/v1/public/password-setup/inspect", { body: { token: setupToken } });
  check("setup link is valid", inspect.status === 200, `HTTP ${inspect.status} ${JSON.stringify(inspect.data)}`);

  const weak = await call("POST", "/api/v1/public/password-setup/complete", { body: { token: setupToken, password: "weak", confirmPassword: "weak" } });
  check("weak password rejected", weak.status === 400, `HTTP ${weak.status}`);

  const complete = await call("POST", "/api/v1/public/password-setup/complete", { body: { token: setupToken, password, confirmPassword: password } });
  check("password set", complete.status === 200, `HTTP ${complete.status} ${JSON.stringify(complete.data)}`);

  const reuse = await call("POST", "/api/v1/public/password-setup/complete", { body: { token: setupToken, password, confirmPassword: password } });
  check("setup link is single-use (409)", reuse.status === 409, `HTTP ${reuse.status}`);

  console.log("\n9. Existing student login + dashboard");
  const login = await call("POST", "/api/Auth/login", { body: { identifier: state.studentEmail, password } });
  check("existing student login works", login.status === 200 && login.data?.token && login.data?.role === "Student", `HTTP ${login.status} ${login.data?.message}`);

  const courses = await call("GET", "/api/v1/student/courses", { jwt: login.data?.token });
  const ids = (courses.data?.courses ?? []).map((c) => c.courseId);
  check("approved course appears in the student's courses", courses.status === 200 && ids.includes(Number(state.courseId)), `HTTP ${courses.status} courses=${JSON.stringify(ids)}`);

  const mine = await call("GET", "/api/v1/student/enrollments/approved", { jwt: login.data?.token });
  check("student approved enrollments include it with course access",
    mine.status === 200 && mine.data?.some((e) => e.enrollmentId === Number(state.enrollmentId) && e.courseAccess === true),
    `HTTP ${mine.status} ${JSON.stringify(mine.data)}`);
  const history = await call("GET", `/api/v1/student/enrollments/${state.enrollmentId}/payment-history`, { jwt: login.data?.token });
  check("student payment history", history.status === 200 && Array.isArray(history.data) && history.data.length > 0, `HTTP ${history.status}`);

  const anonCourses = await call("GET", "/api/v1/student/courses");
  check("course content requires student login (401)", anonCourses.status === 401, `HTTP ${anonCourses.status}`);

  const status = await call("GET", `/api/v1/public/enrollments/${state.enrollmentId}/status`, { token: state.accessToken });
  check("public status shows AccountActive", status.data?.stage === "AccountActive", status.data?.stage);

  console.log(`\nTest student password for manual UI checks (local test account only): ${password}`);
}

const setupToken = process.env.SETUP_TOKEN;
(setupToken ? phaseTwo(setupToken) : phaseOne())
  .catch((error) => {
    failed += 1;
    console.error(`\nUnexpected error: ${error.message}`);
    if (error.message === "fetch failed") console.error(`Could not reach ${API} (${error.cause?.code ?? "network error"}). Is the backend running?`);
  })
  .finally(() => {
    console.log(`\n${passed} passed, ${failed} failed`);
    process.exitCode = failed ? 1 : 0;
  });
