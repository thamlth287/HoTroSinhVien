import { api, restoreSession, safeNextPath, session } from "../api.js";
import { startPresence } from "../presence.js";
import { clearErrors, handleFormError, hideAlert, readForm, setBusy, showAlert, queryParam } from "../ui.js";

const form = document.getElementById("login-form");
const alertBox = document.getElementById("alert");
const submit = form.querySelector('button[type="submit"]');

// Đã đăng nhập rồi thì vào thẳng trang chính
if (session.isLoggedIn) {
  setBusy(submit, true, "Đang kiểm tra phiên...");
  const restored = await restoreSession();
  if (restored && session.user) {
    window.location.replace(safeNextPath());
  } else {
    setBusy(submit, false);
  }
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
    if (!result?.accessToken || !result.refreshToken || !["ADMIN", "STUDENT"].includes(result.user?.role)) {
      throw new Error("Máy chủ trả về dữ liệu đăng nhập không hợp lệ.");
    }
    session.save(result);
    // BR-05: mật khẩu tạm -> phải đổi trước khi làm việc khác
    window.location.href = safeNextPath(result.user);
  } catch (error) {
    handleFormError(form, alertBox, error);
    form.password.value = "";
    setBusy(submit, false);
  }
});
