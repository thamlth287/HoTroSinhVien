import { session } from "./api.js";
import { initAppShell } from "./app-shell.js";

// Menu và icon dùng chung cho mọi trang quản trị, không cần thư viện ngoài.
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
  chevron: '<path d="m15 18-6-6 6-6"/>',
  menu: '<path d="M4 6h16M4 12h16M4 18h16"/>'
};
const icon = (name) => `<svg class="admin-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false">${icons[name]}</svg>`;

const groups = [
  { title: "Tổng quan", links: [
    ["/home.html", "Trang chính", "home", false],
    ["/admin/stats.html", "Thống kê", "stats"]
  ] },
  { title: "Quản lý hệ thống", links: [
    ["/admin/users.html", "Người dùng", "users"],
    ["/admin/announcements.html", "Thông báo chung", "bell"],
    ["/admin/feedbacks.html", "Góp ý", "chat"]
  ] },
  { title: "Quản lý đào tạo", links: [
    ["/admin/semesters.html", "Học kỳ", "calendar"],
    ["/admin/courses.html", "Môn học", "book"],
    ["/admin/programs.html", "Chương trình đào tạo", "program"],
    ["/admin/sections.html", "Lớp học phần", "layers"]
  ] },
  { title: "Học tập", links: [
    ["/admin/grade-imports.html", "Nhập điểm", "upload"],
    ["/admin/student-grades.html", "Bảng điểm sinh viên", "grades"],
    ["/admin/review.html", "Bộ đề ôn tập", "review"]
  ] }
];

function renderMenu() {
  return groups.map(({ title, links }) => `
    <div class="nav-group">${title}</div>
    ${links.map(([href, label, symbol, restricted = true]) =>
      `<a href="${href}" title="${label}" aria-label="${label}"${restricted ? ' data-role="ADMIN" hidden' : ''}>${icon(symbol)}<span class="admin-nav-label">${label}</span></a>`
    ).join("")}
  `).join("");
}

function initSidebar(header) {
  const body = document.body;
  const toggle = header.querySelector(".admin-collapse");
  const mobile = header.querySelector(".admin-mobile-toggle");
  const backdrop = header.querySelector(".admin-backdrop");
  const nav = header.querySelector(".app-nav");
  const desktop = window.matchMedia("(min-width: 901px)");
  const key = "kma.admin.sidebar.collapsed";
  let collapsed = false;
  try { collapsed = localStorage.getItem(key) === "1"; } catch { /* storage disabled */ }
  const update = () => {
    const compact = desktop.matches && collapsed;
    body.classList.toggle("admin-collapsed", compact);
    toggle.setAttribute("aria-expanded", String(!compact));
    toggle.setAttribute("aria-label", compact ? "Mở rộng menu" : "Thu gọn menu");
    toggle.title = compact ? "Mở rộng menu" : "Thu gọn menu";
  };
  const setMobile = (open, restoreFocus = false) => {
    body.classList.toggle("admin-mobile-open", open);
    mobile.setAttribute("aria-expanded", String(open));
    if (restoreFocus) mobile.focus();
  };
  toggle.addEventListener("click", () => {
    collapsed = !collapsed;
    try { localStorage.setItem(key, collapsed ? "1" : "0"); } catch { /* optional persistence */ }
    update();
  });
  mobile.addEventListener("click", () => setMobile(!body.classList.contains("admin-mobile-open")));
  backdrop.addEventListener("click", () => setMobile(false, true));
  nav.addEventListener("click", (event) => {
    if (!desktop.matches && event.target.closest("a")) setMobile(false);
  });
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && body.classList.contains("admin-mobile-open")) setMobile(false, true);
  });
  desktop.addEventListener("change", () => { setMobile(false); update(); });
  update();
}

export function initAdminShell() {
  const header = document.querySelector(".admin-workspace > .app-header");
  if (!header || header.hasChildNodes()) return;
  header.innerHTML = `
    <a class="brand" href="/home.html">
      <span class="brand-mark" aria-hidden="true">KMA</span>
      <span class="brand-text">Quản trị KMA<small>Hỗ trợ sinh viên</small></span>
    </a>
    <nav class="app-nav" id="admin-navigation" aria-label="Điều hướng quản trị">${renderMenu()}</nav>
    <div class="user-chip">
      <span class="user-name" id="header-name"></span>
      <button class="button button-secondary" type="button" id="logout">Đăng xuất</button>
    </div>
    <button class="admin-collapse" type="button" aria-controls="admin-navigation" aria-expanded="true" aria-label="Thu gọn menu">${icon("chevron")}</button>
    <button class="admin-mobile-toggle" type="button" aria-controls="admin-navigation" aria-expanded="false" aria-label="Menu quản trị">${icon("menu")}</button>
    <button class="admin-backdrop" type="button" tabindex="-1" aria-label="Đóng menu"></button>
  `;
  // Giữ nguyên xác thực, phân quyền, đánh dấu menu, thông báo và đăng xuất.
  initAppShell();
  initSidebar(header);
  const current = location.pathname.replace(/\/$/, "");
  header.querySelectorAll(".app-nav a").forEach((link) => {
    if (link.getAttribute("href") === current) link.setAttribute("aria-current", "page");
  });
}

export function scrollToAdminPanel(panel, field) {
  field?.focus({ preventScroll: true });
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  panel?.scrollIntoView({ block: "start", behavior: reduceMotion ? "auto" : "smooth" });
}

// Trang dùng chung (home, notifications, profile, change-password):
// Admin dùng khung admin-workspace giống các trang quản trị; vai trò khác giữ nguyên app-shell.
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
    main.classList.remove("home-main", "account-main", "notifications-main", "password-main", "profile-main");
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
