// Trang Thông báo: hộp thông báo (mọi người dùng) + cài đặt nhắc lịch (UC09, chỉ sinh viên).
import { api, requireLogin, session } from "../api.js";
import { initSharedPageShell } from "../admin-shell.js";
import { setNotificationBadge } from "../app-shell.js";
import { clearErrors, handleFormError, hideAlert, setBusy, showAlert } from "../ui.js";

const PAGE_SIZE = 20;
const TYPE_TEXT = { ANNOUNCEMENT: "Thông báo chung", FEEDBACK: "Trả lời góp ý" };
const STATUS_TEXT = {
  PENDING: ["Đang chờ gửi email", "badge-pending"],
  SENT: ["Đã gửi email", "badge-active"],
  FAILED: ["Gửi email lỗi", "badge-locked"],
};

if (requireLogin()) {
  initSharedPageShell();
  start();
}

// "2026-11-10T16:45:00" -> "16:45 10/11/2026" (giờ VN do máy chủ trả, không đổi múi giờ).
function formatDateTime(value) {
  const [date, time] = value.split("T");
  const [y, m, d] = date.split("-");
  return `${time.slice(0, 5)} ${d}/${m}/${y}`;
}

function start() {
  const alertBox = document.getElementById("alert");
  const list = document.getElementById("notif-list");
  const empty = document.getElementById("notif-empty");
  const more = document.getElementById("load-more");
  const unreadOnly = document.getElementById("unread-only");
  let page = 1;

  // Hộp thông báo
  async function loadInbox(reset) {
    if (reset) page = 1;
    try {
      const data = await api(`/api/notifications?unreadOnly=${unreadOnly.checked}&page=${page}&pageSize=${PAGE_SIZE}`);
      if (reset) list.replaceChildren();
      for (const n of data.items) list.append(renderItem(n));
      empty.hidden = data.total > 0;
      empty.textContent = unreadOnly.checked ? "Không có thông báo chưa đọc." : "Chưa có thông báo nào.";
      more.hidden = page * PAGE_SIZE >= data.total;
      setNotificationBadge(data.unreadCount);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  function renderItem(n) {
    const li = document.createElement("li");
    li.className = `notif-item${n.isRead ? "" : " is-unread"}`;

    const body = document.createElement("div");
    const title = document.createElement("p");
    title.className = "notif-title";
    title.textContent = n.title;
    const content = document.createElement("p");
    content.className = "notif-content";
    content.textContent = n.content;
    const meta = document.createElement("p");
    meta.className = "notif-meta";
    meta.textContent = formatDateTime(n.createdAt);
    const kind = TYPE_TEXT[n.type];
    if (kind) {
      const badge = document.createElement("span");
      badge.className = "badge badge-today";
      badge.textContent = kind;
      meta.append(" ", badge);
    }
    const status = STATUS_TEXT[n.deliveryStatus];
    if (status) {
      const badge = document.createElement("span");
      badge.className = `badge ${status[1]}`;
      badge.textContent = status[0];
      meta.append(" ", badge);
    }
    body.append(title, content, meta);
    li.append(body);

    if (!n.isRead) {
      const read = document.createElement("button");
      read.type = "button";
      read.className = "button button-link";
      read.textContent = "Đã đọc";
      read.setAttribute("aria-label", `Đánh dấu đã đọc: ${n.title}`);
      read.addEventListener("click", async () => {
        try {
          await api(`/api/notifications/${n.id}/read`, { method: "POST" });
          li.classList.remove("is-unread");
          read.remove();
          const { unreadCount } = await api("/api/notifications/unread-count");
          setNotificationBadge(unreadCount);
          if (unreadOnly.checked) li.remove();
        } catch (error) {
          showAlert(alertBox, "error", error.message);
        }
      });
      li.append(read);
    }
    return li;
  }

  unreadOnly.addEventListener("change", () => loadInbox(true));
  more.addEventListener("click", () => {
    page += 1;
    loadInbox(false);
  });
  document.getElementById("read-all").addEventListener("click", async () => {
    hideAlert(alertBox);
    try {
      await api("/api/notifications/read-all", { method: "POST" });
      await loadInbox(true);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  });

  // Cài đặt nhắc lịch (sinh viên)
  if (session.user?.role === "STUDENT") {
    setupReminders(alertBox, () => loadInbox(true));
  }

  loadInbox(true);
}

async function setupReminders(alertBox, reloadInbox) {
  const panel = document.getElementById("remind-panel");
  const form = document.getElementById("remind-form");
  const enabled = document.getElementById("remind-enabled");
  const minutes = document.getElementById("remind-minutes");
  const emailHint = document.getElementById("remind-email");
  const save = document.getElementById("remind-save");
  const test = document.getElementById("remind-test");
  let email = "";

  function show(s) {
    enabled.checked = s.isEnabled;
    if (![...minutes.options].some((o) => Number(o.value) === s.minutesBefore)) {
      const o = document.createElement("option");
      o.value = String(s.minutesBefore);
      o.textContent = `${s.minutesBefore} phút`;
      minutes.append(o);
    }
    minutes.value = String(s.minutesBefore);
    form.querySelector(`input[name="channel"][value="${s.channel}"]`).checked = true;
    email = s.email;
    updateEmailHint();
  }

  function channel() {
    return form.querySelector('input[name="channel"]:checked')?.value ?? "WEB";
  }

  function updateEmailHint() {
    emailHint.textContent = channel() === "WEB" ? "" : `Email gửi tới: ${email}`;
  }

  for (const r of form.querySelectorAll('input[name="channel"]')) r.addEventListener("change", updateEmailHint);

  try {
    show(await api("/api/reminders/settings"));
    panel.hidden = false;
  } catch (error) {
    showAlert(alertBox, "error", error.message);
    return;
  }

  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearErrors(form);
    hideAlert(alertBox);
    setBusy(save, true, "Đang lưu…");
    try {
      const s = await api("/api/reminders/settings", {
        method: "PUT",
        body: { isEnabled: enabled.checked, minutesBefore: Number(minutes.value), channel: channel() },
      });
      show(s);
      showAlert(alertBox, "success", s.isEnabled
        ? `Đã bật nhắc lịch: nhắc trước ${minutes.selectedOptions[0].textContent}.`
        : "Đã tắt nhắc lịch.");
    } catch (error) {
      handleFormError(form, alertBox, error);
    } finally {
      setBusy(save, false);
    }
  });

  test.addEventListener("click", async () => {
    hideAlert(alertBox);
    setBusy(test, true, "Đang gửi…");
    try {
      const r = await api("/api/reminders/test", { method: "POST" });
      showAlert(alertBox, r.notification.deliveryStatus === "FAILED" ? "error" : "success", `${r.message} (Gửi theo cài đặt đã lưu.)`);
      await reloadInbox();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    } finally {
      setBusy(test, false);
    }
  });
}
