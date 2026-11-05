import { api, session } from "../api.js";
import { createIdCard, schoolEmailOf, STUDENT_CODE } from "../id-card.js";
import { startPresence } from "../presence.js";
import { clearErrors, handleFormError, hideAlert, readForm, setBusy, showAlertWithLink } from "../ui.js";

const form = document.getElementById("register-form");
const alertBox = document.getElementById("alert");
const submit = form.querySelector('button[type="submit"]');
const card = createIdCard(document.querySelector("[data-id-card]"));

if (session.isLoggedIn) {
  window.location.replace("/home.html");
}

startPresence();

function syncCard() {
  const code = form.studentCode.value;
  form.email.value = STUDENT_CODE.test(code.trim()) ? schoolEmailOf(code) : "";
  card.update({ code, fullName: form.fullName.value });
}

form.studentCode.addEventListener("input", syncCard);
form.fullName.addEventListener("input", syncCard);
syncCard();
form.studentCode.focus();

form.addEventListener("submit", async (event) => {
  event.preventDefault();
  clearErrors(form);
  hideAlert(alertBox);

  const values = readForm(form);
  setBusy(submit, true, "Đang tạo tài khoản...");
  try {
    const result = await api("/api/auth/register", { method: "POST", body: values, auth: false });
    window.location.href = `/verify-email.html?email=${encodeURIComponent(result.email)}&sent=1`;
  } catch (error) {
    if (error.status === 503 && STUDENT_CODE.test(values.studentCode)) {
      // Tài khoản đã tạo (PENDING) nhưng gửi mail lỗi -> sang trang xác thực để gửi lại mã
      const email = encodeURIComponent(schoolEmailOf(values.studentCode));
      showAlertWithLink(alertBox, "info",
        "Đã tạo tài khoản nhưng chưa gửi được email xác thực.",
        "Sang trang xác thực để gửi lại mã", `/verify-email.html?email=${email}`);
    } else {
      handleFormError(form, alertBox, error);
    }
    setBusy(submit, false);
  }
});
