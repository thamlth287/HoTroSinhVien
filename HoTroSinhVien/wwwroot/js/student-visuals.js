import { api } from "./api.js";

const portraits = {
  MALE: {
    label: "Nam",
    head: "M15 19c0-7 4-11 10-11 5 0 8 2 10 5l-2 1v5l-2-3-3-2c-3 2-6 3-11 3v3z"
  },
  FEMALE: {
    label: "Nữ",
    head: "M11 32c3-4 3-8 4-14 1-7 5-11 10-11 7 0 10 5 11 12 0 5 1 9 4 13-4 2-8 2-11 1l-2-7 4-6-1-5c-3 3-7 5-12 5l3 8-2 5c-3 1-6 0-8-1z"
  },
  OTHER: { label: "Khác", head: "" }
};

function drawPortrait(avatar, gender) {
  const person = portraits[gender] ?? { label: "Chưa cập nhật", head: "" };
  let host = avatar.firstElementChild;
  if (!host) {
    host = document.createElement("span");
    avatar.append(host);
  }

  host.innerHTML = `
    <svg viewBox="0 0 48 48" aria-hidden="true" focusable="false">
      <circle cx="24" cy="24" r="24" fill="var(--portrait-bg)"/>
      <g fill="var(--portrait-ink)">
        <path d="M4 48c1-8 6-12 14-15l3-2v-4h6v4l3 2c8 3 13 7 14 15z"/>
        <ellipse cx="24" cy="20" rx="8.3" ry="10"/>
        <path d="${person.head}"/>
      </g>
    </svg>`;

  avatar.setAttribute("aria-label", `Thông tin cá nhân · ${person.label}`);
  avatar.title = `Thông tin cá nhân · ${person.label}`;

  const card = document.getElementById("ruby-card");
  if (card) {
    let line = card.querySelector("[data-profile-gender]");
    if (!line) {
      line = document.createElement("small");
      line.dataset.profileGender = "";
      card.insertBefore(line, card.querySelector("a"));
    }
    line.textContent = `Giới tính: ${person.label}`;
  }
}

function installBell(chip) {
  const link = chip?.querySelector("#notif-link");
  if (!link || link.querySelector(".student-bell")) return;

  // Thay phần biểu tượng, giữ nguyên link và badge số thông báo.
  for (const child of [...link.childNodes]) {
    if (child.nodeType === Node.TEXT_NODE || child.nodeName.toLowerCase() === "svg") {
      child.remove();
    }
  }

  link.insertAdjacentHTML("afterbegin", `
    <svg class="student-bell" viewBox="0 0 24 24"
         aria-hidden="true" focusable="false">
      <path fill="currentColor" d="M12 2a1.8 1.8 0 0 0-1.8 1.6
        C6.9 4.4 5 7 5 10.3v2.2c0 1.5-.6 2.8-1.7 4a1 1 0 0 0 .7 1.7h16
        a1 1 0 0 0 .7-1.7C19.6 15.3 19 14 19 12.5v-2.2
        c0-3.3-1.9-5.9-5.2-6.7A1.8 1.8 0 0 0 12 2Z"/>
      <path fill="currentColor" d="M9.3 19.5a2.8 2.8 0 0 0 5.4 0Z"/>
    </svg>`);

  link.title = "Thông báo";
  if (!link.hasAttribute("aria-label")) link.setAttribute("aria-label", "Thông báo");
}

export function mountStudentVisuals({ avatar, chip } = {}) {
  if (!document.getElementById("student-visuals-css")) {
    const css = document.createElement("link");
    css.id = "student-visuals-css";
    css.rel = "stylesheet";
    css.href = "/css/student-visuals.css";
    document.head.append(css);
  }

  installBell(chip);

  if (!avatar || avatar.dataset.portraitReady) return;
  avatar.dataset.portraitReady = "true";

  // V3 đã đọc /api/profile và cập nhật aria-label. Đồng bộ với kết quả đó.
  // Ba trạng thái Khác/chưa khai báo không thể phân biệt qua nhãn cũ.
  const fromLabel = () => {
    const label = avatar.getAttribute("aria-label") ?? "";
    if (label.endsWith("· Nam")) return "MALE";
    if (label.endsWith("· Nữ")) return "FEMALE";
    return null;
  };

  let gender = fromLabel();
  drawPortrait(avatar, gender);

  // Module cũ có thể cập nhật avatar sau lần vẽ đầu.
  const observer = new MutationObserver(() => {
    if (!avatar.querySelector("svg")) drawPortrait(avatar, gender ?? fromLabel());
  });
  observer.observe(avatar, { childList: true, subtree: true });

  api("/api/profile").then(profile => {
    gender = profile.gender ?? null;
    drawPortrait(avatar, gender);
  }).catch(() => {
    gender = fromLabel();
    drawPortrait(avatar, gender);
  });
}