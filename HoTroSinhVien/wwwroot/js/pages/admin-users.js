// D7 - UC13 Quản lý người dùng (chỉ Admin). API: /api/admin/users, /api/admin/admins, /api/admin/stats/overview, /api/admin/presence/online.
// Mật khẩu tạm do Admin tự đặt và báo trực tiếp cho người dùng; API không bao giờ trả mật khẩu về,
// trang này cũng không lưu mật khẩu ở đâu (xoá khỏi ô nhập ngay sau khi gửi).
import { api, requireLogin, session } from "../api.js";
import { initAppShell, requireAdmin } from "../app-shell.js";
import { clearErrors, handleFormError, hideAlert, setBusy, showAlert } from "../ui.js";

const PAGE_SIZE = 20;
const STATUS = {
  ACTIVE: ["Hoạt động", "badge-active"],
  PENDING: ["Chờ xác thực email", "badge-pending"],
  LOCKED: ["Đã khoá", "badge-locked"],
};
const ROLE = { STUDENT: "Sinh viên", ADMIN: "Quản trị viên" };

if (requireLogin() && requireAdmin()) {
  initAppShell();
  start();
}

/** "2026-11-12T21:05:00" (giờ VN từ máy chủ) -> "21:05 12/11/2026". */
function formatDateTime(value) {
  if (!value) return "";
  const [date, time] = value.split("T");
  const [y, m, d] = date.split("-");
  return `${time.slice(0, 5)} ${d}/${m}/${y}`;
}

/** Đang bị khoá tạm vì nhập sai mật khẩu nhiều lần? (LockedUntil còn hiệu lực) */
function isTempLocked(u) {
  return Boolean(u.lockedUntil) && new Date(u.lockedUntil) > new Date();
}

/** Mật khẩu ngẫu nhiên 12 ký tự, chắc chắn có chữ và số; bỏ ký tự dễ nhầm (0/O, 1/l/I). */
function randomPassword() {
  const letters = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ";
  const digits = "23456789";
  const all = letters + digits;
  const bytes = crypto.getRandomValues(new Uint32Array(12));
  const chars = [...bytes].map((b, i) => (i === 0 ? letters : i === 1 ? digits : all)[b % (i === 0 ? letters.length : i === 1 ? digits.length : all.length)]);
  // xáo trộn để chữ và số không cố định ở 2 vị trí đầu
  for (let i = chars.length - 1; i > 0; i--) {
    const j = crypto.getRandomValues(new Uint32Array(1))[0] % (i + 1);
    [chars[i], chars[j]] = [chars[j], chars[i]];
  }
  return chars.join("");
}

function el(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined && text !== null) node.textContent = text;
  return node;
}

