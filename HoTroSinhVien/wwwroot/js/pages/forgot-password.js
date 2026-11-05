import { api, session } from "../api.js";
import { createIdCard } from "../id-card.js";
import { startPresence } from "../presence.js";
import { clearErrors, handleFormError, hideAlert, readForm, setBusy, showAlert } from "../ui.js";

const requestForm = document.getElementById("request-form");
const resetForm = document.getElementById("reset-form");
const alertBox = document.getElementById("alert");
const lead = document.getElementById("lead");
const card = createIdCard(document.querySelector("[data-id-card]"));

startPresence();

const requestEmail = document.getElementById("request-email");
requestEmail.addEventListener("input", () => card.update({ code: requestEmail.value.split("@")[0] }));
card.update();
requestEmail.focus();

function showStep(step) {
  requestForm.hidden = step !== "request";
  resetForm.hidden = step !== "reset";
  lead.textContent = step === "request"
    ? "Nhập email trường. Chúng tôi sẽ gửi mã 6 số để bạn đặt mật khẩu mới."
    : `Nhập mã 6 số đã gửi tới ${resetForm.email.value} và mật khẩu mới.`;
}

// Bước 1: xin mã
requestForm.addEventListener("submit", async (event) => {
  event.preventDefault();
  clearErrors(requestForm);
  hideAlert(alertBox);

  const submit = requestForm.querySelector('button[type="submit"]');
  const values = readForm(requestForm);
  setBusy(submit, true, "Đang gửi mã...");
  try {
    const result = await api("/api/auth/forgot-password", { method: "POST", body: values, auth: false });
    resetForm.email.value = values.email;
    showStep("reset");
    showAlert(alertBox, "success", result.message);
    resetForm.code.focus();
  } catch (error) {
    handleFormError(requestForm, alertBox, error);
  } finally {
    setBusy(submit, false);
  }
});

resetForm.code.addEventListener("input", () => {
  resetForm.code.value = resetForm.code.value.replace(/\D/g, "").slice(0, 6);
});

// Bước 2: nhập mã + mật khẩu mới
resetForm.addEventListener("submit", async (event) => {
  event.preventDefault();
  clearErrors(resetForm);
  hideAlert(alertBox);

  const submit = resetForm.querySelector('button[type="submit"]');
  const values = readForm(resetForm);
  setBusy(submit, true, "Đang đặt mật khẩu...");
  try {
    await api("/api/auth/reset-password", { method: "POST", body: values, auth: false });
    session.clear(); // mọi phiên cũ đã bị thu hồi (BR-28)
    const userId = encodeURIComponent(values.email.split("@")[0].toUpperCase());
    window.location.href = `/index.html?reason=reset&userId=${userId}`;
  } catch (error) {
    handleFormError(resetForm, alertBox, error);
    setBusy(submit, false);
  }
});

document.getElementById("back-to-request").addEventListener("click", () => {
  hideAlert(alertBox);
  showStep("request");
  requestEmail.focus();
});
