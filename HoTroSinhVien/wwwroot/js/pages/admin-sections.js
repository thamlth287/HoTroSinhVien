import { api, requireLogin } from "../api.js";
import { initAppShell, requireAdmin } from "../app-shell.js";
import { clearErrors, handleFormError, hideAlert, setBusy, showAlert, showFieldErrors } from "../ui.js";

const PAGE_SIZE = 20;
const DAYS = [2, 3, 4, 5, 6, 7, 8];

const dayName = (d) => (d === 8 ? "Chủ nhật" : `Thứ ${d}`);
const hhmm = (t) => t.slice(0, 5);                       // "07:00:00" -> "07:00"
const ddmm = (iso) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`; // "2026-08-10" -> "10/08"

/** Ngày của thứ `day` trong tuần `week` (tuần 1 bắt đầu đúng ngày đầu học kỳ - luôn là thứ Hai). */
function dateOf(semesterStart, week, day) {
  const d = new Date(`${semesterStart}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() + (week - 1) * 7 + (day - 2));
  return d.toISOString().slice(0, 10);
}

function weeksOf(semester) {
  const days = (Date.parse(semester.endDate) - Date.parse(semester.startDate)) / 864e5 + 1;
  return Math.floor(days / 7);
}

function option(value, text, selected = false) {
  const o = document.createElement("option");
  o.value = String(value);
  o.textContent = text;
  o.selected = selected;
  return o;
}

