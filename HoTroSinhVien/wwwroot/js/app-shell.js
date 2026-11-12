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
  startNotificationBadge();
}

// ---- D6: nút "Thông báo" + số chưa đọc trên đầu mọi trang sau đăng nhập ----
const BADGE_INTERVAL_MS = 60_000;
let badgeTimer = null;

function startNotificationBadge() {
  const chip = document.querySelector(".app-header .user-chip");
  if (!chip || document.getElementById("notif-link")) return;

  const link = document.createElement("a");
  link.id = "notif-link";
  link.className = "notif-link";
  link.href = "/notifications.html";
  link.textContent = "Thông báo";
  const badge = document.createElement("span");
  badge.className = "notif-badge";
  badge.hidden = true;
  link.append(badge);
  if (window.location.pathname === "/notifications.html") link.setAttribute("aria-current", "page");
  chip.prepend(link);

  async function refresh() {
    try {
      const { unreadCount } = await api("/api/notifications/unread-count");
      setNotificationBadge(unreadCount);
    } catch {
      // lỗi mạng: giữ số cũ, lần sau thử lại
    }
  }

  // Chỉ hỏi khi tab đang hiện, tránh gọi API vô ích
  const schedule = () => {
    clearInterval(badgeTimer);
    badgeTimer = document.hidden ? null : setInterval(refresh, BADGE_INTERVAL_MS);
  };
  document.addEventListener("visibilitychange", () => {
    if (!document.hidden) refresh();
    schedule();
  });
  refresh();
  schedule();
}

/** Cập nhật số chưa đọc (trang Thông báo gọi sau khi đánh dấu đã đọc). */
export function setNotificationBadge(count) {
  const link = document.getElementById("notif-link");
  if (!link) return;
  const badge = link.querySelector(".notif-badge");
  badge.hidden = !count;
  badge.textContent = count > 99 ? "99+" : String(count);
  link.setAttribute("aria-label", count ? `Thông báo, ${count} chưa đọc` : "Thông báo");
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
