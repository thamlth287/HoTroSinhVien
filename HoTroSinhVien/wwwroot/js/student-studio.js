import { mountRubyChat } from "./ruby-chat.js";
import { addOceanButton, toggleWorkspaceTheme } from "./layout.js";
import { mountStudentVisuals } from "./student-visuals.js";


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
      if (!card.matches(":popover-open")) card.showPopover?.();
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
  addOceanButton(theme);
  function syncTheme() {
    const mode = document.documentElement.dataset.theme;
    body.dataset.rubyTheme = mode;
    theme.textContent = mode === "dark" ? "☾  Tối" : mode === "ocean" ? "☾" : "☀  Sáng";
    theme.setAttribute("aria-pressed", String(mode === "dark"));
    theme.setAttribute("aria-label", "Chế độ tối");
  }
  syncTheme();
  window.addEventListener("workspace-theme-change", syncTheme);
  theme.addEventListener("click", toggleWorkspaceTheme);

  const scene = document.createElement("button");
  scene.type = "button";
  scene.className = "ruby-scene";
  scene.title = "Mở khung chat nhanh RubyBot";
  scene.setAttribute("aria-label", scene.title);
  scene.setAttribute("aria-expanded", "false");
  scene.innerHTML =
    '<span class="ruby-bot" aria-hidden="true"><i></i><b>•‿•</b><em>✦</em></span>';

  body.append(scene);
  const toggleChat = mountRubyChat(scene, user);
  scene.addEventListener("click", toggleChat);

  mountStudentVisuals({ avatar, chip, loadProfile: !user.mustChangePassword });
}