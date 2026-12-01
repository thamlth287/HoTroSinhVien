import { api } from "./api.js";

export function mountStudentStudio(user) {
  const body = document.body;
  if (body.classList.contains("ruby")) return;
  const css = document.createElement("link");
  css.rel = "stylesheet";
  css.href = "/css/student-studio.css";
  document.head.append(css);
  body.classList.add("ruby");
  const header = document.querySelector(".app-header");
  const nav = header.querySelector(".app-nav");
  const chip = header.querySelector(".user-chip");
  // Dùng lại link và trình xử lý đăng xuất của shell.
  chip.querySelector(".shell-account")?.remove();
  chip.querySelector(".shell-icon")?.remove();
  for (const link of nav.querySelectorAll("a")) {
    if (["/profile.html", "/change-password.html", "/notifications.html"].includes(link.pathname)) link.remove();
  }
  const control = document.createElement("div");
  control.className = "ruby-controls";
  control.innerHTML = `<button class="ruby-theme" type="button"></button>
    <div class="ruby-account"><button class="ruby-avatar" type="button" aria-label="Thông tin tài khoản" aria-expanded="false" aria-controls="ruby-card"><span aria-hidden="true">◇</span></button>
    <div id="ruby-card" popover="manual" hidden><strong></strong><small></small><small></small>
    <a href="/profile.html">Thông tin cá nhân</a><a href="/notifications.html">Thông báo</a>
    <a href="/change-password.html">Đổi mật khẩu</a></div></div>`;
  chip.append(control);
  const card = control.querySelector("#ruby-card");
  const avatar = control.querySelector(".ruby-avatar");
  const account = control.querySelector(".ruby-account");
  const logout = chip.querySelector("#logout");
  if (logout) card.append(logout);
  card.querySelector("strong").textContent = user.fullName;
  const [email, code] = card.querySelectorAll("small");
  email.textContent = user.email ?? "";
  code.textContent = user.userId ?? "";
  if (!user.mustChangePassword) api("/api/profile").then(profile => {
    const gender = { MALE: ["♂", "Nam"], FEMALE: ["♀", "Nữ"] }[profile.gender] ?? ["◇", "Khác"];
    avatar.firstElementChild.textContent = gender[0];
    avatar.setAttribute("aria-label", "Tài khoản · " + gender[1]);
  }).catch(() => {});
  function placeCard() {
    const box = avatar.getBoundingClientRect();
    card.style.top = Math.round(box.bottom) + "px";
    card.style.right = Math.max(8, Math.round(document.documentElement.clientWidth - box.right)) + "px";
  }
  addEventListener("resize", () => { if (!card.hidden) placeCard(); });
  addEventListener("scroll", () => { if (!card.hidden) placeCard(); }, true);
  function open(value) {
    if (!value && card.matches(":popover-open")) card.hidePopover();
    card.hidden = !value;
    if (value) {
      placeCard();
      if (!card.matches(":popover-open")) card.showPopover();
    }
    avatar.setAttribute("aria-expanded", String(value));
  }
  account.addEventListener("pointerenter", e => { if (e.pointerType === "mouse") open(true); });
  account.addEventListener("pointerleave", () => {
    if (!account.contains(document.activeElement)) open(false);
  });
  avatar.addEventListener("click", e => open(e.detail && matchMedia("(hover:hover)").matches ? true : card.hidden));
  account.addEventListener("focusout", e => { if (!account.contains(e.relatedTarget)) open(false); });
  document.addEventListener("pointerdown", e => { if (!account.contains(e.target)) open(false); });
  account.addEventListener("keydown", e => { if (e.key === "Escape") { open(false); avatar.focus(); } });

  const theme = control.querySelector(".ruby-theme");
  const system = matchMedia("(prefers-color-scheme: dark)");
  function preference() {
    try { return localStorage.getItem("kma.student.theme"); } catch { return null; }
  }
  function paint(mode) {
    body.dataset.rubyTheme = mode;
    document.documentElement.dataset.theme = mode;
    theme.textContent = mode === "dark" ? "☾  Tối" : "☀  Sáng";
    theme.setAttribute("aria-pressed", String(mode === "dark"));
    theme.setAttribute("aria-label", "Chế độ tối");
    theme.title = mode === "dark" ? "Chuyển sang giao diện sáng" : "Chuyển sang giao diện tối";
  }
  paint(preference() ?? (system.matches ? "dark" : "light"));
  system.addEventListener("change", () => { if (!preference()) paint(system.matches ? "dark" : "light"); });
  theme.addEventListener("click", () => {
    const mode = body.dataset.rubyTheme === "dark" ? "light" : "dark";
    paint(mode);
    try { localStorage.setItem("kma.student.theme", mode); } catch {}
  });

  const scene = document.createElement("button");
  scene.type = "button";
  scene.className = "ruby-scene";
  scene.title = scene.ariaLabel = "Chào linh vật KMA";
  const props = { schedule: "▦", plans: "✓", review: "?", gpa: "Σ", profile: "♥", notifications: "✉", feedback: "✎" };
  const section = location.pathname.split("/")[1].split(".")[0];
  scene.innerHTML = '<span class="ruby-bot"><i></i><b>•‿•</b><em></em></span>';
  scene.querySelector("em").textContent = props[section] ?? "✦";
  scene.addEventListener("click", () => {
    if (!matchMedia("(prefers-reduced-motion: reduce)").matches)
      scene.animate([{transform:"rotate(0)"},{transform:"translateY(-7px) rotate(-9deg)"},{transform:"rotate(0)"}], 450);
  });
  
  import("./student-visuals.js").then(({ mountStudentVisuals }) => {
  mountStudentVisuals({ avatar, chip });
  });
}
