import { api, homePath, requireLogin, session } from "../api.js";
import { initSharedPageShell } from "../admin-shell.js";
import { clearErrors, handleFormError, hideAlert, readForm, setBusy, showAlert } from "../ui.js";

if (requireLogin()) {
  initSharedPageShell();

  const form = document.getElementById("change-form");
  const alertBox = document.getElementById("alert");
  const submit = form.querySelector('button[type="submit"]');
  const mustChange = Boolean(session.user?.mustChangePassword);

  if (mustChange) {
    // BR-05: đang dùng mật khẩu tạm -> chưa cho quay về trang chính
    showAlert(alertBox, "info",
      "Bạn đang dùng mật khẩu tạm do quản trị viên cấp. Hãy đặt mật khẩu của riêng bạn để tiếp tục.");
    document.getElementById("back-link").hidden = true;
  }
  form.currentPassword.focus();

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    clearErrors(form);
    hideAlert(alertBox);

    setBusy(submit, true, "Đang đổi mật khẩu...");
    try {
      const result = await api("/api/auth/change-password", { method: "POST", body: readForm(form) });
      session.setUser(await api("/api/auth/me")); // cập nhật mustChangePassword = false
      form.reset();
      if (mustChange) {
        window.location.href = homePath();
        return;
      }
      showAlert(alertBox, "success", result.message);
    } catch (error) {
      handleFormError(form, alertBox, error);
    }
    setBusy(submit, false);
  });
}
