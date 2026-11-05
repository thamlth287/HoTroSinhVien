// Phần đầu trang dùng chung cho các trang sau đăng nhập: tên người dùng + nút Đăng xuất.
import { api, session } from "./api.js";
import { startPresence } from "./presence.js";

export function initAppShell() {
  const nameEl = document.getElementById("header-name");
  if (nameEl) {
    nameEl.textContent = session.user?.fullName ?? "";
  }

  document.getElementById("logout")?.addEventListener("click", logout);
  startPresence();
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
