// D7.2 - Trang thống kê cho Admin. API (đã có): /api/admin/stats/overview | logins/daily | logins | endpoints | requests.
import { api, requireLogin } from "../api.js";
import { initAppShell, requireAdmin } from "../app-shell.js";
import { columnChart, lineChart } from "../charts.js";
import { hideAlert, showAlert } from "../ui.js";

const OK_COLOR = "#2a78d6";     // dãy 1 - Thành công
const FAIL_COLOR = "#eb6834";   // dãy 2 - Thất bại (không dùng màu đỏ "lỗi" để tránh nhầm trạng thái)
const LOG_PAGE_SIZE = 20;
const REASONS = {
  USER_NOT_FOUND: "Không có tài khoản",
  WRONG_PASSWORD: "Sai mật khẩu",
  NOT_VERIFIED: "Chưa xác thực email",
  ACCOUNT_LOCKED: "Tài khoản bị khoá",
  TEMP_LOCKED: "Khoá tạm do nhập sai nhiều lần",
};

if (requireLogin() && requireAdmin()) {
  initAppShell();
  start();
}

const fmt = (n) => Number(n).toLocaleString("vi-VN");
const ddmm = (iso) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;
const ddmmyyyy = (iso) => `${ddmm(iso)}/${iso.slice(0, 4)}`;

function todayIso() {
  const d = new Date();
  return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
}

function addDays(iso, n) {
  const [y, m, d] = iso.split("-").map(Number);
  return new Date(Date.UTC(y, m - 1, d + n)).toISOString().slice(0, 10);
}

/** Rút gọn User-Agent thành "Edge 140", "Chrome 153", "Firefox 130", "Safari 18"…; không đoán được thì lấy từ đầu tiên. */
function shortAgent(ua) {
  if (!ua) return "";
  for (const [re, name] of [[/Edg\/(\d+)/, "Edge"], [/OPR\/(\d+)/, "Opera"], [/Firefox\/(\d+)/, "Firefox"],
    [/(?:Headless)?Chrome\/(\d+)/, "Chrome"], [/Version\/(\d+).*Safari/, "Safari"]]) {
    const m = ua.match(re);
    if (m) return `${name} ${m[1]}${/Mobile|Android|iPhone/.test(ua) ? " (điện thoại)" : ""}`;
  }
  return ua.split(/[\s/]/)[0].slice(0, 30);
}

function cell(text, className) {
  const td = document.createElement("td");
  if (className) td.className = className;
  td.textContent = text;
  return td;
}

