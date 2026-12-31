const headerMarkup = `<header class="app-header">
    <a class="brand" href="/home.html">
      <img src="/images/LOGO.png" alt="Logo HỌC VIỆN KỸ THUẬT MẬT MÃ" width="64" height="64">
      <span class="brand-text"><medium>HỌC VIỆN KỸ THUẬT MẬT MÃ</medium>Hệ thống hỗ trợ sinh viên</span>
    </a>
    <nav class="app-nav" aria-label="Điều hướng chính">
      <a href="/home.html">Trang chính</a>
      <a href="/schedule/index.html" data-role="STUDENT" hidden>Lịch học</a>
      <a href="/gpa/index.html" data-role="STUDENT" hidden>Điểm số</a>
      <a href="/gpa/skills.html" data-role="STUDENT" hidden>Phân tích năng lực</a>
      <a href="/gpa/simulation.html" data-role="STUDENT" hidden>GPA</a>
      <a href="/gpa/progress.html" data-role="STUDENT" title="Tiến độ chương trình đào tạo" hidden>Tiến độ</a>
      <a href="/plans/index.html" data-role="STUDENT" hidden>Lập lịch học</a>
      <a href="/admin/users.html" data-role="ADMIN" hidden>Người dùng</a>
      <a href="/admin/stats.html" data-role="ADMIN" hidden>Thống kê</a>
      <a href="/admin/announcements.html" data-role="ADMIN" hidden>Thông báo chung</a>
      <a href="/admin/feedbacks.html" data-role="ADMIN" hidden>Góp ý</a>
      <a href="/admin/semesters.html" data-role="ADMIN" hidden>Học kỳ</a>
      <a href="/admin/courses.html" data-role="ADMIN" hidden>Môn học</a>
      <a href="/admin/programs.html" data-role="ADMIN" hidden>Chương trình ĐT</a>
      <a href="/admin/sections.html" data-role="ADMIN" hidden>Lớp học phần</a>
      <a href="/admin/grade-imports.html" data-role="ADMIN" hidden>Nhập điểm</a>
      <a href="/admin/student-grades.html" data-role="ADMIN" hidden>Bảng điểm SV</a>
    </nav>
    <div class="user-chip">
      <span class="user-name" id="header-name"></span>
      <button class="button button-secondary" type="button" id="logout">Đăng xuất</button>
    </div>
  </header>`;

const themeKey = "htsv.theme";
const systemTheme = window.matchMedia("(prefers-color-scheme: dark)");

function readTheme() {
  try {
    const saved = localStorage.getItem(themeKey);
    return ["light", "dark", "ocean"].includes(saved) ? saved : null;
  } catch {
    return null;
  }
}

function applyTheme(theme) {
  document.documentElement.dataset.theme = theme;
  window.dispatchEvent(new Event("workspace-theme-change"));
}

function selectTheme(next) {
  try {
    localStorage.setItem(themeKey, next);
  } catch {
    // Chế độ màu vẫn dùng được trong trang hiện tại.
  }
  applyTheme(next);
}

export function toggleWorkspaceTheme() {
  selectTheme(document.documentElement.dataset.theme === "dark" ? "light" : "dark");
}

export function addOceanButton(toggle) {
  if (toggle.parentElement.querySelector(".ocean-switch")) return;
  const button = document.createElement("button");
  button.type = "button";
  button.className = "ocean-switch";
  button.title = "Giao diện xanh biển";
  button.setAttribute("aria-label", "Giao diện xanh biển");
  button.innerHTML = '<svg aria-hidden="true" viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M3 9q3-3 6 0t6 0t6 0M3 15q3-3 6 0t6 0t6 0"/></svg><span>Xanh biển</span>';
  const sync = () => button.setAttribute("aria-pressed", String(document.documentElement.dataset.theme === "ocean"));
  button.addEventListener("click", () => {
    selectTheme(document.documentElement.dataset.theme === "ocean" ? "light" : "ocean");
  });
  window.addEventListener("workspace-theme-change", sync);
  toggle.after(button);
  sync();
}

applyTheme(readTheme() ?? (systemTheme.matches ? "dark" : "light"));
systemTheme.addEventListener("change", () => {
  if (!readTheme()) applyTheme(systemTheme.matches ? "dark" : "light");
});

window.addEventListener("storage", event => {
  if (event.key === themeKey || event.key === null) {
    applyTheme(readTheme() ?? (systemTheme.matches ? "dark" : "light"));
  }
});

export function mountLayout(user) {
  const mount = document.querySelector("[data-app-shell]");
  if (mount) mount.outerHTML = headerMarkup;

  const header = document.querySelector(".app-header");
  if (!header || header.dataset.ready) return false;

  header.dataset.ready = "true";
  const chip = header.querySelector(".user-chip");
  const toggle = document.createElement("button");
  toggle.type = "button";
  toggle.className = "button button-secondary shell-icon";
  chip.prepend(toggle);
  if (user?.role === "ADMIN") addOceanButton(toggle);

  function updateToggle() {
    const dark = document.documentElement.dataset.theme === "dark";
    const label = dark ? "Chuyển sang chế độ sáng" : "Chuyển sang chế độ tối";
    toggle.textContent = dark ? "☀" : "☾";
    toggle.title = label;
    toggle.setAttribute("aria-label", label);
  }

  toggle.addEventListener("click", toggleWorkspaceTheme);
  window.addEventListener("workspace-theme-change", updateToggle);
  updateToggle();

  if (user?.role === "STUDENT") {
    document.body.classList.add("student-shell");
  }
  return true;
}

export function buildStudentMenu() {
  const nav = document.querySelector(".app-nav");
  const chip = document.querySelector(".user-chip");

const linksForStudents = [
  ["/home.html", "Trang chính"],
  ["/schedule/index.html", "Lịch học"],
  ["/gpa/index.html", "Điểm số"],
  ["/gpa/simulation.html", "GPA"],
  ["/gpa/progress.html", "Tiến độ"],
  ["/gpa/skills.html", "Phân tích năng lực"],
  ["/plans/index.html", "Lập lịch học"],
  ["/review/index.html", "Ôn tập"],
  ["/chatbot/index.html", "Hỏi chatbot"],
  ["/feedback.html", "Góp ý"],
];

  nav.hidden = false;
  nav.classList.add("student-navigation");
  nav.replaceChildren(...linksForStudents.map(([href, label]) => {
    const link = document.createElement("a");
    link.href = href;
    link.textContent = label;
    return link;
  }));

  const account = document.createElement("details");
  account.className = "shell-account";
  const summary = document.createElement("summary");
  summary.className = "button button-secondary shell-icon";
  summary.textContent = "⋯";
  summary.title = "Tài khoản";
  summary.setAttribute("aria-label", "Tài khoản");

  const links = document.createElement("div");
  for (const [href, label] of [
    ["/notifications.html", "Thông báo"],
    ["/profile.html", "Hồ sơ cá nhân"],
    ["/change-password.html", "Đổi mật khẩu"]
  ]) {
    const link = document.createElement("a");
    link.href = href;
    link.textContent = label;
    if (link.pathname === location.pathname) link.setAttribute("aria-current", "page");
    links.append(link);
  }

  account.append(summary, links);
  chip.insertBefore(account, chip.querySelector("#logout"));
  document.addEventListener("click", event => {
    if (!account.contains(event.target)) account.open = false;
  });
  account.addEventListener("keydown", event => {
    if (account.open && event.key === "Escape") {
      account.open = false;
      summary.focus();
    }
  });
}


