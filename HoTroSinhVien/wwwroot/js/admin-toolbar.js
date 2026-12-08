// Thanh công cụ của Admin.
import { addOceanButton, toggleWorkspaceTheme } from "./layout.js";
import { api, session } from "./api.js";

export function mountAdminToolbar() {
  const header = document.querySelector(".admin-workspace > .app-header");
  const chip = header?.querySelector(".user-chip");
  if (!chip || chip.dataset.toolbarReady) return;
  chip.dataset.toolbarReady = "true";
  chip.classList.add("admin-toolbar");

  const nav = header.querySelector(".app-nav");
  const oldMenu = chip.querySelector(".nav-toggle");
  if (oldMenu && nav?.id === "app-nav") nav.id = "admin-navigation";
  oldMenu?.remove();
  header.querySelector(".nav-backdrop")?.remove();

  // Dọn nhóm liên kết cá nhân nếu app-shell cũ đã thêm vào thanh dọc.
  nav?.querySelectorAll('a[href="/profile.html"], a[href="/change-password.html"], a[href="/notifications.html"]')
    .forEach(link => link.remove());
  nav?.querySelectorAll(".nav-group").forEach(group => {
    if (group.textContent.trim() === "Tài khoản") group.remove();
  });

  const user = session.user;
  let theme = chip.querySelector(".shell-icon");
  if (!theme) {
    theme = document.createElement("button");
    theme.type = "button";
    theme.className = "button button-secondary shell-icon";
    theme.addEventListener("click", toggleWorkspaceTheme);
    chip.prepend(theme);
  }
  theme.classList.add("admin-theme-pill");
  addOceanButton(theme);
  const updateLabel = () => {
    const mode = document.documentElement.dataset.theme;
    theme.textContent = mode === "dark" ? "☾ Tối" : mode === "ocean" ? "☾" : "☀ Sáng";
    theme.title = mode === "dark" ? "Chuyển sang chế độ sáng" : "Chuyển sang chế độ tối";
    theme.setAttribute("aria-label", theme.title);
  };
  updateLabel();
  window.addEventListener("workspace-theme-change", updateLabel);

  if (!user?.mustChangePassword) {
    let bell = chip.querySelector("#notif-link");
    const existingBell = Boolean(bell);
    if (!bell) {
      bell = document.createElement("a");
      bell.id = "notif-link";
      bell.href = "/notifications.html";
      bell.title = "Thông báo";
      bell.setAttribute("aria-label", "Thông báo");
      bell.innerHTML = '<span class="notif-badge" hidden></span>';
      chip.prepend(bell);
    }

    bell.classList.add("admin-bell");
    for (const node of [...bell.childNodes]) {
      if (node.nodeType === Node.TEXT_NODE || node.nodeName.toLowerCase() === "svg") {
        node.remove();
      }
    }
    bell.insertAdjacentHTML("afterbegin", `
      <svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">
        <path fill="currentColor" d="M12 2a1.8 1.8 0 0 0-1.8 1.6
          C6.9 4.4 5 7 5 10.3v2.2c0 1.5-.6 2.8-1.7 4a1 1 0 0 0 .7 1.7h16
          a1 1 0 0 0 .7-1.7C19.6 15.3 19 14 19 12.5v-2.2
          c0-3.3-1.9-5.9-5.2-6.7A1.8 1.8 0 0 0 12 2Z"/>
        <path fill="currentColor" d="M9.3 19.5a2.8 2.8 0 0 0 5.4 0Z"/>
      </svg>
    `);
    if (location.pathname === "/notifications.html") {
      bell.setAttribute("aria-current", "page");
    }

    // Phiên bản app-shell cũ đã có bộ cập nhật badge riêng.
    if (!existingBell) {
      const refreshBadge = async () => {
        if (document.hidden) return;
        try {
          const { unreadCount } = await api("/api/notifications/unread-count");
          const badge = bell.querySelector(".notif-badge");
          badge.hidden = !unreadCount;
          badge.textContent = unreadCount > 99 ? "99+" : String(unreadCount);
          bell.setAttribute("aria-label", unreadCount
            ? `Thông báo, ${unreadCount} chưa đọc`
            : "Thông báo");
        } catch {
          // Giữ số đã hiển thị nếu lần tải này thất bại.
        }
      };
      void refreshBadge();
      document.addEventListener("visibilitychange", refreshBadge);
      window.setInterval(refreshBadge, 60_000);
    }
  }

  let account = chip.querySelector(".admin-account");
  if (!account) {
    account = document.createElement("details");
    account.className = "admin-account";
    account.innerHTML = `
      <summary class="admin-avatar" aria-label="Tài khoản quản trị">
        <span class="admin-avatar-icon" aria-hidden="true">👤</span>
      </summary>
      <div class="admin-account-panel">
        <small data-profile-gender></small>
        <a href="/profile.html">Thông tin cá nhân</a>
        <a href="/change-password.html">Đổi mật khẩu</a>
      </div>
    `;
    chip.append(account);

    const panel = account.querySelector(".admin-account-panel");
    const name = chip.querySelector("#header-name");
    const logout = chip.querySelector("#logout");
    if (name) panel.prepend(name);
    if (logout) panel.append(logout);

    const avatar = account.querySelector(".admin-avatar");
    const mobile = header.querySelector(".admin-mobile-toggle");
    if (mobile) {
      mobile.classList.add("admin-toolbar-mobile");
      mobile.textContent = "Mở thanh tác vụ";
      panel.insertBefore(mobile, logout ?? null);
      mobile.addEventListener("click", () => {
        account.open = false;
        nav?.querySelector("a:not([hidden])")?.focus();
      });
    }

    document.addEventListener("pointerdown", event => {
      if (!account.contains(event.target)) account.open = false;
    });

    account.addEventListener("keydown", event => {
      if (event.key === "Escape") {
        account.open = false;
        avatar.focus();
      }
    });

    // Tải avatar sau khi thanh ngang và thanh dọc đã hiển thị.
    void import("./student-visuals.js").then(async ({ drawPortrait }) => {
      if (typeof drawPortrait !== "function") return;
      drawPortrait(avatar, user?.gender ?? null, panel);
      if (!user?.mustChangePassword) {
        const profile = await api("/api/profile");
        drawPortrait(avatar, profile?.gender ?? user?.gender ?? null, panel);
      }
    }).catch(() => {
      // Avatar dự phòng vẫn mở được menu tài khoản.
    });
  }
}