function start() {
  const alertBox = document.getElementById("alert");
  const from = document.getElementById("from");
  const to = document.getElementById("to");
  const quick = [...document.querySelectorAll(".range-quick button")];
  let logPage = 1;

  function setRange(days) {
    to.value = todayIso();
    from.value = addDays(to.value, -(days - 1));
    for (const b of quick) b.setAttribute("aria-pressed", String(Number(b.dataset.days) === days));
  }

  const range = () => `from=${from.value}&to=${to.value}`;

  // ---------------- Tổng quan ----------------
  async function loadOverview() {
    const o = await api(`/api/admin/stats/overview?${range()}`);
    document.getElementById("k-login-ok").textContent = fmt(o.logins.success);
    document.getElementById("k-login-users").textContent = `${fmt(o.logins.distinctUsers)} tài khoản`;
    document.getElementById("k-login-fail").textContent = fmt(o.logins.failed);
    document.getElementById("k-new").textContent = fmt(o.newStudentRegistrations);
    document.getElementById("k-req").textContent = fmt(o.requests.total);
    document.getElementById("k-req-sub").textContent = `${fmt(o.requests.clientErrors)} lỗi do người dùng (4xx)`;
    document.getElementById("k-err").textContent = fmt(o.requests.serverErrors);
    document.getElementById("k-err-sub").textContent = `${o.requests.serverErrorRatePercent.toLocaleString("vi-VN", { maximumFractionDigits: 2 })}% số lượt gọi`;
    document.getElementById("k-ms").textContent = `${fmt(Math.round(o.requests.avgDurationMs))} ms`;
    document.getElementById("k-ms-sub").textContent = `lâu nhất ${fmt(o.requests.maxDurationMs)} ms`;
  }

  // ---------------- Đăng nhập theo ngày ----------------
  async function loadLogins() {
    const d = await api(`/api/admin/stats/logins/daily?${range()}`);
    lineChart(document.getElementById("login-chart"), {
      title: "Biểu đồ số lần đăng nhập thành công và thất bại theo ngày",
      labels: d.days.map((x) => ddmm(x.date)),
      series: [
        { name: "Thành công", values: d.days.map((x) => x.success), color: OK_COLOR },
        { name: "Thất bại", values: d.days.map((x) => x.failed), color: FAIL_COLOR },
      ],
    });
    document.getElementById("login-table").replaceChildren(...d.days.map((x) => {
      const tr = document.createElement("tr");
      tr.append(cell(ddmmyyyy(x.date)), cell(fmt(x.success), "num"), cell(fmt(x.failed), "num"), cell(fmt(x.distinctUsers), "num"));
      return tr;
    }));

    // Lý do thất bại: thanh ngang một màu, có số ngay bên cạnh
    const list = document.getElementById("reasons");
    const max = Math.max(1, ...d.failureReasons.map((r) => r.count));
    list.replaceChildren(...d.failureReasons.map((r) => {
      const li = document.createElement("li");
      const name = document.createElement("span");
      name.className = "reason-name";
      name.textContent = REASONS[r.reason] ?? r.reason;
      const track = document.createElement("span");
      track.className = "reason-track";
      const bar = document.createElement("span");
      bar.className = "reason-bar";
      bar.style.width = `${(r.count / max) * 100}%`;
      track.append(bar);
      const value = document.createElement("span");
      value.className = "reason-value";
      value.textContent = fmt(r.count);
      li.append(name, track, value);
      return li;
    }));
    if (d.failureReasons.length === 0) {
      const li = document.createElement("li");
      li.className = "sched-none";
      li.textContent = "Không có lần đăng nhập thất bại nào.";
      list.append(li);
    }
  }

  // ---------------- Theo giờ ----------------
  async function loadHours() {
    const r = await api(`/api/admin/stats/requests?${range()}`);
    const totals = Array.from({ length: 24 }, (_, h) => r.hours.find((x) => x.hour === h)?.total ?? 0);
    columnChart(document.getElementById("hour-chart"), {
      title: "Biểu đồ cột lượt gọi API theo giờ trong ngày",
      labels: totals.map((_, h) => `${h}h`),
      values: totals,
      color: OK_COLOR,
      valueName: "Lượt gọi",
    });
    const peak = Math.max(...totals);
    document.getElementById("peak").textContent = peak > 0
      ? `Giờ cao điểm: ${totals.map((v, h) => (v === peak ? `${h}h–${h + 1}h` : null)).filter(Boolean).join(", ")} (${fmt(peak)} lượt).`
      : "Chưa có lượt gọi nào.";
    document.getElementById("hour-table").replaceChildren(...totals.map((v, h) => {
      const tr = document.createElement("tr");
      tr.append(cell(`${h}h–${h + 1}h`), cell(fmt(v), "num"));
      return tr;
    }));
  }

  // ---------------- Chức năng ----------------
  async function loadEndpoints() {
    const sort = document.getElementById("ep-sort").value;
    const items = await api(`/api/admin/stats/endpoints?${range()}&sort=${sort}&top=20`);
    document.getElementById("ep-empty").hidden = items.length > 0;
    document.getElementById("ep-rows").replaceChildren(...items.map((e) => {
      const tr = document.createElement("tr");
      const name = document.createElement("td");
      const method = document.createElement("span");
      method.className = "badge badge-role";
      method.textContent = e.httpMethod;
      const route = document.createElement("code");
      route.textContent = e.routeTemplate;
      name.append(method, " ", route);
      tr.append(name, cell(fmt(e.calls), "num"), cell(fmt(e.distinctUsers), "num"),
        cell(fmt(Math.round(e.avgDurationMs)), "num"), cell(fmt(e.maxDurationMs), "num"),
        cell(fmt(e.clientErrors), "num"), cell(fmt(e.serverErrors), e.serverErrors ? "num is-warning" : "num"));
      return tr;
    }));
  }

  // ---------------- Nhật ký đăng nhập ----------------
  async function loadLog() {
    const params = new URLSearchParams({ from: from.value, to: to.value, page: String(logPage), pageSize: String(LOG_PAGE_SIZE) });
    const user = document.getElementById("log-user").value.trim();
    const result = document.getElementById("log-result").value;
    if (user) params.set("userId", user);
    if (result) params.set("isSuccess", result);
    const data = await api(`/api/admin/stats/logins?${params}`);
    const pages = Math.max(1, Math.ceil(data.totalCount / data.pageSize));
    document.getElementById("log-empty").hidden = data.totalCount > 0;
    document.getElementById("log-rows").replaceChildren(...data.items.map((x) => {
      const tr = document.createElement("tr");
      const when = `${x.attemptedAt.slice(11, 16)} ${ddmmyyyy(x.attemptedAt.slice(0, 10))}`;
      const res = document.createElement("td");
      const badge = document.createElement("span");
      badge.className = `badge ${x.isSuccess ? "badge-active" : "badge-locked"}`;
      badge.textContent = x.isSuccess ? "Thành công" : "Thất bại";
      res.append(badge);
      if (!x.isSuccess && x.failureReason) {
        const why = document.createElement("span");
        why.className = "cell-sub";
        why.textContent = REASONS[x.failureReason] ?? x.failureReason;
        res.append(why);
      }
      const ua = cell(shortAgent(x.userAgent), "ua");
      ua.title = x.userAgent ?? "";
      tr.append(cell(when), cell(x.usernameAttempted), res, cell(x.ipAddress ?? ""), ua);
      return tr;
    }));
    const pager = document.getElementById("log-pager");
    pager.hidden = pages <= 1;
    document.getElementById("log-page").textContent = `Trang ${logPage}/${pages}`;
    document.getElementById("log-prev").disabled = logPage <= 1;
    document.getElementById("log-next").disabled = logPage >= pages;
  }

  /** Kiểm tra khoảng ngày trước khi gọi API (máy chủ cũng kiểm tra lại: tối đa 90 ngày). */
  function rangeError() {
    if (!from.value || !to.value) return "Chọn đủ ngày bắt đầu và ngày kết thúc.";
    if (from.value > to.value) return "Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.";
    const days = (Date.parse(to.value) - Date.parse(from.value)) / 86400000 + 1;
    if (days > 90) return `Chỉ thống kê tối đa 90 ngày một lần (đang chọn ${days} ngày). Nhật ký chỉ được giữ 90 ngày.`;
    return null;
  }

  async function loadAll() {
    hideAlert(alertBox);
    const problem = rangeError();
    if (problem) {
      showAlert(alertBox, "error", problem);
      return;
    }
    try {
      await Promise.all([loadOverview(), loadLogins(), loadHours(), loadEndpoints(), loadLog()]);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  const guard = (fn) => async () => {
    hideAlert(alertBox);
    try {
      await fn();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  };

  for (const b of quick) {
    b.addEventListener("click", () => {
      setRange(Number(b.dataset.days));
      logPage = 1;
      loadAll();
    });
  }
  document.getElementById("range-form").addEventListener("submit", (e) => {
    e.preventDefault();
    for (const b of quick) b.setAttribute("aria-pressed", "false");
    logPage = 1;
    loadAll();
  });
  document.getElementById("ep-sort").addEventListener("change", guard(loadEndpoints));
  let timer = null;
  document.getElementById("log-user").addEventListener("input", () => {
    clearTimeout(timer);
    timer = setTimeout(() => { logPage = 1; guard(loadLog)(); }, 300);
  });
  document.getElementById("log-filter").addEventListener("submit", (e) => { e.preventDefault(); logPage = 1; guard(loadLog)(); });
  document.getElementById("log-result").addEventListener("change", () => { logPage = 1; guard(loadLog)(); });
  document.getElementById("log-prev").addEventListener("click", () => { logPage -= 1; guard(loadLog)(); });
  document.getElementById("log-next").addEventListener("click", () => { logPage += 1; guard(loadLog)(); });

  setRange(7);
  loadAll();
}
