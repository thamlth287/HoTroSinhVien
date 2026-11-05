import { api, safeNextPath, session } from "../api.js";
import { createIdCard, schoolEmailOf, STUDENT_CODE } from "../id-card.js";
import { startPresence } from "../presence.js";
import { clearErrors, handleFormError, hideAlert, readForm, setBusy, showAlert, showAlertWithLink, queryParam } from "../ui.js";

const form = document.getElementById("login-form");
const alertBox = document.getElementById("alert");
const submit = form.querySelector('button[type="submit"]');
const card = createIdCard(document.querySelector("[data-id-card]"));

// Đã đăng nhập rồi thì vào thẳng trang chính
if (session.isLoggedIn) {
  window.location.replace(safeNextPath());
}

startPresence();

// Điền sẵn mã từ trang khác chuyển sang (VD sau khi xác thực email)
const prefill = queryParam("userId");
if (prefill) {
  form.userId.value = prefill;
  form.password.focus();
} else {
  form.userId.focus();
}
card.update({ code: form.userId.value });
form.userId.addEventListener("input", () => card.update({ code: form.userId.value }));

if (queryParam("reason") === "verified") {
  showAlert(alertBox, "success", "Xác thực email thành công. Mời bạn đăng nhập.");
} else if (queryParam("reason") === "reset") {
  showAlert(alertBox, "success", "Đã đặt mật khẩu mới. Mời bạn đăng nhập.");
}

form.addEventListener("submit", async (event) => {
  event.preventDefault();
  clearErrors(form);
  hideAlert(alertBox);

  const values = readForm(form);
  setBusy(submit, true, "Đang đăng nhập...");
  try {
    const result = await api("/api/auth/login", { method: "POST", body: values, auth: false });
    session.save(result);
    // BR-05: mật khẩu tạm -> phải đổi trước khi làm việc khác
    window.location.href = result.user.mustChangePassword ? "/change-password.html" : safeNextPath();
  } catch (error) {
    if (error.status === 403 && /xác thực email/i.test(error.message) && STUDENT_CODE.test(values.userId)) {
      // BR-31: chưa xác thực email -> đưa thẳng tới trang nhập mã
      const email = encodeURIComponent(schoolEmailOf(values.userId));
      showAlertWithLink(alertBox, "info", error.message, "Nhập mã xác thực", `/verify-email.html?email=${email}`);
    } else {
      handleFormError(form, alertBox, error);
    }
    form.password.value = "";
    setBusy(submit, false);
  }
});
