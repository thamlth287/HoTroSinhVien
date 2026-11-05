// Phần đầu trang dùng chung cho các trang sau đăng nhập: tên người dùng, menu theo vai trò, nút Đăng xuất.
import { api, session } from "./api.js";
import { startPresence } from "./presence.js";

export function initAppShell() {
  const user = session.user;

  const nameEl = document.getElementById("header-name");
  if (nameEl) {
    nameEl.textContent = user?.fullName ?? "";
  }

  // Hiện mục menu theo vai trò. CHỈ để gọn giao diện - quyền thật được kiểm tra ở API.
  for (const link of document.querySelectorAll(".app-nav [data-role]")) {
    link.hidden = link.dataset.role !== user?.role;
  }

  // Đánh dấu trang đang mở
  for (const link of document.querySelectorAll(".app-nav a")) {
    if (link.pathname === window.location.pathname) {
      link.setAttribute("aria-current", "page");
    }
  }

  document.getElementById("logout")?.addEventListener("click", logout);
  startPresence();
}

/** Trang chỉ dành cho Admin: người khác bị chuyển về trang chính. */
export function requireAdmin() {
  if (session.user?.role !== "ADMIN") {
    window.location.replace("/home.html");
    return false;
  }
  return true;
}

/** Đăng xuất phiên hiện tại: báo máy chủ thu hồi refresh token rồi xoá token trong trình duyệt. */
export async function logout() {
  const refreshToken = session.refreshToken;
  if (refreshToken) {
    try {
      await api("/api/auth/logout", { method: "POST", body: { refreshToken }, auth: false });
    } catch {
      // máy chủ lỗi vẫn xoá phía trình duyệt
    }
  }
  session.clear();
  window.location.href = "/index.html";
}