if (requireLogin() && requireAdmin()) {
  initAppShell();

  const form = document.getElementById("section-form");
  const alertBox = document.getElementById("alert");
  const submit = document.getElementById("submit");
  const cancelEdit = document.getElementById("cancel-edit");
  const formTitle = document.getElementById("form-title");
  const semesterSelect = document.getElementById("semesterId");
  const courseInput = document.getElementById("courseCode");
  const courseOptions = document.getElementById("course-options");
  const sectionCodeInput = document.getElementById("sectionCode");
  const lecturerInput = document.getElementById("lecturerName");
  const cohortInput = document.getElementById("cohortGroup");
  const capacityInput = document.getElementById("capacity");
  const statusSelect = document.getElementById("status");
  const noteInput = document.getElementById("note");
  const sessionRows = document.getElementById("session-rows");
  const addSessionButton = document.getElementById("add-session");
  const weeksHint = document.getElementById("weeks-hint");

  const filterSemester = document.getElementById("filter-semester");
  const searchInput = document.getElementById("search");
  const cohortFilter = document.getElementById("filter-cohort");
  const filterForm = document.getElementById("filter-form");
  const rows = document.getElementById("section-rows");
  const table = document.getElementById("section-table");
  const summary = document.getElementById("summary");
  const pager = document.getElementById("pager");
  const prev = document.getElementById("prev");
  const next = document.getElementById("next");
  const pageInfo = document.getElementById("page-info");

  let semesters = [];
  let periods = [];
  let page = 1;
  let result = { items: [], totalCount: 0, totalPages: 0 };
  let editingId = null;
  let listRequest = 0;

  const semesterById = (id) => semesters.find((s) => s.id === Number(id));

  // ---------------------------------------------------------------- Buổi học

  function periodSelect(selected) {
    const select = document.createElement("select");
    for (const p of periods) {
      select.append(option(p.periodNo, `${p.periodNo} · ${hhmm(p.startTime)}`, p.periodNo === selected));
    }
    return select;
  }

  function weekSelect(max, selected) {
    const select = document.createElement("select");
    for (let w = 1; w <= max; w++) {
      select.append(option(w, `Tuần ${w}`, w === selected));
    }
    return select;
  }

  function labelled(text, control) {
    const wrap = document.createElement("div");
    wrap.className = "field";
    const label = document.createElement("label");
    label.textContent = text;
    const id = `s${crypto.randomUUID().slice(0, 8)}`;
    control.id = id;
    label.htmlFor = id;
    wrap.append(label, control);
    return wrap;
  }

  function currentWeeks() {
    const semester = semesterById(semesterSelect.value);
    return semester ? weeksOf(semester) : 20;
  }

  function addSessionRow(s = {}) {
    const weeks = currentWeeks();
    const row = document.createElement("div");
    row.className = "session-row";

    const day = document.createElement("select");
    for (const d of DAYS) day.append(option(d, dayName(d), d === (s.dayOfWeek ?? 2)));
    const from = periodSelect(s.startPeriod ?? 1);
    const to = periodSelect(s.endPeriod ?? 3);
    const room = document.createElement("input");
    room.maxLength = 50;
    room.value = s.room ?? "";
    room.placeholder = "VD: TA1-301";
    const type = document.createElement("select");
    type.append(option("THEORY", "Lý thuyết", (s.sessionType ?? "THEORY") === "THEORY"),
      option("PRACTICE", "Thực hành", s.sessionType === "PRACTICE"));
    const weekFrom = weekSelect(weeks, Math.min(s.startWeek ?? 1, weeks));
    const weekTo = weekSelect(weeks, Math.min(s.endWeek ?? weeks, weeks));

    const dates = document.createElement("p");
    dates.className = "session-dates";

    const remove = document.createElement("button");
    remove.type = "button";
    remove.className = "button button-link danger";
    remove.textContent = "Xoá buổi";
    remove.addEventListener("click", () => {
      row.remove();
      renumber();
    });

    row.append(labelled("Thứ", day), labelled("Từ tiết", from), labelled("Đến tiết", to),
      labelled("Phòng", room), labelled("Loại", type), labelled("Từ tuần", weekFrom), labelled("Đến tuần", weekTo),
      remove, dates);
    row.controls = { day, from, to, room, type, weekFrom, weekTo, dates };
    for (const c of [day, from, to, weekFrom, weekTo]) c.addEventListener("change", () => updateDates(row));
    sessionRows.append(row);
    updateDates(row);
    renumber();
  }

  function updateDates(row) {
    const semester = semesterById(semesterSelect.value);
    const c = row.controls;
    if (!semester) {
      c.dates.textContent = "";
      return;
    }
    const day = Number(c.day.value);
    const startP = periods.find((p) => p.periodNo === Number(c.from.value));
    const endP = periods.find((p) => p.periodNo === Number(c.to.value));
    c.dates.textContent = `${dayName(day)} ${hhmm(startP.startTime)}–${hhmm(endP.endTime)}, từ ${ddmm(dateOf(semester.startDate, Number(c.weekFrom.value), day))} đến ${ddmm(dateOf(semester.startDate, Number(c.weekTo.value), day))}`;
  }

  function renumber() {
    [...sessionRows.children].forEach((row, i) => row.setAttribute("aria-label", `Buổi ${i + 1}`));
  }

  // Đổi học kỳ -> cập nhật số tuần của các ô chọn tuần, giữ lựa chọn cũ nếu còn hợp lệ
  semesterSelect.addEventListener("change", () => {
    const sessions = readSessions();
    sessionRows.replaceChildren();
    sessions.forEach((s) => addSessionRow(s));
    updateWeeksHint();
  });

  function updateWeeksHint() {
    const semester = semesterById(semesterSelect.value);
    weeksHint.textContent = semester
      ? `${semester.displayName}: ${weeksOf(semester)} tuần, từ ${ddmm(semester.startDate)}/${semester.startDate.slice(0, 4)} đến ${ddmm(semester.endDate)}/${semester.endDate.slice(0, 4)}. Tuần 1 bắt đầu ngày đầu học kỳ.`
      : "";
  }

  function readSessions() {
    return [...sessionRows.children].map((row) => {
      const c = row.controls;
      return {
        dayOfWeek: Number(c.day.value),
        startPeriod: Number(c.from.value),
        endPeriod: Number(c.to.value),
        room: c.room.value.trim() || null,
        sessionType: c.type.value,
        startWeek: Number(c.weekFrom.value),
        endWeek: Number(c.weekTo.value),
      };
    });
  }

  addSessionButton.addEventListener("click", () => addSessionRow());

  // ---------------------------------------------------------------- Chọn môn (gợi ý theo mã/tên)

  let courseTimer;
  courseInput.addEventListener("input", () => {
    clearTimeout(courseTimer);
    courseTimer = setTimeout(async () => {
      const keyword = courseInput.value.trim();
      if (keyword.length < 2) return;
      try {
        const found = await api(`/api/courses?${new URLSearchParams({ search: keyword, pageSize: "20" })}`);
        courseOptions.replaceChildren(...found.items.map((c) => option(c.code, c.name)));
      } catch {
        // gợi ý lỗi thì thôi, khi lưu sẽ kiểm tra lại
      }
    }, 300);
  });

  async function resolveCourseId() {
    const code = courseInput.value.trim().toUpperCase();
    if (!code) return null;
    const found = await api(`/api/courses?${new URLSearchParams({ search: code, pageSize: "100" })}`);
    return found.items.find((c) => c.code === code)?.id ?? null;
  }

  // ---------------------------------------------------------------- Danh sách

  function cell(text, className) {
    const td = document.createElement("td");
    td.textContent = text;
    if (className) td.className = className;
    return td;
  }

  function stacked(main, sub) {
    const td = document.createElement("td");
    td.className = "wrap";
    const strong = document.createElement("strong");
    strong.textContent = main;
    td.append(strong);
    if (sub) {
      const small = document.createElement("span");
      small.className = "cell-sub";
      small.textContent = sub;
      td.append(small);
    }
    return td;
  }

  function actionButton(label, onClick, extraClass = "") {
    const button = document.createElement("button");
    button.type = "button";
    button.className = `button button-link ${extraClass}`.trim();
    button.textContent = label;
    button.addEventListener("click", onClick);
    return button;
  }

  function render() {
    const { items, totalCount, totalPages } = result;
    const filtered = searchInput.value.trim() !== "" || cohortFilter.value.trim() !== "";
    table.hidden = items.length === 0;
    summary.textContent = totalCount === 0
      ? (filtered ? "Không có lớp nào khớp bộ lọc." : "Học kỳ này chưa có lớp học phần nào.")
      : `${totalCount} lớp học phần.`;

    rows.replaceChildren(...items.map((s) => {
      const tr = document.createElement("tr");
      tr.classList.toggle("is-editing", s.id === editingId);

      const schedule = document.createElement("td");
      const list = document.createElement("ul");
      list.className = "schedule-list";
      for (const x of s.sessions) {
        const li = document.createElement("li");
        li.textContent = `${x.dayName}, tiết ${x.startPeriod}–${x.endPeriod} (${hhmm(x.startTime)}–${hhmm(x.endTime)})`
          + `${x.room ? ` · ${x.room}` : ""}${x.sessionType === "PRACTICE" ? " · TH" : ""}`
          + ` · tuần ${x.startWeek}–${x.endWeek} (${ddmm(x.firstDate)}–${ddmm(x.lastDate)})`;
        list.append(li);
      }
      schedule.append(list);

      const status = document.createElement("td");
      const badge = document.createElement("span");
      badge.className = s.status === "CANCELLED" ? "badge badge-cancelled" : "badge badge-active";
      badge.textContent = s.status === "CANCELLED" ? "Huỷ" : "Dự kiến mở";
      status.append(badge);

      const actions = document.createElement("td");
      const box = document.createElement("div");
      box.className = "row-actions";
      box.append(actionButton("Sửa", () => startEdit(s)), actionButton("Xoá", () => remove(s), "danger"));
      actions.append(box);

      // D4.4: lớp tự lấy từ QLĐT khi sinh viên đồng bộ. Admin sửa lớp này thì lớp thành của Admin.
      const sub = [s.lecturerName, s.capacity ? `${s.capacity} SV` : null, s.source === "QLDT" ? "Lấy từ QLĐT" : null]
        .filter(Boolean).join(" · ");
      tr.append(stacked(s.courseCode, s.courseName), stacked(s.sectionCode, sub), schedule,
        cell(s.cohortGroup ?? "—"), status, actions);
      return tr;
    }));

    pager.hidden = totalPages <= 1;
    pageInfo.textContent = `Trang ${page}/${totalPages}`;
    prev.disabled = page <= 1;
    next.disabled = page >= totalPages;
  }

  async function load() {
    const requestNo = ++listRequest;
    const params = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE) });
    if (filterSemester.value) params.set("semesterId", filterSemester.value);
    if (searchInput.value.trim()) params.set("search", searchInput.value.trim());
    if (cohortFilter.value.trim()) params.set("cohortGroup", cohortFilter.value.trim());
    try {
      const data = await api(`/api/sections?${params}`);
      if (requestNo !== listRequest) return; // kết quả cũ về muộn
      result = data;
      if (result.items.length === 0 && page > 1) {
        page = Math.max(1, result.totalPages);
        return load();
      }
      render();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  let searchTimer;
  for (const input of [searchInput, cohortFilter]) {
    input.addEventListener("input", () => {
      clearTimeout(searchTimer);
      searchTimer = setTimeout(() => { page = 1; load(); }, 300);
    });
  }
  filterSemester.addEventListener("change", () => { page = 1; load(); });
  filterForm.addEventListener("submit", (e) => { e.preventDefault(); page = 1; load(); });
  prev.addEventListener("click", () => { page -= 1; load(); });
  next.addEventListener("click", () => { page += 1; load(); });

  // ---------------------------------------------------------------- Thêm / sửa

  function resetForm() {
    editingId = null;
    form.reset();
    semesterSelect.value = filterSemester.value;
    sessionRows.replaceChildren();
    addSessionRow();
    updateWeeksHint();
    formTitle.textContent = "Thêm lớp học phần";
    submit.textContent = "Thêm lớp học phần";
    cancelEdit.hidden = true;
    clearErrors(form);
    render();
  }

  function startEdit(s) {
    editingId = s.id;
    clearErrors(form);
    hideAlert(alertBox);
    semesterSelect.value = String(s.semesterId);
    courseInput.value = s.courseCode;
    sectionCodeInput.value = s.sectionCode;
    lecturerInput.value = s.lecturerName ?? "";
    cohortInput.value = s.cohortGroup ?? "";
    capacityInput.value = s.capacity ?? "";
    statusSelect.value = s.status;
    noteInput.value = s.note ?? "";
    sessionRows.replaceChildren();
    s.sessions.forEach((x) => addSessionRow(x));
    updateWeeksHint();
    formTitle.textContent = `Sửa lớp ${s.sectionCode}`;
    submit.textContent = "Lưu thay đổi";
    cancelEdit.hidden = false;
    render();
    form.scrollIntoView({ behavior: "smooth", block: "start" });
  }

  cancelEdit.addEventListener("click", resetForm);

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    clearErrors(form);
    hideAlert(alertBox);

    const sessions = readSessions();
    if (sessions.length === 0) {
      showAlert(alertBox, "error", "Vui lòng thêm ít nhất 1 buổi học.");
      return;
    }
    const wrong = sessions.findIndex((s) => s.endPeriod < s.startPeriod || s.endWeek < s.startWeek);
    if (wrong >= 0) {
      showAlert(alertBox, "error", `Buổi ${wrong + 1}: tiết/tuần kết thúc phải sau hoặc bằng tiết/tuần bắt đầu.`);
      return;
    }
    const capacityText = capacityInput.value.trim();
    if (capacityInput.validity.badInput || (capacityText && !Number.isInteger(Number(capacityText)))) {
      showFieldErrors(form, { capacity: ["Sĩ số phải là số nguyên từ 1 đến 1000."] });
      return;
    }

    setBusy(submit, true, "Đang lưu...");
    try {
      const courseId = await resolveCourseId();
      if (!courseId) {
        setBusy(submit, false);
        showFieldErrors(form, { courseCode: ["Không có môn này trong danh mục. Thêm môn ở trang Môn học trước."] });
        return;
      }
      const body = {
        semesterId: Number(semesterSelect.value),
        courseId,
        sectionCode: sectionCodeInput.value.trim(),
        lecturerName: lecturerInput.value.trim() || null,
        capacity: capacityText ? Number(capacityText) : null,
        status: statusSelect.value,
        cohortGroup: cohortInput.value.trim() || null,
        note: noteInput.value.trim() || null,
        sessions,
      };
      const isEdit = editingId !== null;
      const saved = isEdit
        ? await api(`/api/admin/sections/${editingId}`, { method: "PUT", body })
        : await api("/api/admin/sections", { method: "POST", body });
      setBusy(submit, false);
      filterSemester.value = String(saved.semesterId);
      resetForm();
      showAlert(alertBox, "success", `${isEdit ? "Đã lưu" : "Đã thêm"} lớp ${saved.sectionCode}.`);
      await load();
    } catch (error) {
      setBusy(submit, false);
      handleFormError(form, alertBox, error);
    }
  });

  async function remove(s) {
    if (!window.confirm(`Xoá lớp ${s.sectionCode}? Các buổi học của lớp cũng bị xoá.`)) return;
    hideAlert(alertBox);
    try {
      const response = await api(`/api/admin/sections/${s.id}`, { method: "DELETE" });
      if (editingId === s.id) resetForm();
      showAlert(alertBox, "success", response.message);
      await load();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  // ---------------------------------------------------------------- Nhập file lịch học toàn khóa

  const importForm = document.getElementById("import-form");
  const importFile = document.getElementById("import-file");
  const importCheck = document.getElementById("import-check");
  const importSave = document.getElementById("import-save");
  const importAlert = document.getElementById("import-alert");
  const importResult = document.getElementById("import-result");
  const importSummary = document.getElementById("import-summary");
  const importSheets = document.getElementById("import-sheets");
  const importErrorsBox = document.getElementById("import-errors-box");
  const importErrors = document.getElementById("import-errors");
  const importWarnings = document.getElementById("import-warnings");
  const importCoursesBox = document.getElementById("import-courses-box");
  const importCoursesTitle = document.getElementById("import-courses-title");
  const importCourses = document.getElementById("import-courses");
  const MAX_FILE_BYTES = 2 * 1024 * 1024;

  function resetImport() {
    importResult.hidden = true;
    importSave.hidden = true;
    hideAlert(importAlert);
  }
  importFile.addEventListener("change", resetImport);

  function listItem(text) {
    const li = document.createElement("li");
    li.textContent = text;
    return li;
  }

  function renderImport(report) {
    importSheets.replaceChildren(...report.sheets.map((sh) => {
      const tr = document.createElement("tr");
      tr.append(cell(sh.name), cell(String(sh.sections), "num"), cell(String(sh.sessions), "num"));
      return tr;
    }));

    importErrorsBox.hidden = report.errors.length === 0;
    importErrors.replaceChildren(...report.errors.map((e) => {
      const tr = document.createElement("tr");
      tr.className = "is-error";
      tr.append(cell(e.sheet), cell(String(e.rowNumber), "num"), cell(e.message, "error-text"));
      return tr;
    }));

    importWarnings.replaceChildren(...report.warnings.map(listItem));

    importCoursesBox.hidden = report.coursesCreated.length === 0;
    importCoursesTitle.textContent = `${report.coursesCreated.length} môn chưa có trong danh mục sẽ được thêm (bấm để xem)`;
    importCourses.replaceChildren(...report.coursesCreated.map((c) =>
      listItem(`${c.code} – ${c.name}${c.credits ? ` (${c.credits} TC)` : ""}`)));

    const semester = semesters.find((x) => x.name === report.semesterName);
    const label = semester ? semester.displayName : report.semesterName;
    const counts = `${label}: ${report.sectionsCreated} lớp mới, ${report.sectionsUpdated} lớp cập nhật, ${report.sessionsTotal} buổi học`;
    if (report.saved) {
      importSummary.textContent = `Đã lưu. ${counts}.`;
      importSave.hidden = true;
    } else if (report.errors.length > 0) {
      importSummary.textContent = `${counts}. File còn ${report.errors.length} lỗi - sửa trong file rồi tải lên lại, chưa lưu gì.`;
      importSave.hidden = true;
    } else {
      importSummary.textContent = `File hợp lệ. ${counts}. Kiểm tra lại rồi bấm Lưu.`;
      importSave.hidden = false;
    }
    importResult.hidden = false;
  }

  async function sendImport(dryRun, button) {
    hideAlert(importAlert);
    const file = importFile.files[0];
    if (!file) {
      showAlert(importAlert, "error", "Vui lòng chọn file Excel.");
      return;
    }
    if (file.size > MAX_FILE_BYTES) {
      showAlert(importAlert, "error", "File quá lớn, tối đa 2 MB.");
      return;
    }
    const body = new FormData();
    body.append("file", file);

    setBusy(button, true, dryRun ? "Đang kiểm tra..." : "Đang lưu...");
    try {
      const report = await api(`/api/admin/sections/import?dryRun=${dryRun}`, { method: "POST", body });
      setBusy(button, false);
      renderImport(report);
      if (report.saved) {
        importForm.reset();
        const semester = semesters.find((x) => x.name === report.semesterName);
        if (semester) filterSemester.value = String(semester.id);
        page = 1;
        await load();
      }
    } catch (error) {
      setBusy(button, false);
      resetImport();
      showAlert(importAlert, "error", error.message);
    }
  }

  importForm.addEventListener("submit", (event) => {
    event.preventDefault();
    sendImport(true, importCheck);
  });
  importSave.addEventListener("click", () => sendImport(false, importSave));

  // ---------------------------------------------------------------- Khởi động

  async function init() {
    try {
      [semesters, periods] = await Promise.all([api("/api/semesters"), api("/api/class-periods")]);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
      return;
    }
    if (semesters.length === 0) {
      showAlert(alertBox, "error", "Chưa có học kỳ nào. Tạo học kỳ ở trang Học kỳ trước.");
      form.hidden = true;
      return;
    }
    // Mặc định: học kỳ đang diễn ra, nếu không có thì học kỳ mới nhất
    const current = semesters.find((s) => s.isCurrent) ?? semesters[0];
    for (const select of [semesterSelect, filterSemester]) {
      select.replaceChildren(...semesters.map((s) => option(s.id, `${s.name} – ${s.displayName}`, s.id === current.id)));
    }
    resetForm();
    await load();
  }

  init();
}
