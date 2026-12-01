import { api, requireLogin } from "../api.js";
import { initSharedPageShell } from "../admin-shell.js";
import { setFact } from "../profile-format.js";
import { clearErrors, handleFormError, hideAlert, readForm, setBusy, showAlert } from "../ui.js";

if (requireLogin()) {
  const isAdminWorkspace = initSharedPageShell();

  const form = document.getElementById("profile-form");
  if (isAdminWorkspace) form.closest(".panel")?.classList.remove("panel-narrow");
  const alertBox = document.getElementById("alert");
  const submit = form.querySelector('button[type="submit"]');
  const classHint = document.getElementById("className-hint");
  // Không dùng form.className: đó là thuộc tính "class" của thẻ <form>, không phải ô nhập tên className
  const classInput = document.getElementById("className");
  let isStudent = false;

  function fill(profile) {
    isStudent = Boolean(profile.student);
    for (const el of document.querySelectorAll("[data-student-only]")) {
      el.hidden = !isStudent;
    }

    setFact("pf-userId", profile.userId);
    setFact("pf-fullName", profile.fullName);
    setFact("pf-email", profile.email);

    form.dateOfBirth.value = profile.dateOfBirth ?? "";
    form.gender.value = profile.gender ?? "";
    form.phone.value = profile.phone ?? "";

    if (isStudent) {
      setFact("pf-major", profile.student.major);
      setFact("pf-cohort", profile.student.cohort);
      classInput.value = profile.student.className ?? "";
      classHint.textContent =
        `Lớp theo mã sinh viên là ${profile.student.defaultClassName}. Chỉ sửa khi bạn chuyển lớp (VD chia chuyên ngành), ` +
        `lớp mới phải thuộc khóa ${profile.student.cohort}. Để trống để quay về lớp ${profile.student.defaultClassName}.`;
    }
  }

  // Ô số điện thoại chỉ nhận chữ số
  form.phone.addEventListener("input", () => {
    form.phone.value = form.phone.value.replace(/\D/g, "").slice(0, 10);
  });

  try {
    fill(await api("/api/profile"));
  } catch (error) {
    showAlert(alertBox, "error", error.message);
  }

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    clearErrors(form);
    hideAlert(alertBox);

    const values = readForm(form);
    // PUT thay toàn bộ -> luôn gửi đủ các trường đang hiển thị; ô trống gửi null
    const body = {
      dateOfBirth: values.dateOfBirth || null,
      gender: values.gender || null,
      phone: values.phone || null,
      className: isStudent ? values.className || null : null,
    };

    setBusy(submit, true, "Đang lưu...");
    try {
      fill(await api("/api/profile", { method: "PUT", body }));
      showAlert(alertBox, "success", "Đã lưu hồ sơ.");
    } catch (error) {
      if (error.status === 422 && /lớp/i.test(error.message)) {
        // Lỗi khóa của lớp: hiện ngay dưới ô Lớp hành chính
        classInput.setAttribute("aria-invalid", "true");
        document.getElementById("className-error").textContent = error.message;
        classInput.focus();
      } else {
        handleFormError(form, alertBox, error);
      }
    }
    setBusy(submit, false);
  });
}
