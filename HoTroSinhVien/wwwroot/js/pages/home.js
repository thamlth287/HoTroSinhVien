import { api, requireLogin, session } from "../api.js";
import { initAppShell } from "../app-shell.js";
import { showAlert } from "../ui.js";

const STATUS_TEXT = { ACTIVE: "Đang hoạt động", PENDING: "Chờ xác thực email", LOCKED: "Đã khoá" };
const ROLE_TEXT = { STUDENT: "Sinh viên", ADMIN: "Quản trị viên" };

function formatDateTime(value) {
  if (!value) return "Chưa có";
  // Máy chủ trả giờ Việt Nam không kèm múi giờ -> hiển thị nguyên văn, không đổi múi
  const [date, time] = value.split("T");
  const [y, m, d] = date.split("-");
  return `${time.slice(0, 5)} ngày ${d}/${m}/${y}`;
}

if (requireLogin()) {
  initAppShell();
  const alertBox = document.getElementById("alert");

  try {
    const me = await api("/api/auth/me");
    session.setUser(me);

    const lastName = me.fullName.trim().split(/\s+/).pop();
    document.getElementById("greeting").textContent = `Xin chào, ${lastName}`;
    document.getElementById("header-name").textContent = me.fullName;
    document.getElementById("me-userId").textContent = me.userId;
    document.getElementById("me-fullName").textContent = me.fullName;
    document.getElementById("me-email").textContent = me.email;
    document.getElementById("me-role").textContent = ROLE_TEXT[me.role] ?? me.role;
    document.getElementById("me-lastLogin").textContent = formatDateTime(me.lastLoginAt);

    const status = document.getElementById("me-status");
    status.textContent = STATUS_TEXT[me.status] ?? me.status;
    status.classList.add(`badge-${me.status.toLowerCase()}`);
  } catch (error) {
    showAlert(alertBox, "error", error.message);
  }

  document.getElementById("logout-all").addEventListener("click", async (event) => {
    if (!window.confirm("Đăng xuất khỏi mọi thiết bị, kể cả máy này?")) return;
    event.currentTarget.disabled = true;
    try {
      await api("/api/auth/logout-all", { method: "POST" });
    } finally {
      session.clear();
      window.location.href = "/index.html";
    }
  });
}