function start() {
  const me = session.user?.userId?.toLowerCase();
  const alertBox = document.getElementById("alert");
  const rows = document.getElementById("user-rows");
  const table = document.getElementById("user-table");
  const summary = document.getElementById("summary");
  const searchInput = document.getElementById("search");
  const roleFilter = document.getElementById("role-filter");
  const statusFilter = document.getElementById("status-filter");
  const pager = document.getElementById("pager");
  const prev = document.getElementById("prev");
  const next = document.getElementById("next");
  const pageInfo = document.getElementById("page-info");
  let page = 1;

  // ---------------- Tổng quan ----------------
  async function loadStats() {
    try {
      const [o, online] = await Promise.all([api("/api/admin/stats/overview"), api("/api/admin/presence/online")]);
      const a = o.accounts;
      document.getElementById("st-students").textContent = a.students;
      document.getElementById("st-students-sub").textContent = `${a.activeStudents} đang hoạt động`;
      document.getElementById("st-pending").textContent = a.pendingStudents;
      document.getElementById("st-locked").textContent = a.lockedStudents;
      document.getElementById("st-admins").textContent = a.admins;
      document.getElementById("st-online").textContent = online.onlineUsers ?? o.onlineUsersNow;
      document.getElementById("st-online-sub").textContent = `${online.onlineBrowsers ?? o.onlineBrowsersNow} trình duyệt`;
    } catch {
      document.getElementById("stats").hidden = true;   // thống kê lỗi không làm hỏng trang
    }
  }

  // ---------------- Danh sách ----------------
  function actionButton(text, onClick, extra = "", label = text) {
    const b = el("button", `button button-link ${extra}`.trim(), text);
    b.type = "button";
    b.setAttribute("aria-label", label);
    b.addEventListener("click", onClick);
    return b;
  }

  function render(data) {
    const totalPages = Math.max(1, Math.ceil(data.totalCount / data.pageSize));
    summary.textContent = data.totalCount ? `${data.totalCount} tài khoản` : "Không có tài khoản nào khớp bộ lọc.";
    table.hidden = data.totalCount === 0;

    rows.replaceChildren(...data.items.map((u) => {
      const tr = el("tr");
      const isMe = u.userId.toLowerCase() === me;

      const account = el("td", "wrap");
      account.append(el("strong", null, u.userId), " ", el("span", "badge badge-role", ROLE[u.role] ?? u.role));
      account.append(el("p", "cell-sub", u.fullName), el("p", "cell-sub", u.email));

      const status = el("td");
      const [text, cls] = STATUS[u.status] ?? [u.status, "badge-role"];
      status.append(el("span", `badge ${cls}`, text));
      if (u.status === "ACTIVE" && isTempLocked(u)) {
        status.append(el("p", "cell-sub is-warning", `Khoá tạm (nhập sai mật khẩu) đến ${formatDateTime(u.lockedUntil)}`));
      }
      if (u.mustChangePassword) status.append(el("p", "cell-sub", "Phải đổi mật khẩu"));

      const last = el("td", null, u.lastLoginAt ? formatDateTime(u.lastLoginAt) : "Chưa đăng nhập");

      const actions = el("td");
      const box = el("div", "row-actions");
      if (isMe) {
        box.append(el("span", "cell-sub", "Tài khoản của bạn"));
      } else {
        if (u.status === "LOCKED" || isTempLocked(u)) {
          box.append(actionButton("Mở khoá", () => unlock(u), "", `Mở khoá ${u.userId}`));
        } else if (u.status === "ACTIVE") {
          box.append(actionButton("Khoá", () => lock(u), "danger", `Khoá ${u.userId}`));
        }
        if (u.status !== "PENDING") {
          box.append(actionButton("Mật khẩu tạm", () => openPassword(u), "", `Cấp mật khẩu tạm cho ${u.userId}`));
        }
      }
      actions.append(box);

      tr.append(account, status, last, actions);
      return tr;
    }));

    pager.hidden = totalPages <= 1;
    pageInfo.textContent = `Trang ${page}/${totalPages}`;
    prev.disabled = page <= 1;
    next.disabled = page >= totalPages;
  }

  async function load() {
    const params = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE) });
    const search = searchInput.value.trim();
    if (search) params.set("search", search);
    if (roleFilter.value) params.set("role", roleFilter.value);
    if (statusFilter.value) params.set("status", statusFilter.value);
    try {
      render(await api(`/api/admin/users?${params}`));
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  async function refreshAll(message) {
    await Promise.all([load(), loadStats()]);
    if (message) showAlert(alertBox, "success", message);
  }

  async function lock(u) {
    if (!window.confirm(`Khoá tài khoản ${u.userId} (${u.fullName})? Người này sẽ bị đăng xuất khỏi mọi thiết bị.`)) return;
    hideAlert(alertBox);
    try {
      const r = await api(`/api/admin/users/${encodeURIComponent(u.userId)}/lock`, { method: "POST" });
      await refreshAll(r.message);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  async function unlock(u) {
    hideAlert(alertBox);
    try {
      const r = await api(`/api/admin/users/${encodeURIComponent(u.userId)}/unlock`, { method: "POST" });
      await refreshAll(r.message);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  let searchTimer = null;
  searchInput.addEventListener("input", () => {
    clearTimeout(searchTimer);
    searchTimer = setTimeout(() => { page = 1; load(); }, 300);
  });
  document.getElementById("filter-form").addEventListener("submit", (e) => { e.preventDefault(); page = 1; load(); });
  for (const f of [roleFilter, statusFilter]) f.addEventListener("change", () => { page = 1; load(); });
  prev.addEventListener("click", () => { page -= 1; load(); });
  next.addEventListener("click", () => { page += 1; load(); });

  // ---------------- Cấp mật khẩu tạm ----------------
  const pwPanel = document.getElementById("pw-panel");
  const pwForm = document.getElementById("pw-form");
  const pwInput = document.getElementById("pw-password");
  const pwConfirm = document.getElementById("pw-confirm");
  const pwSubmit = document.getElementById("pw-submit");
  let pwTarget = null;

  function openPassword(u) {
    closeAdminForm();
    pwTarget = u;
    clearErrors(pwForm);
    pwInput.value = "";
    pwConfirm.value = "";
    document.getElementById("pw-title").textContent = `Cấp mật khẩu tạm cho ${u.userId}`;
    document.getElementById("pw-lead").textContent =
      `${u.fullName} sẽ bị đăng xuất khỏi mọi thiết bị và phải đổi mật khẩu ở lần đăng nhập kế tiếp. `
      + "Hãy báo mật khẩu tạm trực tiếp cho người đó, hệ thống không gửi đi."
      + (u.status === "LOCKED" ? " Tài khoản đang bị khoá: cần mở khoá thì mới đăng nhập được." : "");
    pwPanel.hidden = false;
    pwPanel.scrollIntoView({ block: "start" });
    pwInput.focus();
  }

  function closePassword() {
    pwTarget = null;
    pwInput.value = "";
    pwConfirm.value = "";
    pwPanel.hidden = true;
  }

  document.getElementById("pw-cancel").addEventListener("click", closePassword);
  document.getElementById("pw-generate").addEventListener("click", () => {
    const p = randomPassword();
    pwInput.value = p;
    pwConfirm.value = p;
    pwInput.select();
  });

  pwForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearErrors(pwForm);
    hideAlert(alertBox);
    setBusy(pwSubmit, true, "Đang cấp…");
    try {
      const r = await api(`/api/admin/users/${encodeURIComponent(pwTarget.userId)}/temporary-password`, {
        method: "POST",
        body: { temporaryPassword: pwInput.value, confirmTemporaryPassword: pwConfirm.value },
      });
      closePassword();
      await refreshAll(r.message);
    } catch (error) {
      handleFormError(pwForm, alertBox, error);
    } finally {
      setBusy(pwSubmit, false);
    }
  });

  // ---------------- Tạo quản trị viên ----------------
  const adminPanel = document.getElementById("admin-panel");
  const adminForm = document.getElementById("admin-form");
  const adminSubmit = document.getElementById("admin-submit");
  const aPassword = document.getElementById("a-password");
  const aConfirm = document.getElementById("a-confirm");

  function closeAdminForm() {
    adminForm.reset();
    adminPanel.hidden = true;
  }

  document.getElementById("admin-open").addEventListener("click", () => {
    closePassword();
    clearErrors(adminForm);
    adminForm.reset();
    adminPanel.hidden = false;
    adminPanel.scrollIntoView({ block: "start" });
    document.getElementById("a-userId").focus();
  });
  document.getElementById("admin-cancel").addEventListener("click", closeAdminForm);
  document.getElementById("admin-generate").addEventListener("click", () => {
    const p = randomPassword();
    aPassword.value = p;
    aConfirm.value = p;
    aPassword.select();
  });

  adminForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearErrors(adminForm);
    hideAlert(alertBox);
    setBusy(adminSubmit, true, "Đang tạo…");
    try {
      const created = await api("/api/admin/admins", {
        method: "POST",
        body: {
          userId: document.getElementById("a-userId").value.trim(),
          fullName: document.getElementById("a-fullName").value.trim(),
          email: document.getElementById("a-email").value.trim(),
          temporaryPassword: aPassword.value,
          confirmTemporaryPassword: aConfirm.value,
        },
      });
      closeAdminForm();
      roleFilter.value = "";
      statusFilter.value = "";
      searchInput.value = created.userId;
      page = 1;
      await refreshAll(`Đã tạo quản trị viên ${created.userId}. Người này phải đổi mật khẩu ở lần đăng nhập đầu.`);
    } catch (error) {
      handleFormError(adminForm, alertBox, error);
    } finally {
      setBusy(adminSubmit, false);
    }
  });

  refreshAll();
}
