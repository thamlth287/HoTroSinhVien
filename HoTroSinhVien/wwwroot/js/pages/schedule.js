// D5 (UC08) - Tra cứu lịch học theo tuần. Dữ liệu từ GET /api/schedule/week?date=...
// Lịch = thời khoá biểu HỌC KỲ ĐANG HỌC lấy từ QLĐT (POST /api/qldt/timetable/sync), không phải phương án thử.
// D5.1 - Lịch cá nhân (học tiếng Anh ngoài, CLB…) theo học kỳ: /api/schedule/personal, báo trùng giờ với lớp trên trường.
// TÁCH RIÊNG với Lập lịch học (/api/plans): trang này không đọc/ghi phương án nào.
import { api, requireLogin, session } from "../api.js";
import { initAppShell } from "../app-shell.js";
import { setupCustomCourseForm } from "../custom-course-form.js";
import { addDays, renderItems, shortTime, viDate } from "../schedule-format.js";
import { clearErrors, handleFormError, hideAlert, queryParam, setBusy, showAlert } from "../ui.js";

const DATE_RE = /^\d{4}-\d{2}-\d{2}$/;

if (requireLogin()) {
  if (session.user?.role !== "STUDENT") {
    window.location.replace("/home.html");
  } else {
    initAppShell();
    start();
  }
}

/** "2026-11-10T09:30:00" (giờ VN, không múi giờ) -> "09:30 ngày 10/11/2026". */
function formatDateTime(value) {
  if (!value) return "";
  const [date, time] = value.split("T");
  return `${time.slice(0, 5)} ngày ${viDate(date)}`;
}

