// Tiện ích giao diện dùng chung. Mọi dữ liệu từ người dùng/máy chủ đều gán bằng textContent,
// KHÔNG dùng innerHTML -> không ai chèn được mã độc (XSS) vào trang.

/** Lấy giá trị các ô nhập trong form thành object { name: value }. */
export function readForm(form) {
  const values = {};
  for (const element of form.elements) {
    if (!element.name) continue;
    values[element.name] = element.type === "password" ? element.value : element.value.trim();
  }
  return values;
}

/** Xoá mọi lỗi đang hiển thị trên form. */
export function clearErrors(form) {
  for (const input of form.querySelectorAll("[aria-invalid]")) {
    input.removeAttribute("aria-invalid");
  }
  for (const message of form.querySelectorAll(".field-error")) {
    message.textContent = "";
  }
}

/**
 * Hiện lỗi 400 của API cạnh đúng ô nhập. Tên lỗi từ máy chủ ("NewPassword")
 * được so khớp không phân biệt hoa thường với name của ô nhập ("newPassword").
 * Trả về các thông báo không gắn được vào ô nào.
 */
export function showFieldErrors(form, fieldErrors) {
  const unmatched = [];
  let firstInvalid = null;

  for (const [key, messages] of Object.entries(fieldErrors || {})) {
    const name = key.replace(/^\$\./, "").toLowerCase();
    const input = [...form.elements].find((el) => el.name && el.name.toLowerCase() === name);
    const text = [].concat(messages).join(" ");
    if (!input) {
      unmatched.push(text);
      continue;
    }
    input.setAttribute("aria-invalid", "true");
    const message = form.querySelector(`#${input.id}-error`);
    if (message) {
      message.textContent = text;
    } else {
      unmatched.push(text);
    }
    firstInvalid ??= input;
  }

  firstInvalid?.focus();
  return unmatched;
}

/** Hiện thông báo (error | success | info) trong khung alert. */
export function showAlert(box, type, message) {
  box.className = `alert alert-${type}`;
  box.textContent = message;
  box.setAttribute("role", type === "error" ? "alert" : "status");
}

/** Hiện thông báo kèm một liên kết (VD: "Chưa xác thực email. Nhập mã xác thực"). */
export function showAlertWithLink(box, type, message, linkText, href) {
  showAlert(box, type, `${message} `);
  const link = document.createElement("a");
  link.href = href;
  link.textContent = linkText;
  box.append(link);
}

export function hideAlert(box) {
  box.textContent = "";
  box.className = "alert";
}

/** Khoá nút trong lúc chờ máy chủ, tránh bấm 2 lần. */
export function setBusy(button, busy, busyText) {
  if (busy) {
    button.dataset.label = button.textContent;
    button.textContent = busyText;
    button.disabled = true;
  } else {
    button.textContent = button.dataset.label ?? button.textContent;
    button.disabled = false;
  }
}

/** Xử lý chung khi API báo lỗi: lỗi theo ô -> cạnh ô; lỗi khác -> khung alert. */
export function handleFormError(form, alertBox, error) {
  const leftover = showFieldErrors(form, error.fieldErrors);
  const hasFieldErrors = Object.keys(error.fieldErrors || {}).length > 0;
  if (!hasFieldErrors) {
    showAlert(alertBox, "error", error.message);
  } else if (leftover.length > 0) {
    showAlert(alertBox, "error", leftover.join(" "));
  }
}

/** Tham số trên URL, VD ?email=... */
export function queryParam(name) {
  return new URLSearchParams(window.location.search).get(name);
}
