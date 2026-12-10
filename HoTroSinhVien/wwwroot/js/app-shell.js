// Phần đầu trang dùng chung cho các trang sau đăng nhập: tên người dùng, menu theo vai trò, nút Đăng xuất.
import { api, session } from "./api.js";
import { startPresence } from "./presence.js";
import { mountLayout, buildStudentMenu } from "./layout.js";
import { mountStudentStudio } from "./student-studio.js";

export function initAppShell({ adminShell = false } = {}) {
  const user = session.user;
  if (!mountLayout(user)) return;

  const nameEl = document.getElementById("header-name");
  if (nameEl) {
    nameEl.textContent = user?.fullName ?? "";
  }

  // Hiện mục menu theo vai trò.
  for (const link of document.querySelectorAll(".app-nav [data-role]")) {
    link.hidden = link.dataset.role !== user?.role;
  }

 if (user?.role === "STUDENT") {
  buildStudentMenu();
} else if (!adminShell) {
  buildSideMenu(user);
}

  // Đánh dấu trang đang mở
  for (const link of document.querySelectorAll(".app-nav a")) {
    if (link.pathname === window.location.pathname) {
      link.setAttribute("aria-current", "page");
    }
  }

  document.getElementById("logout")?.addEventListener("click", logout);
  startPresence();
  // Mật khẩu tạm: máy chủ chặn API thông báo (403), không hỏi số chưa đọc
  if (!adminShell && !user?.mustChangePassword) {
  startNotificationBadge();
}
  if (user?.role === "STUDENT") mountStudentStudio(user);
}

// Menu bên trái chia theo nhóm + nút "Menu" trên điện thoại
function buildSideMenu(user) {
  const nav = document.querySelector(".app-nav");
  if (!nav || nav.dataset.built) return;
  nav.dataset.built = "1";
  nav.id = "app-nav";

  const group = (text) => {
    const p = document.createElement("p");
    p.className = "nav-group";
    p.textContent = text;
    return p;
  };
  const first = (role) => nav.querySelector(`a[data-role="${role}"]:not([hidden])`);

  nav.prepend(group("Chung"));
  if (first("STUDENT")) first("STUDENT").before(group("Học tập"));
  if (first("ADMIN")) first("ADMIN").before(group("Quản trị"));

  const reviewLink = document.createElement("a");
  if (user?.role === "STUDENT" || user?.role === "ADMIN") {
    reviewLink.href = user.role === "ADMIN" ? "/admin/review.html" : "/review/index.html";
    reviewLink.textContent = user.role === "ADMIN" ? "Bộ đề ôn tập" : "Ôn tập";
    nav.append(reviewLink);
  }

  nav.append(group("Tài khoản"));
  const accountLinks = [["/notifications.html", "Thông báo"], ["/profile.html", "Thông tin cá nhân"], ["/change-password.html", "Đổi mật khẩu"]];
  if (user?.role === "STUDENT") accountLinks.push(["/feedback.html", "Góp ý"]);
  for (const [href, text] of accountLinks) {
    const a = document.createElement("a");
    a.href = href;
    a.textContent = text;
    nav.append(a);
  }

  const chip = document.querySelector(".app-header .user-chip");
  if (!chip) return;

  const toggle = document.createElement("button");
  toggle.type = "button";
  toggle.className = "button button-secondary nav-toggle";
  toggle.textContent = "Menu";
  toggle.setAttribute("aria-controls", "app-nav");
  toggle.setAttribute("aria-expanded", "false");
  chip.prepend(toggle);

  // Lớp phủ sau menu trên điện thoại: bấm ra ngoài để đóng
  const backdrop = document.createElement("div");
  backdrop.className = "nav-backdrop";
  nav.after(backdrop);

  const setOpen = (open) => {
    document.body.classList.toggle("nav-open", open);
    toggle.setAttribute("aria-expanded", String(open));
  };
  toggle.addEventListener("click", () => setOpen(!document.body.classList.contains("nav-open")));
  backdrop.addEventListener("click", () => setOpen(false));
  nav.addEventListener("click", (e) => {
    if (e.target.closest("a")) setOpen(false);
  });
  document.addEventListener("keydown", (e) => {
    if (e.key === "Escape" && document.body.classList.contains("nav-open")) {
      setOpen(false);
      toggle.focus();
    }
  });
}

// nút "Thông báo" + số chưa đọc trên đầu mọi trang sau đăng nhập
const BADGE_INTERVAL_MS = 60_000;
let badgeTimer = null;

function startNotificationBadge() {
  const chip = document.querySelector(".app-header .user-chip");
  if (!chip || document.getElementById("notif-link")) return;

  const link = document.createElement("a");
  link.id = "notif-link";
  link.className = "notif-link";
  link.href = "/notifications.html";
  const compact = document.body.classList.contains("student-shell");
  link.textContent = compact ? "●" : "Thông báo";
  link.title = "Thông báo";
  link.setAttribute("aria-label", "Thông báo");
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

// Cập nhật số chưa đọc (trang Thông báo gọi sau khi đánh dấu đã đọc).
export function setNotificationBadge(count) {
  const link = document.getElementById("notif-link");
  if (!link) return;
  const badge = link.querySelector(".notif-badge");
  badge.hidden = !count;
  badge.textContent = count > 99 ? "99+" : String(count);
  link.setAttribute("aria-label", count ? `Thông báo, ${count} chưa đọc` : "Thông báo");
}

// Trang chỉ dành cho Admin: người khác bị chuyển về trang chính.
export function requireAdmin() {
  if (session.user?.role !== "ADMIN") {
    window.location.replace("/home.html");
    return false;
  }
  return true;
}

// Đăng xuất phiên hiện tại: báo máy chủ thu hồi refresh token rồi xoá token trong trình duyệt.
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
  window.top.location.href = "/index.html";
}

