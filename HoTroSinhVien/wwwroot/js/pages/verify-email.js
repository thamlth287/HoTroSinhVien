import { api } from "../api.js";
import { createIdCard } from "../id-card.js";
import { startPresence } from "../presence.js";
import { clearErrors, handleFormError, hideAlert, queryParam, readForm, setBusy, showAlert } from "../ui.js";

const RESEND_COOLDOWN_SECONDS = 60;

const form = document.getElementById("verify-form");
const alertBox = document.getElementById("alert");
const submit = form.querySelector('button[type="submit"]');
const resend = document.getElementById("resend");
const card = createIdCard(document.querySelector("[data-id-card]"));

startPresence();

function syncCard() {
  card.update({ code: form.email.value.split("@")[0] });
}

form.email.value = queryParam("email") ?? "";
form.email.addEventListener("input", syncCard);
syncCard();
(form.email.value ? form.code : form.email).focus();

if (queryParam("sent") === "1") {
  showAlert(alertBox, "success", `Đã gửi mã xác thực tới ${form.email.value}. Mã có hiệu lực 15 phút.`);
}

// Chỉ cho nhập chữ số vào ô mã
form.code.addEventListener("input", () => {
  form.code.value = form.code.value.replace(/\D/g, "").slice(0, 6);
});

form.addEventListener("submit", async (event) => {
  event.preventDefault();
  clearErrors(form);
  hideAlert(alertBox);

  const values = readForm(form);
  setBusy(submit, true, "Đang xác thực...");
  try {
    await api("/api/auth/verify-email", { method: "POST", body: values, auth: false });
    const userId = encodeURIComponent(values.email.split("@")[0].toUpperCase());
    window.location.href = `/index.html?reason=verified&userId=${userId}`;
  } catch (error) {
    handleFormError(form, alertBox, error);
    setBusy(submit, false);
  }
});

function startCooldown(seconds) {
  resend.disabled = true;
  let left = seconds;
  resend.textContent = `Gửi lại mã (${left} giây)`;
  const timer = setInterval(() => {
    left -= 1;
    if (left <= 0) {
      clearInterval(timer);
      resend.disabled = false;
      resend.textContent = "Gửi lại mã";
    } else {
      resend.textContent = `Gửi lại mã (${left} giây)`;
    }
  }, 1000);
}

resend.addEventListener("click", async () => {
  clearErrors(form);
  hideAlert(alertBox);
  if (!form.email.value.trim()) {
    form.email.setAttribute("aria-invalid", "true");
    document.getElementById("email-error").textContent = "Nhập email trường trước khi gửi lại mã.";
    form.email.focus();
    return;
  }

  resend.disabled = true;
  try {
    const result = await api("/api/auth/resend-verification", {
      method: "POST", body: { email: form.email.value.trim() }, auth: false,
    });
    showAlert(alertBox, "success", result.message);
    startCooldown(RESEND_COOLDOWN_SECONDS);
    form.code.focus();
  } catch (error) {
    handleFormError(form, alertBox, error);
    resend.disabled = false;
  }
});