function start() {
  const alertBox = document.getElementById("alert");
  const weekBox = document.getElementById("week");
  const weekLine = document.getElementById("week-line");
  const syncStatus = document.getElementById("sync-status");
  const syncOpen = document.getElementById("sync-open");
  const syncForm = document.getElementById("sync-form");
  const syncCode = document.getElementById("sync-code");
  const syncPassword = document.getElementById("sync-password");
  const syncSubmit = document.getElementById("sync-submit");
  const pick = document.getElementById("pick-date");
  let current = null; // ngày đang xem (yyyy-MM-dd); null = hôm nay
  let personal = null;   // lịch cá nhân của học kỳ đang xem (+ chỗ trùng giờ)
  let periods = null;    // khung giờ các tiết, tải khi mở form lần đầu

  async function load(date, push) {
    hideAlert(alertBox);
    weekBox.setAttribute("aria-busy", "true");
    try {
      const data = await api(`/api/schedule/week${date ? `?date=${date}` : ""}`);
      current = data.date;
      pick.value = data.date;
      if (push) {
        const url = data.date === data.today ? location.pathname : `${location.pathname}?date=${data.date}`;
        history.replaceState(null, "", url);
      }
      render(data);
      if ((data.semester?.id ?? null) !== (personal?.semesterId ?? null)) {
        personal = data.semester ? await api(`/api/schedule/personal?semesterId=${data.semester.id}`) : null;
        personalForm.close();
        renderPersonal();
      }
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    } finally {
      weekBox.removeAttribute("aria-busy");
    }
  }

  function render(data) {
    const range = `${viDate(data.weekStart)} – ${viDate(data.weekEnd)}`;
    weekLine.textContent = data.semester && data.weekNo
      ? `Tuần ${data.weekNo}/${data.semester.weeks} · ${data.semester.displayName} · ${range}`
      : `Tuần ${range}`;

    syncStatus.classList.toggle("is-missing", Boolean(data.semester && !data.timetable));
    syncStatus.textContent = !data.semester
      ? "Tuần này ngoài học kỳ."
      : data.timetable
        ? `${data.timetable.sectionCount} lớp · cập nhật lần cuối lúc ${formatDateTime(data.timetable.syncedAt)}. Lịch trên QLĐT thay đổi (đổi phòng, thêm buổi…) thì cập nhật lại.`
        : "Chưa lấy thời khoá biểu học kỳ này.";

    if (data.message && !(data.semester && !data.timetable)) {
      showAlert(alertBox, "info", data.message);
    }

    weekBox.textContent = "";
    for (const day of data.days) {
      const card = document.createElement("section");
      card.className = `sched-day${day.isToday ? " is-today" : ""}${day.items.length ? "" : " is-empty"}`;
      card.setAttribute("aria-label", `${day.dayName} ${viDate(day.date)}`);

      const head = document.createElement("h2");
      head.className = "sched-day-head";
      const name = document.createElement("span");
      name.textContent = day.dayName;
      const date = document.createElement("span");
      date.className = "sched-date";
      date.textContent = viDate(day.date).slice(0, 5);
      head.append(name, date);
      if (day.isToday) {
        const badge = document.createElement("span");
        badge.className = "badge badge-active";
        badge.textContent = "Hôm nay";
        head.append(badge);
      }
      card.append(head);

      if (day.items.length) {
        card.append(renderItems(day.items));
      } else {
        const none = document.createElement("p");
        none.className = "sched-none";
        none.textContent = "Không có lịch";
        card.append(none);
      }
      weekBox.append(card);
    }
  }

  // ---- Cập nhật từ QLĐT: mỗi lần nhập mã SV + mật khẩu, không lưu ----
  function closeSync() {
    syncForm.hidden = true;
    syncPassword.value = "";
    syncOpen.hidden = false;
  }

  syncOpen.addEventListener("click", () => {
    clearErrors(syncForm);
    syncForm.hidden = false;
    syncOpen.hidden = true;
    syncCode.focus();
  });
  document.getElementById("sync-cancel").addEventListener("click", closeSync);

  syncForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearErrors(syncForm);
    hideAlert(alertBox);
    setBusy(syncSubmit, true, "Đang lấy từ QLĐT…");
    try {
      const data = await api("/api/qldt/timetable/sync", {
        method: "POST", body: { studentCode: syncCode.value.trim(), password: syncPassword.value },
      });
      closeSync();
      await load(current, false);
      const notes = data.warnings ?? [];
      showAlert(alertBox, notes.length ? "info" : "success",
        notes.length ? `${data.message} Ghi chú: ${notes.slice(0, 3).join(" ")}` : data.message);
    } catch (error) {
      syncPassword.value = "";
      handleFormError(syncForm, alertBox, error);
    } finally {
      setBusy(syncSubmit, false);
    }
  });

  // ---- D5.1 Lịch cá nhân ----
  const personalAdd = document.getElementById("personal-add");
  const personalHint = document.getElementById("personal-hint");
  const personalList = document.getElementById("personal-list");
  const HINT = personalHint.textContent;

  const personalForm = setupCustomCourseForm({
    prefix: "personal",
    alertBox,
    addText: "Thêm vào lịch",
    noun: "lịch cá nhân",
    onSave: async (body, editing) => {
      hideAlert(alertBox);
      const data = editing
        ? await api(`/api/schedule/personal/${editing.id}`, { method: "PUT", body })
        : await api(`/api/schedule/personal?semesterId=${personal.semesterId}`, { method: "POST", body });
      personalForm.close();
      personal = data;
      renderPersonal();
      await load(current, false);
      const saved = data.events.find((c) => (editing ? c.id === editing.id : c.name.toLowerCase() === body.name.toLowerCase()));
      const clashes = saved ? conflictsOf(saved.id) : [];
      const message = editing ? `Đã lưu "${body.name}".` : `Đã thêm "${body.name}" vào lịch.`;
      showAlert(alertBox, clashes.length ? "info" : "success",
        clashes.length ? `${message} Lưu ý trùng giờ: ${clashes.slice(0, 3).join("; ")}.` : message);
    },
  });

  /**
   * Các chỗ trùng của một lịch cá nhân, dạng chữ, gộp theo lớp + thứ + tiết:
   * "Thực tập cơ sở chuyên ngành-1-26 (C802) - Thứ 3, tiết 10–12, tuần 14, 16–20".
   */
  function conflictsOf(customId) {
    const groups = new Map();
    for (const c of personal?.conflicts ?? []) {
      const mine = (x) => x.kind === "PERSONAL" && x.id === customId;
      if (!mine(c.first) && !mine(c.second)) continue;
      const other = mine(c.first) ? c.second : c.first;
      const key = `${other.name} - ${c.dayName}, tiết ${c.fromPeriod}–${c.toPeriod}`;
      if (!groups.has(key)) groups.set(key, []);
      groups.get(key).push([c.fromWeek, c.toWeek]);
    }
    return [...groups].map(([key, weeks]) => {
      const text = weeks.sort((a, b) => a[0] - b[0]).map(([a, b]) => (a === b ? `${a}` : `${a}–${b}`)).join(", ");
      return `${key}, tuần ${text}`;
    });
  }

  function renderPersonal() {
    personalAdd.disabled = !personal;
    personalHint.textContent = personal ? HINT : "Tuần này ngoài học kỳ - chọn một tuần trong học kỳ để xem và thêm lịch cá nhân.";
    personalList.replaceChildren(...(personal?.events ?? []).map((c) => {
      const li = document.createElement("li");
      li.className = "personal-item";
      const info = document.createElement("div");
      const name = document.createElement("p");
      name.className = "personal-name";
      name.textContent = c.name;
      info.append(name);
      if (c.note) {
        const note = document.createElement("p");
        note.textContent = c.note;
        info.append(note);
      }
      for (const x of c.sessions) {
        const line = document.createElement("p");
        line.textContent = `${x.dayName}, tiết ${x.startPeriod}–${x.endPeriod} (${shortTime(x.startTime)}–${shortTime(x.endTime)})`
          + `${x.room ? ` · ${x.room}` : ""} · tuần ${x.startWeek}–${x.endWeek} (${viDate(x.firstDate).slice(0, 5)}–${viDate(x.lastDate).slice(0, 5)})`;
        info.append(line);
      }
      for (const clash of conflictsOf(c.id)) {
        const line = document.createElement("p");
        line.className = "personal-conflict";
        line.textContent = `Trùng giờ: ${clash}`;
        info.append(line);
      }

      const actions = document.createElement("div");
      actions.className = "actions";
      const edit = document.createElement("button");
      edit.type = "button";
      edit.className = "button button-link";
      edit.textContent = "Sửa";
      edit.setAttribute("aria-label", `Sửa ${c.name}`);
      edit.addEventListener("click", () => openPersonal(c));
      const remove = document.createElement("button");
      remove.type = "button";
      remove.className = "button button-link danger";
      remove.textContent = "Xoá";
      remove.setAttribute("aria-label", `Xoá ${c.name}`);
      remove.addEventListener("click", () => removePersonal(c));
      actions.append(edit, remove);

      li.append(info, actions);
      return li;
    }));
  }

  async function openPersonal(course = null) {
    if (!personal) return;
    try {
      periods ??= await api("/api/class-periods");
    } catch (error) {
      showAlert(alertBox, "error", error.message);
      return;
    }
    personalForm.open({
      weeks: personal.weeks,
      semesterStartDate: personal.semesterStartDate,
      semesterDisplayName: personal.semesterDisplayName,
      periods,
      defaultStartWeek: personal.currentWeek ?? 1,   // thêm mới: mặc định từ tuần hiện tại
    }, course);
  }

  async function removePersonal(c) {
    if (!window.confirm(`Xoá "${c.name}" khỏi lịch?`)) return;
    hideAlert(alertBox);
    try {
      personal = await api(`/api/schedule/personal/${c.id}`, { method: "DELETE" });
      if (personalForm.editing?.id === c.id) personalForm.close();
      renderPersonal();
      await load(current, false);
      showAlert(alertBox, "success", `Đã xoá "${c.name}".`);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  personalAdd.addEventListener("click", () => openPersonal());

  document.getElementById("prev-week").addEventListener("click", () => load(addDays(current, -7), true));
  document.getElementById("next-week").addEventListener("click", () => load(addDays(current, 7), true));
  document.getElementById("this-week").addEventListener("click", () => load(null, true));
  pick.addEventListener("change", () => {
    if (DATE_RE.test(pick.value)) load(pick.value, true);
  });

  renderPersonal();
  const initial = queryParam("date");
  load(initial && DATE_RE.test(initial) ? initial : null, false);
}
