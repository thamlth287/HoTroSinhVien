import { mountAdminToolbar } from "./admin-toolbar.js";
import { api, session } from "./api.js";
import { initAppShell } from "./app-shell.js";

const icons = {
  home: '<path d="m3 10 9-7 9 7v10h-6v-6H9v6H3z"/>',
  users: '<circle cx="9" cy="8" r="3"/><path d="M3 20v-2a6 6 0 0 1 12 0v2M17 5a3 3 0 0 1 0 6m1 3a5 5 0 0 1 3 4v2"/>',
  stats: '<path d="M4 4v16h16M8 16v-4m4 4V7m4 9V9"/>',
  bell: '<path d="M18 8a6 6 0 0 0-12 0c0 7-3 7-3 9h18c0-2-3-2-3-9M10 21h4"/>',
  chat: '<path d="M21 11a8 8 0 0 1-8 8H4l2-4a8 8 0 1 1 15-4Z"/><path d="M9 10h7m-7 4h4"/>',
  calendar: '<rect x="3" y="5" width="18" height="16" rx="2"/><path d="M7 3v4m10-4v4M3 10h18"/>',
  book: '<path d="M12 5v16M3 4h5a4 4 0 0 1 4 2 4 4 0 0 1 4-2h5v15h-5a4 4 0 0 0-4 2 4 4 0 0 0-4-2H3z"/>',
  program: '<path d="m2 8 10-5 10 5-10 5zM6 10v7c4 3 8 3 12 0v-7m4-2v8"/>',
  layers: '<rect x="3" y="3" width="7" height="7" rx="1"/><rect x="14" y="3" width="7" height="7" rx="1"/><rect x="3" y="14" width="7" height="7" rx="1"/><rect x="14" y="14" width="7" height="7" rx="1"/>',
  upload: '<path d="M12 16V3m-5 5 5-5 5 5M4 15v5h16v-5"/>',
  grades: '<rect x="5" y="3" width="14" height="18" rx="2"/><path d="M8 8h8m-8 4h8m-8 4h5"/>',
  review: '<rect x="4" y="4" width="16" height="17" rx="2"/><path d="M9 4V2h6v2M8 12l2 2 5-5m-7 8h8"/>',
  chevron: '<path d="m15 18-6-6 6-6"/>'
};

function icon(name) {
  return `<svg class="admin-icon" viewBox="0 0 24 24" fill="none"
    stroke="currentColor" stroke-width="1.65" stroke-linecap="round"
    stroke-linejoin="round" aria-hidden="true" focusable="false">${icons[name]}</svg>`;
}

const groups = [
  {
    title: "Tổng quan",
    links: [
      ["/admin/home.html", "Trang chính", "home"],
      ["/admin/stats.html", "Thống kê", "stats"]
    ]
  },
  {
    title: "Quản lý hệ thống",
    links: [
      ["/admin/users.html", "Người dùng", "users"],
      ["/admin/announcements.html", "Thông báo chung", "bell"],
      ["/admin/feedbacks.html", "Góp ý", "chat"]
    ]
  },
  {
    title: "Quản lý đào tạo",
    links: [
      ["/admin/semesters.html", "Học kỳ", "calendar"],
      ["/admin/courses.html", "Môn học", "book"],
      ["/admin/programs.html", "Chương trình đào tạo", "program"],
      ["/admin/sections.html", "Lớp học phần", "layers"]
    ]
  },
  {
    title: "Học tập",
    links: [
      ["/admin/grade-imports.html", "Nhập điểm", "upload"],
      ["/admin/student-grades.html", "Bảng điểm sinh viên", "grades"],
      ["/admin/review.html", "Bộ đề ôn tập", "review"],
      ["/admin/rasa.html", "Quản lý chatbot", "chat"]
    ]
  }
];

function renderMenu() {
  return groups.map(({ title, links }) => `
    <div class="nav-group">${title}</div>
    ${links.map(([href, label, symbol]) => `
      <a href="${href}" title="${label}" aria-label="${label}">
        ${icon(symbol)}
        <span class="admin-nav-label">${label}</span>
      </a>
    `).join("")}
  `).join("");
}

function initSidebar(header, account, avatar) {
  const body = document.body;
  const collapse = header.querySelector(".admin-collapse");
  const mobile = account.querySelector(".admin-account-mobile");
  const backdrop = header.querySelector(".admin-backdrop");
  const nav = header.querySelector(".app-nav");
  const desktop = window.matchMedia("(min-width: 901px)");
  const storageKey = "kma.admin.sidebar.collapsed";

  let collapsed = false;
  try {
    collapsed = localStorage.getItem(storageKey) === "1";
  } catch {
    // Vẫn có thể thu gọn thanh tác vụ trong trang hiện tại.
  }

  function updateDesktop() {
    const compact = desktop.matches && collapsed;
    const label = compact ? "Mở rộng thanh tác vụ" : "Thu gọn thanh tác vụ";

    body.classList.toggle("admin-collapsed", compact);
    collapse.setAttribute("aria-expanded", String(!compact));
    collapse.setAttribute("aria-label", label);
    collapse.title = label;
  }

  function setMobile(open, restoreFocus = false) {
    body.classList.toggle("admin-mobile-open", open);
    mobile.setAttribute("aria-expanded", String(open));

    if (restoreFocus) avatar.focus();
  }

  collapse.addEventListener("click", () => {
    collapsed = !collapsed;

    try {
      localStorage.setItem(storageKey, collapsed ? "1" : "0");
    } catch {
      // Bỏ qua nếu trình duyệt chặn lưu tùy chọn.
    }

    updateDesktop();
  });

  mobile.addEventListener("click", () => {
    account.open = false;
    setMobile(true);
    nav.querySelector('a[aria-current="page"], a:first-of-type')?.focus();
  });

  backdrop.addEventListener("click", () => setMobile(false, true));

  nav.addEventListener("click", event => {
    if (!desktop.matches && event.target.closest("a")) setMobile(false);
  });

  document.addEventListener("keydown", event => {
    if (event.key === "Escape" && body.classList.contains("admin-mobile-open")) {
      setMobile(false, true);
    }
  });

  desktop.addEventListener("change", () => {
    setMobile(false);
    updateDesktop();
  });

  updateDesktop();
}

function initAccount(header) {
  const account = header.querySelector(".admin-account");
  const avatar = account.querySelector(".admin-avatar");
  const panel = account.querySelector(".admin-account-panel");
  const user = session.user;

  // Avatar dự phòng vẫn mở được menu tài khoản.
  avatar.querySelector(".admin-avatar-icon").textContent = "👤";
  panel.querySelector("[data-profile-gender]").textContent =
    "Giới tính: Chưa cập nhật";

  document.addEventListener("pointerdown", event => {
    if (!account.contains(event.target)) account.open = false;
  });

  account.addEventListener("focusout", event => {
    if (event.relatedTarget && !account.contains(event.relatedTarget)) {
      account.open = false;
    }
  });

  account.addEventListener("keydown", event => {
    if (event.key === "Escape" && account.open) {
      account.open = false;
      avatar.focus();
    }
  });

  initSidebar(header, account, avatar);

  void import("./student-visuals.js")
    .then(async ({ drawPortrait }) => {
      if (typeof drawPortrait !== "function") {
        console.warn("student-visuals.js chưa export hàm drawPortrait.");
        return;
      }

      drawPortrait(avatar, user?.gender ?? null, panel);

      if (!user?.mustChangePassword) {
        const profile = await api("/api/profile");
        drawPortrait(avatar, profile?.gender ?? user?.gender ?? null, panel);
      }
    })
    .catch(error => {
      console.warn("Chưa tải được avatar Admin:", error);
    });
}
  export function initAdminShell() {
  queueMicrotask(mountAdminToolbar);
  const header = document.querySelector(".admin-workspace > .app-header");
  if (!header || header.querySelector("#admin-navigation")) return;

  header.innerHTML = `
    <a class="brand" href="/admin/home.html">
      <img src="/images/LOGO.png" alt="Logo HỌC VIỆN KỸ THUẬT MẬT MÃ" width="64" height="64">
      <span class="brand-text">
        Quản trị KMA<small>Hỗ trợ sinh viên</small>
      </span>
    </a>

    <nav class="app-nav" id="admin-navigation" aria-label="Điều hướng quản trị">
      ${renderMenu()}
    </nav>

    <div class="user-chip">
      <details class="admin-account">
        <summary class="admin-avatar" aria-label="Tài khoản quản trị">
          <span class="admin-avatar-icon" aria-hidden="true"></span>
        </summary>

        <div class="admin-account-panel">
          <strong id="header-name"></strong>
          <small data-profile-gender></small>
          <a href="/profile.html">Thông tin cá nhân</a>
          <a href="/change-password.html">Đổi mật khẩu</a>

          <button class="admin-account-mobile" type="button"
                  aria-controls="admin-navigation" aria-expanded="false">
            Mở thanh tác vụ
          </button>

          <button class="button button-secondary" type="button" id="logout">
            Đăng xuất
          </button>
        </div>
      </details>
    </div>

    <button class="admin-collapse" type="button"
            aria-controls="admin-navigation" aria-expanded="true"
            aria-label="Thu gọn thanh tác vụ">
      ${icon("chevron")}
    </button>

    <button class="admin-backdrop" type="button" tabindex="-1"
            aria-label="Đóng thanh tác vụ"></button>
  `;

  initAppShell({ adminShell: true });
  initAccount(header);
}

export function scrollToAdminPanel(panel, field) {
  field?.focus({ preventScroll: true });

  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  panel?.scrollIntoView({
    block: "start",
    behavior: reduceMotion ? "auto" : "smooth"
  });
}

export function initSharedPageShell() {
  if (session.user?.role !== "ADMIN") {
    initAppShell();
    return false;
  }

  if (!document.querySelector('link[href="/css/admin.css"]')) {
    const css = document.createElement("link");
    css.rel = "stylesheet";
    css.href = "/css/admin.css";
    document.head.append(css);
  }

  document.body.classList.remove("student-shell", "home-page", "account-page");
  document.body.classList.add("admin-workspace");

  const mount = document.querySelector("[data-app-shell]");
  if (mount) {
    const header = document.createElement("header");
    header.className = "app-header";
    mount.replaceWith(header);
  }

  const main = document.querySelector("main.app-main");
  if (main) {
    main.classList.remove(
      "home-main",
      "account-main",
      "notifications-main",
      "password-main",
      "profile-main"
    );

    const heading = main.querySelector(".home-heading, .page-heading");
    if (heading) {
      heading.classList.remove("home-heading", "page-heading");
      heading.classList.add("admin-page-title");
    }

    for (const card of main.querySelectorAll(".account-card")) {
      card.classList.remove("account-card");
    }

    for (const footer of main.querySelectorAll(".home-footer, .account-footer")) {
      footer.hidden = true;
    }
  }

  document.getElementById("back-link")?.classList.remove("account-back");
  initAdminShell();
  return true;
}
