// D4 (UC07) - Lập lịch học ảo: sinh viên tạo phương án thời khoá biểu, chọn lớp học phần, xem chỗ trùng lịch.
// Mọi dữ liệu gán bằng textContent (không innerHTML). Quyền thật kiểm tra ở API (chỉ STUDENT, chỉ phương án của mình).
import { api, requireLogin, session } from "../api.js";
import { initAppShell } from "../app-shell.js";
import { clearErrors, handleFormError, hideAlert, setBusy, showAlert } from "../ui.js";

const DAYS = [2, 3, 4, 5, 6, 7, 8];
const FIND_PAGE_SIZE = 10;
const COLORS = 8;                              // số màu khối lớp trong CSS (.tt-c0 ... .tt-c7)
const STORE_KEY = "htsv.plans.last";           // nhớ học kỳ/phương án đang xem (chỉ để tiện, mất cũng không sao)

const dayName = (d) => (d === 8 ? "Chủ nhật" : `Thứ ${d}`);
const hhmm = (t) => t.slice(0, 5);
const ddmm = (iso) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;

function dateOf(semesterStart, week, day) {
  const d = new Date(`${semesterStart}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() + (week - 1) * 7 + (day - 2));
  return d.toISOString().slice(0, 10);
}

/** Hai buổi trùng: cùng thứ, tiết giao nhau, tuần giao nhau. */
const sessionsOverlap = (a, b) =>
  a.dayOfWeek === b.dayOfWeek &&
  a.startPeriod <= b.endPeriod && b.startPeriod <= a.endPeriod &&
  a.startWeek <= b.endWeek && b.startWeek <= a.endWeek;

const sectionsOverlap = (x, y) => x.sessions.some((a) => y.sessions.some((b) => sessionsOverlap(a, b)));

function readStore() {
  try {
    return JSON.parse(localStorage.getItem(STORE_KEY)) ?? {};
  } catch {
    return {};
  }
}

function writeStore(value) {
  try {
    localStorage.setItem(STORE_KEY, JSON.stringify(value));
  } catch {
    // bỏ qua
  }
}

function el(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined && text !== null) node.textContent = text;
  return node;
}

function option(value, text, selected = false) {
  const o = el("option", null, text);
  o.value = String(value);
  o.selected = selected;
  return o;
}

function sessionLine(x) {
  return `${x.dayName}, tiết ${x.startPeriod}–${x.endPeriod} (${hhmm(x.startTime)}–${hhmm(x.endTime)})`
    + `${x.room ? ` · ${x.room}` : ""}${x.sessionType === "PRACTICE" ? " · TH" : ""}`
    + ` · tuần ${x.startWeek}–${x.endWeek} (${ddmm(x.firstDate)}–${ddmm(x.lastDate)})`;
}

function scheduleCell(section) {
  const td = el("td");
  const list = el("ul", "schedule-list");
  for (const x of section.sessions) list.append(el("li", null, sessionLine(x)));
  td.append(list);
  return td;
}

function stacked(main, sub, subClass = "cell-sub") {
  const td = el("td", "wrap");
  td.append(el("strong", null, main));
  for (const line of [].concat(sub).filter(Boolean)) td.append(el("span", subClass, line));
  return td;
}

if (requireLogin()) {
  if (session.user?.role !== "STUDENT") {
    window.location.replace("/home.html");   // trang chỉ cho sinh viên
  } else {
    initAppShell();
    start();
  }
}

function start() {
  const alertBox = document.getElementById("alert");
  const semesterSelect = document.getElementById("semester");
  const newForm = document.getElementById("new-plan-form");
  const newName = document.getElementById("new-plan-name");
  const newSubmit = document.getElementById("new-plan-submit");
  const plansEmpty = document.getElementById("plans-empty");
  const tabs = document.getElementById("plan-tabs");

  const planPanel = document.getElementById("plan-panel");
  const planName = document.getElementById("plan-name");
  const planSummary = document.getElementById("plan-summary");
  const planNote = document.getElementById("plan-note");
  const setPrimaryButton = document.getElementById("set-primary");
  const renameButton = document.getElementById("rename");
  const copyButton = document.getElementById("copy");
  const deleteButton = document.getElementById("delete");

  const editForm = document.getElementById("edit-form");
  const editName = document.getElementById("edit-name");
  const editNameLabel = document.getElementById("edit-name-label");
  const editNote = document.getElementById("edit-note");
  const editNoteField = document.getElementById("edit-note-field");
  const editSubmit = document.getElementById("edit-submit");
  const editCancel = document.getElementById("edit-cancel");

  const conflictsBox = document.getElementById("conflicts-box");
  const conflictsTitle = document.getElementById("conflicts-title");
  const conflictsList = document.getElementById("conflicts");
  const weekSelect = document.getElementById("week");
  const timetable = document.getElementById("timetable");
  const chosenEmpty = document.getElementById("chosen-empty");
  const chosenTable = document.getElementById("chosen-table");
  const chosenRows = document.getElementById("chosen-rows");

  const findPanel = document.getElementById("find-panel");
  const searchInput = document.getElementById("search");
  const cohortInput = document.getElementById("cohort");
  const findSummary = document.getElementById("find-summary");
  const findTable = document.getElementById("find-table");
  const findRows = document.getElementById("find-rows");
  const pager = document.getElementById("pager");
  const prev = document.getElementById("prev");
  const next = document.getElementById("next");
  const pageInfo = document.getElementById("page-info");

  let semesters = [];
  let periods = [];
  let plans = [];
  let plan = null;           // chi tiết phương án đang xem
  let editMode = null;       // "rename" | "copy"
  let findPage = 1;
  let regCourses = null;     // D4.3 - môn được đăng ký (QLĐT) của học kỳ đang xem
  let regRequest = 0;
  let findResult = { items: [], totalCount: 0, totalPages: 0 };
  let listRequest = 0;
  let planRequest = 0;
  let findRequest = 0;
  let busy = false;          // đang gửi thêm/bỏ lớp -> chặn bấm liên tiếp

  // ---------------------------------------------------------------- Danh sách phương án

  async function loadPlans(selectId) {
    const requestNo = ++listRequest;
    const semesterId = Number(semesterSelect.value);
    try {
      const data = await api(`/api/plans?semesterId=${semesterId}`);
      if (requestNo !== listRequest) return;
      plans = data;
      renderTabs();
      const wanted = plans.find((p) => p.id === selectId) ?? plans.find((p) => p.id === plan?.id) ?? plans[0];
      if (wanted) {
        if (wanted.id !== plan?.id) await loadPlan(wanted.id);
        else renderTabs();
      } else {
        plan = null;
        planPanel.hidden = true;
        findPanel.hidden = true;
      }
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  function renderTabs() {
    plansEmpty.hidden = plans.length > 0;
    // Đã có lịch đăng ký thật trên QLĐT -> hết giai đoạn thử: ẩn ô tạo phương án
    const registered = plans.some((p) => p.source === "QLDT");
    newForm.hidden = registered;
    document.getElementById("plans-registered").hidden = !registered;
    tabs.replaceChildren(...plans.map((p) => {
      const button = el("button", "plan-tab");
      button.type = "button";
      button.setAttribute("aria-pressed", String(p.id === plan?.id));
      const title = el("span", "plan-tab-name", p.name);
      if (p.isPrimary) {
        const star = el("span", "badge badge-active", "Chính");
        title.append(" ", star);
      }
      if (p.source === "QLDT") title.append(" ", el("span", "badge badge-qldt", "QLĐT"));
      const facts = [`${p.sectionCount} lớp`, `${p.totalCredits} TC`];
      if (p.customCourseCount > 0) facts.push(`${p.customCourseCount} môn cá nhân`);
      if (p.conflictCount > 0) facts.push(`${p.conflictCount} chỗ trùng`);
      const sub = el("span", p.conflictCount > 0 ? "plan-tab-sub is-warning" : "plan-tab-sub", facts.join(" · "));
      button.append(title, sub);
      button.addEventListener("click", () => {
        if (p.id !== plan?.id) loadPlan(p.id);
      });
      return button;
    }));
  }

  // ---------------------------------------------------------------- Một phương án

  async function loadPlan(id) {
    const requestNo = ++planRequest;
    try {
      const data = await api(`/api/plans/${id}`);
      if (requestNo !== planRequest) return;
      showPlan(data);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  function showPlan(data) {
    const changedPlan = data.id !== plan?.id;
    plan = data;
    writeStore({ semesterId: plan.semesterId, planId: plan.id });
    if (changedPlan) {
      closeEdit();
      closeCustom();
    }
    renderTabs();
    renderPlan(changedPlan);
    if (changedPlan) {
      findPage = 1;
      if (regCourses?.semesterId === plan.semesterId) {
        loadFind();
      } else {
        loadRegistrationCourses();   // tự gọi loadFind sau khi biết có danh sách QLĐT hay không
      }
    } else {
      renderFind();      // cập nhật nút Thêm/Đã chọn/Đổi lớp theo phương án mới
    }
  }

  function renderPlan(resetWeek) {
    planPanel.hidden = false;
    findPanel.hidden = false;
    planName.textContent = plan.name;
    if (plan.isPrimary) {
      planName.append(" ", el("span", "badge badge-active", "Phương án chính"));
    }
    planSummary.textContent = `${plan.semesterDisplayName} · ${plan.sections.length} lớp · ${plan.totalCredits} tín chỉ`
      + (plan.customCourses.length > 0 ? ` · ${plan.customCourses.length} môn cá nhân` : "")
      + (plan.conflicts.length > 0 ? ` · ${plan.conflicts.length} chỗ trùng lịch` : " · không trùng lịch")
      + (isQldtPlan() && plan.syncedAt ? ` · đồng bộ QLĐT lúc ${formatTime(plan.syncedAt)}` : "");
    planNote.hidden = !plan.note;
    planNote.textContent = plan.note ? `Ghi chú: ${plan.note}` : "";
    setPrimaryButton.hidden = plan.isPrimary || isQldtPlan();
    copyButton.hidden = isQldtPlan();      // đăng ký xong không tạo phương án thử nữa
    deleteButton.hidden = isQldtPlan();    // lịch thật chỉ đổi khi đồng bộ lại

    renderWeekOptions(resetWeek);
    renderConflicts();
    renderTimetable();
    renderChosen();
  }

  function renderWeekOptions(reset) {
    const previous = Number(weekSelect.value);
    const selected = reset || Number.isNaN(previous) || previous > plan.weeks
      ? (plan.currentWeek ?? 0)
      : previous;
    const options = [option(0, "Cả học kỳ", selected === 0)];
    for (let w = 1; w <= plan.weeks; w++) {
      const label = `Tuần ${w} (${ddmm(dateOf(plan.semesterStartDate, w, 2))}–${ddmm(dateOf(plan.semesterStartDate, w, 8))})`
        + (w === plan.currentWeek ? " · tuần này" : "");
      options.push(option(w, label, w === selected));
    }
    weekSelect.replaceChildren(...options);
  }

  const itemLabel = (ref) => (ref.kind === "CUSTOM" ? `${ref.name} (môn cá nhân)` : ref.name);
  const itemKey = (kind, id) => `${kind}:${id}`;

  /** Mọi mục của phương án (lớp của trường + môn cá nhân) dưới cùng một dạng để vẽ lưới và kiểm tra trùng. */
  function planItems() {
    return [
      ...plan.sections.map((s, index) => ({
        key: itemKey("SECTION", s.id), title: s.courseName, subtitle: s.sectionCode,
        sessions: s.sessions, colorClass: `tt-c${index % COLORS}`,
      })),
      ...plan.customCourses.map((c) => ({
        key: itemKey("CUSTOM", c.id), title: c.name, subtitle: "Môn cá nhân",
        sessions: c.sessions, colorClass: "tt-custom",
      })),
    ];
  }

  const isQldtPlan = () => plan?.source === "QLDT";

  function renderConflicts() {
    const list = plan.conflicts;
    conflictsBox.hidden = list.length === 0;
    conflictsTitle.textContent = `Có ${list.length} chỗ trùng lịch (phương án vẫn được lưu, bạn tự quyết định đổi lớp):`;
    conflictsList.replaceChildren(...list.map((c) => el("li", null,
      `${c.dayName}, tiết ${c.fromPeriod}–${c.toPeriod}, tuần ${c.fromWeek}–${c.toWeek}: `
      + `${itemLabel(c.first)} trùng ${itemLabel(c.second)}`)));
  }

  // ---------------------------------------------------------------- Lưới thời khoá biểu

  function renderTimetable() {
    const week = Number(weekSelect.value);
    const nodes = [];

    nodes.push(el("div", "tt-corner", week ? `Tuần ${week}` : ""));
    for (const d of DAYS) {
      const head = el("div", "tt-day");
      head.style.gridColumn = String(d);
      head.append(el("span", null, dayName(d)));
      if (week) head.append(el("span", "tt-date", ddmm(dateOf(plan.semesterStartDate, week, d))));
      nodes.push(head);
    }

    for (const p of periods) {
      const label = el("div", "tt-period");
      label.style.gridRow = String(p.periodNo + 1);
      label.append(el("strong", null, String(p.periodNo)), el("span", null, hhmm(p.startTime)));
      nodes.push(label);
      for (const d of DAYS) {
        const cellNode = el("div", "tt-cell");
        cellNode.style.gridRow = String(p.periodNo + 1);
        cellNode.style.gridColumn = String(d);
        nodes.push(cellNode);
      }
    }

    // Các buổi hiển thị trong tuần đang xem (0 = cả học kỳ).
    // Cùng lớp, cùng thứ, cùng tiết nhưng nhiều đợt tuần (VD tuần 1–3 và 5–9) -> gộp thành 1 khối.
    const groups = new Map();
    for (const item of planItems()) {
      for (const x of item.sessions) {
        if (week !== 0 && (x.startWeek > week || week > x.endWeek)) continue;
        const key = `${item.key}|${x.dayOfWeek}|${x.startPeriod}|${x.endPeriod}`;
        if (!groups.has(key)) {
          groups.set(key, {
            item, sessions: [], dayOfWeek: x.dayOfWeek, startPeriod: x.startPeriod, endPeriod: x.endPeriod,
          });
        }
        groups.get(key).sessions.push(x);
      }
    }
    const visible = [...groups.values()];

    // Chia làn: chỉ các khối chồng giờ nhau (cùng một cụm) mới chia nhỏ bề ngang
    for (const d of DAYS) {
      const items = visible.filter((v) => v.dayOfWeek === d)
        .sort((a, b) => a.startPeriod - b.startPeriod || b.endPeriod - a.endPeriod);
      let cluster = [];
      let laneEnds = [];
      let clusterEnd = 0;
      const closeCluster = () => {
        for (const item of cluster) item.lanes = laneEnds.length;
        cluster = [];
        laneEnds = [];
      };
      for (const item of items) {
        if (cluster.length > 0 && item.startPeriod > clusterEnd) closeCluster();
        let lane = laneEnds.findIndex((end) => end < item.startPeriod);
        if (lane === -1) {
          lane = laneEnds.length;
          laneEnds.push(0);
        }
        laneEnds[lane] = item.endPeriod;
        item.lane = lane;
        cluster.push(item);
        clusterEnd = Math.max(cluster.length === 1 ? 0 : clusterEnd, item.endPeriod);
      }
      closeCluster();
    }

    const weekRanges = (list) => [...list].sort((a, b) => a.startWeek - b.startWeek)
      .map((x) => (x.startWeek === x.endWeek ? `${x.startWeek}` : `${x.startWeek}–${x.endWeek}`)).join(", ");

    for (const v of visible) {
      // Trùng thật: buổi của lớp KHÁC cùng thứ, tiết giao, tuần giao
      const conflict = visible.some((o) => o.item.key !== v.item.key
        && o.sessions.some((a) => v.sessions.some((b) => sessionsOverlap(a, b))));
      const rooms = [...new Set(v.sessions.map((x) => x.room).filter(Boolean))].join(", ");
      const block = el("div", `tt-block ${v.item.colorClass}${conflict ? " is-conflict" : ""}${v.lanes >= 3 ? " is-narrow" : ""}`);
      block.style.gridColumn = String(v.dayOfWeek);
      block.style.gridRow = `${v.startPeriod + 1} / ${v.endPeriod + 2}`;
      block.style.setProperty("--lane", String(v.lane));
      block.style.setProperty("--lanes", String(v.lanes));
      block.title = [v.item.title, v.item.subtitle, ...v.sessions.map(sessionLine)]
        .concat(conflict ? ["TRÙNG LỊCH"] : []).join("\n");
      block.append(el("strong", "tt-block-name", `${conflict ? "⚠ " : ""}${v.item.title}`));
      block.append(el("span", null, `T${v.startPeriod}–${v.endPeriod}${rooms ? ` · ${rooms}` : ""}`));
      if (week === 0) block.append(el("span", null, `Tuần ${weekRanges(v.sessions)}`));
      nodes.push(block);
    }

    timetable.replaceChildren(...nodes);
    timetable.setAttribute("aria-label", visible.length === 0
      ? (week ? `Tuần ${week} không có buổi học nào.` : "Phương án chưa có buổi học nào.")
      : `${visible.length} buổi học${week ? ` trong tuần ${week}` : ""}.`);
  }

  weekSelect.addEventListener("change", renderTimetable);

  // ---------------------------------------------------------------- Bảng lớp đã chọn

  function renderChosen() {
    const total = plan.sections.length + plan.customCourses.length;
    chosenEmpty.hidden = total > 0;
    chosenTable.hidden = total === 0;
    const conflicted = new Set(plan.conflicts.flatMap((c) =>
      [itemKey(c.first.kind, c.first.id), itemKey(c.second.kind, c.second.id)]));

    const sectionRows = plan.sections.map((s, index) => {
      const tr = el("tr");
      const course = stacked(s.courseCode, [s.courseName, s.credits ? `${s.credits} tín chỉ` : "Chưa rõ tín chỉ"]);
      course.prepend(el("span", `tt-dot tt-c${index % COLORS}`));
      const clash = conflicted.has(itemKey("SECTION", s.id));
      const notes = [s.lecturerName];
      if (s.status === "CANCELLED") notes.push("Lớp đã bị huỷ - hãy chọn lớp khác");
      if (clash) notes.push("Trùng lịch");
      const sectionCell = stacked(s.sectionCode, notes.filter(Boolean));
      if (s.status === "CANCELLED" || clash) sectionCell.classList.add("is-warning");

      const actions = el("td");
      const box = el("div", "row-actions");
      const remove = el("button", "button button-link danger", "Bỏ");
      remove.type = "button";
      remove.setAttribute("aria-label", `Bỏ lớp ${s.sectionCode}`);
      remove.addEventListener("click", () => removeSection(s));
      if (!isQldtPlan()) box.append(remove);   // phương án QLĐT: lớp chỉ đổi khi đồng bộ lại
      actions.append(box);

      tr.append(course, sectionCell, scheduleCell(s), actions);
      return tr;
    });

    const customRows = plan.customCourses.map((c) => {
      const tr = el("tr");
      const course = stacked(c.name, ["Môn cá nhân", c.note]);
      course.prepend(el("span", "tt-dot tt-custom"));
      const clash = conflicted.has(itemKey("CUSTOM", c.id));
      const info = stacked(clash ? "Trùng lịch" : "—", []);
      if (clash) info.classList.add("is-warning");

      const actions = el("td");
      const box = el("div", "row-actions");
      const edit = el("button", "button button-link", "Sửa");
      edit.type = "button";
      edit.setAttribute("aria-label", `Sửa môn cá nhân ${c.name}`);
      edit.addEventListener("click", () => openCustom(c));
      const remove = el("button", "button button-link danger", "Xoá");
      remove.type = "button";
      remove.setAttribute("aria-label", `Xoá môn cá nhân ${c.name}`);
      remove.addEventListener("click", () => removeCustom(c));
      box.append(edit, remove);
      actions.append(box);

      tr.append(course, info, scheduleCell(c), actions);
      return tr;
    });

    chosenRows.replaceChildren(...sectionRows, ...customRows);
  }

  async function removeSection(s) {
    if (busy) return;
    busy = true;
    hideAlert(alertBox);
    try {
      const data = await api(`/api/plans/${plan.id}/sections/${s.id}`, { method: "DELETE" });
      showPlan(data);
      showAlert(alertBox, "success", `Đã bỏ lớp ${s.sectionCode}.`);
      loadPlans(plan.id);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    } finally {
      busy = false;
    }
  }

  // ---------------------------------------------------------------- Tìm và thêm lớp

  async function loadFind() {
    if (!plan) return;
    const requestNo = ++findRequest;
    const params = new URLSearchParams({
      semesterId: String(plan.semesterId), page: String(findPage), pageSize: String(FIND_PAGE_SIZE),
    });
    if (searchInput.value.trim()) params.set("search", searchInput.value.trim());
    if (scopeSelect.value === "cohort" && cohortInput.value.trim()) params.set("cohortGroup", cohortInput.value.trim());
    if (scopeSelect.value === "qldt") {
      const ids = qldtCourseIds();
      if (ids.length === 0) {
        findResult = { items: [], totalCount: 0, totalPages: 0 };
        return renderFind();
      }
      for (const id of ids) params.append("courseIds", String(id));
    }
    try {
      const data = await api(`/api/sections?${params}`);
      if (requestNo !== findRequest) return;   // kết quả cũ về muộn
      findResult = data;
      if (data.items.length === 0 && findPage > 1) {
        findPage = Math.max(1, data.totalPages);
        return loadFind();
      }
      renderFind();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  function renderFind() {
    if (!plan) return;
    const { items, totalCount, totalPages } = findResult;
    findTable.hidden = items.length === 0;
    findSummary.textContent = findSummaryText(totalCount)
      + (isQldtPlan() ? " Đây là lịch đã đăng ký trên QLĐT nên không thêm/đổi lớp ở đây được: hãy đổi trên QLĐT (trong đợt đăng ký) rồi đồng bộ lại." : "");

    findRows.replaceChildren(...items.map((s) => {
      const tr = el("tr");
      const chosen = plan.sections.some((c) => c.id === s.id);
      const sameCourse = plan.sections.find((c) => c.courseId === s.courseId && c.id !== s.id);
      // Trùng với lớp nào đã chọn (bỏ qua lớp cùng môn vì nếu đổi thì lớp đó bị thay)
      const clashes = chosen ? [] : [
        ...plan.sections.filter((c) => c.courseId !== s.courseId && sectionsOverlap(c, s)).map((c) => c.courseName),
        ...plan.customCourses.filter((c) => sectionsOverlap(c, s)).map((c) => `${c.name} (cá nhân)`),
      ];

      const notes = [s.lecturerName, s.cohortGroup ? `Khóa ${s.cohortGroup}` : null, s.source === "QLDT" ? "Lấy từ QLĐT" : null];
      const sectionCell = stacked(s.sectionCode, notes.filter(Boolean));
      if (s.status === "CANCELLED") sectionCell.append(el("span", "cell-sub is-warning", "Lớp đã bị huỷ"));
      if (clashes.length) sectionCell.append(el("span", "cell-sub is-warning", `Trùng lịch với: ${clashes.join(", ")}`));

      const actions = el("td");
      const button = el("button", "button button-secondary button-small");
      button.type = "button";
      if (chosen) {
        button.textContent = "Đã chọn";
        button.disabled = true;
      } else if (isQldtPlan()) {
        button.textContent = "Chỉ xem";
        button.disabled = true;
        button.title = "Lịch đã đăng ký trên QLĐT không đổi lớp ở đây được.";
      } else if (s.status === "CANCELLED") {
        button.textContent = "Đã huỷ";
        button.disabled = true;
      } else if (sameCourse) {
        button.textContent = "Đổi sang lớp này";
        button.title = `Thay lớp ${sameCourse.sectionCode}`;
        button.addEventListener("click", () => addSection(s, true, button));
      } else {
        button.textContent = "Thêm";
        button.addEventListener("click", () => addSection(s, false, button));
      }
      button.setAttribute("aria-label", `${button.textContent}: ${s.sectionCode}`);
      actions.append(button);

      tr.append(stacked(s.courseCode, [s.courseName, s.credits ? `${s.credits} TC` : null]), sectionCell, scheduleCell(s), actions);
      return tr;
    }));

    pager.hidden = totalPages <= 1;
    pageInfo.textContent = `Trang ${findPage}/${totalPages}`;
    prev.disabled = findPage <= 1;
    next.disabled = findPage >= totalPages;
  }

  async function addSection(s, replaceSameCourse, button) {
    if (busy) return;
    busy = true;
    hideAlert(alertBox);
    setBusy(button, true, "Đang thêm…");
    try {
      const data = await api(`/api/plans/${plan.id}/sections`, {
        method: "POST", body: { sectionId: s.id, replaceSameCourse },
      });
      const before = plan.conflicts.length;
      showPlan(data);
      const message = replaceSameCourse ? `Đã đổi sang lớp ${s.sectionCode}.` : `Đã thêm lớp ${s.sectionCode}.`;
      if (data.conflicts.length > before) {
        showAlert(alertBox, "info", `${message} Lớp này trùng lịch với lớp khác trong phương án - xem khung đỏ bên dưới.`);
      } else {
        showAlert(alertBox, "success", message);
      }
      loadPlans(plan.id);
    } catch (error) {
      setBusy(button, false);
      showAlert(alertBox, "error", error.message);
    } finally {
      busy = false;
    }
  }

  function findSummaryText(totalCount) {
    const scope = scopeSelect.value;
    if (scope === "qldt" && qldtCourseIds().length === 0) {
      return regCourses?.courses.length
        ? "Các môn được đăng ký chưa có lớp nào trong danh sách lớp của hệ thống. Chọn phạm vi \"Theo khóa\" hoặc \"Tất cả lớp\"."
        : "Chưa có danh sách môn từ QLĐT. Bấm \"Lấy môn từ QLĐT\", hoặc chọn phạm vi \"Theo khóa\".";
    }
    if (totalCount > 0) {
      return scope === "qldt" ? `${totalCount} lớp của các môn bạn được đăng ký.` : `${totalCount} lớp học phần.`;
    }
    if (searchInput.value.trim()) return "Không có lớp nào khớp từ khoá.";
    if (scope === "cohort" && cohortInput.value.trim()) return "Không có lớp nào của khóa này. Thử sửa ô Khóa hoặc chọn \"Tất cả lớp\".";
    return "Học kỳ này chưa có lớp học phần nào.";
  }

  let findTimer;
  for (const input of [searchInput, cohortInput]) {
    input.addEventListener("input", () => {
      clearTimeout(findTimer);
      findTimer = setTimeout(() => { findPage = 1; loadFind(); }, 300);
    });
  }
  document.getElementById("find-form").addEventListener("submit", (e) => {
    e.preventDefault();
    findPage = 1;
    loadFind();
  });
  prev.addEventListener("click", () => { findPage -= 1; loadFind(); });
  next.addEventListener("click", () => { findPage += 1; loadFind(); });

  // ---------------------------------------------------------------- Môn được đăng ký từ QLĐT (D4.3)

  const scopeSelect = document.getElementById("scope");
  const cohortField = document.getElementById("cohort-field");
  const qldtStatus = document.getElementById("qldt-status");
  const qldtOpen = document.getElementById("qldt-open");
  const qldtForm = document.getElementById("qldt-form");
  const qldtCode = document.getElementById("qldt-code");
  const qldtPassword = document.getElementById("qldt-password");
  const qldtSubmit = document.getElementById("qldt-submit");
  const qldtList = document.getElementById("qldt-courses");

  const qldtCourseIds = () => (regCourses?.courses ?? []).filter((c) => c.courseId && c.sectionCount > 0).map((c) => c.courseId);

  function formatTime(iso) {
    const d = new Date(iso);
    const pad = (n) => String(n).padStart(2, "0");
    return `${pad(d.getHours())}:${pad(d.getMinutes())} ${pad(d.getDate())}/${pad(d.getMonth() + 1)}/${d.getFullYear()}`;
  }

  async function loadRegistrationCourses() {
    const requestNo = ++regRequest;
    const semesterId = plan.semesterId;
    try {
      const data = await api(`/api/qldt/registration-courses?semesterId=${semesterId}`);
      if (requestNo !== regRequest) return;
      regCourses = data;
      // Có danh sách QLĐT -> mặc định lọc theo nó; chưa có -> lọc theo khóa
      scopeSelect.value = data.courses.length > 0 ? "qldt" : "cohort";
      renderRegistrationCourses();
      findPage = 1;
      loadFind();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  function renderRegistrationCourses() {
    const list = regCourses?.courses ?? [];
    cohortField.hidden = scopeSelect.value !== "cohort";
    if (list.length === 0) {
      qldtStatus.textContent = "Chưa lấy danh sách môn từ QLĐT cho học kỳ này.";
      qldtList.replaceChildren();
      return;
    }
    const credits = list.reduce((sum, c) => sum + (c.credits ?? 0), 0);
    qldtStatus.textContent = `${list.length} môn · ${credits} tín chỉ · lấy lúc ${formatTime(regCourses.syncedAt)}`;
    qldtList.replaceChildren(...list.map((c) => {
      const li = el("li", c.sectionCount > 0 ? "qldt-course" : "qldt-course is-missing");
      li.append(el("strong", null, c.name));
      const facts = [c.credits ? `${c.credits} TC` : null, c.courseCode,
        c.sectionCount > 0 ? `${c.sectionCount} lớp` : "chưa có lớp trong hệ thống"];
      li.append(el("span", null, facts.filter(Boolean).join(" · ")));
      if (c.registeredSectionCode) li.append(el("span", "qldt-registered", `Đã đăng ký: ${c.registeredSectionCode}`));
      return li;
    }));
  }

  scopeSelect.addEventListener("change", () => {
    cohortField.hidden = scopeSelect.value !== "cohort";
    findPage = 1;
    loadFind();
  });

  function closeQldt() {
    qldtForm.hidden = true;
    qldtPassword.value = "";
    qldtOpen.hidden = false;
  }

  qldtOpen.addEventListener("click", () => {
    clearErrors(qldtForm);
    qldtForm.hidden = false;
    qldtOpen.hidden = true;
    qldtCode.focus();
  });
  document.getElementById("qldt-cancel").addEventListener("click", closeQldt);

  qldtForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearErrors(qldtForm);
    hideAlert(alertBox);
    setBusy(qldtSubmit, true, "Đang lấy từ QLĐT…");
    try {
      const data = await api("/api/qldt/registration-courses/sync", {
        method: "POST", body: { studentCode: qldtCode.value.trim(), password: qldtPassword.value },
      });
      closeQldt();
      if (data.semesterId === plan.semesterId) {
        regCourses = data;
        scopeSelect.value = "qldt";
        renderRegistrationCourses();
        findPage = 1;
        loadFind();
        // Lớp bị bỏ qua (dữ liệu QLĐT không đọc được) -> báo rõ để sinh viên biết, không chỉ ghi log
        const skipped = data.sync?.warnings ?? [];
        showAlert(alertBox, skipped.length ? "info" : "success",
          skipped.length ? `${data.message} ${skipped.length} ghi chú: ${skipped.slice(0, 3).join(" ")}` : data.message);
        // D4.5: phương án "Đã đăng ký trên QLĐT" vừa tạo -> mở nó; đã có -> tải lại để thấy lớp mới
        const qldtPlanId = data.sync?.registeredPlanId;
        if (qldtPlanId) {   // phương án thử đã bị xoá -> mở lịch đã đăng ký
          plan = { ...plan, id: -1 };   // buộc tải lại chi tiết
          loadPlans(qldtPlanId);
        } else {
          loadPlans(plan.id);
        }
      } else {
        showAlert(alertBox, "info",
          `${data.message} Danh sách này thuộc ${data.semesterDisplayName}, khác học kỳ của phương án đang xem - chọn học kỳ đó ở trên để dùng.`);
      }
    } catch (error) {
      qldtPassword.value = "";
      handleFormError(qldtForm, alertBox, error);
    } finally {
      setBusy(qldtSubmit, false);
    }
  });

  // ---------------------------------------------------------------- Môn cá nhân (D4b)

  const customForm = document.getElementById("custom-form");
  const customTitle = document.getElementById("custom-form-title");
  const customName = document.getElementById("custom-name");
  const customNote = document.getElementById("custom-note");
  const customSessions = document.getElementById("custom-sessions");
  const customWeeksHint = document.getElementById("custom-weeks-hint");
  const customSubmit = document.getElementById("custom-submit");
  let editingCustom = null;   // null = thêm mới

  function labelled(text, control) {
    const wrap = el("div", "field");
    const label = el("label", null, text);
    const id = `c${crypto.randomUUID().slice(0, 8)}`;
    control.id = id;
    label.htmlFor = id;
    wrap.append(label, control);
    return wrap;
  }

  function numberSelect(from, to, selected, text) {
    const select = el("select");
    for (let i = from; i <= to; i++) select.append(option(i, text(i), i === selected));
    return select;
  }

  function addCustomSessionRow(x = {}) {
    const row = el("div", "session-row");
    const day = el("select");
    for (const d of DAYS) day.append(option(d, dayName(d), d === (x.dayOfWeek ?? 2)));
    const periodText = (n) => `${n} · ${hhmm(periods[n - 1].startTime)}`;
    const from = numberSelect(1, periods.length, x.startPeriod ?? 1, periodText);
    const to = numberSelect(1, periods.length, x.endPeriod ?? 3, periodText);
    const room = el("input");
    room.maxLength = 50;
    room.placeholder = "VD: Trung tâm ILA";
    room.value = x.room ?? "";
    const weekFrom = numberSelect(1, plan.weeks, Math.min(x.startWeek ?? 1, plan.weeks), (w) => `Tuần ${w}`);
    const weekTo = numberSelect(1, plan.weeks, Math.min(x.endWeek ?? plan.weeks, plan.weeks), (w) => `Tuần ${w}`);
    const dates = el("p", "session-dates");
    const remove = el("button", "button button-link danger", "Xoá buổi");
    remove.type = "button";
    remove.addEventListener("click", () => {
      row.remove();
      renumberCustom();
    });

    const update = () => {
      const d = Number(day.value);
      const start = periods[Number(from.value) - 1];
      const end = periods[Number(to.value) - 1];
      dates.textContent = `${dayName(d)} ${hhmm(start.startTime)}–${hhmm(end.endTime)}, `
        + `từ ${ddmm(dateOf(plan.semesterStartDate, Number(weekFrom.value), d))} đến ${ddmm(dateOf(plan.semesterStartDate, Number(weekTo.value), d))}`;
    };
    for (const c of [day, from, to, weekFrom, weekTo]) c.addEventListener("change", update);

    row.append(labelled("Thứ", day), labelled("Từ tiết", from), labelled("Đến tiết", to), labelled("Địa điểm", room),
      labelled("Từ tuần", weekFrom), labelled("Đến tuần", weekTo), remove, dates);
    row.controls = { day, from, to, room, weekFrom, weekTo };
    customSessions.append(row);
    update();
    renumberCustom();
  }

  function renumberCustom() {
    [...customSessions.children].forEach((row, i) => row.setAttribute("aria-label", `Buổi ${i + 1}`));
  }

  function readCustomSessions() {
    return [...customSessions.children].map((row) => {
      const c = row.controls;
      return {
        dayOfWeek: Number(c.day.value),
        startPeriod: Number(c.from.value),
        endPeriod: Number(c.to.value),
        room: c.room.value.trim() || null,
        startWeek: Number(c.weekFrom.value),
        endWeek: Number(c.weekTo.value),
      };
    });
  }

  function openCustom(course = null) {
    editingCustom = course;
    closeEdit();
    clearErrors(customForm);
    customForm.hidden = false;
    customTitle.textContent = course ? `Sửa môn cá nhân "${course.name}"` : "Thêm môn cá nhân";
    customSubmit.textContent = course ? "Lưu" : "Thêm vào phương án";
    customName.value = course?.name ?? "";
    customNote.value = course?.note ?? "";
    customWeeksHint.textContent = `${plan.semesterDisplayName}: ${plan.weeks} tuần. Tuần 1 bắt đầu ${ddmm(plan.semesterStartDate)}/${plan.semesterStartDate.slice(0, 4)}.`;
    customSessions.replaceChildren();
    (course?.sessions ?? [{}]).forEach((x) => addCustomSessionRow(x));
    customName.focus();
  }

  function closeCustom() {
    editingCustom = null;
    customForm.hidden = true;
  }

  document.getElementById("add-custom").addEventListener("click", () => openCustom());
  document.getElementById("custom-cancel").addEventListener("click", closeCustom);
  document.getElementById("custom-add-session").addEventListener("click", () => addCustomSessionRow());

  customForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearErrors(customForm);
    hideAlert(alertBox);
    const body = { name: customName.value.trim(), note: customNote.value.trim() || null, sessions: readCustomSessions() };
    const editing = editingCustom;
    setBusy(customSubmit, true, "Đang lưu…");
    try {
      const data = editing
        ? await api(`/api/plans/${plan.id}/custom-courses/${editing.id}`, { method: "PUT", body })
        : await api(`/api/plans/${plan.id}/custom-courses`, { method: "POST", body });
      const before = plan.conflicts.length;
      closeCustom();
      showPlan(data);
      const message = editing ? `Đã lưu môn cá nhân "${body.name}".` : `Đã thêm môn cá nhân "${body.name}".`;
      showAlert(alertBox, data.conflicts.length > before ? "info" : "success",
        data.conflicts.length > before ? `${message} Môn này trùng lịch với mục khác - xem khung đỏ.` : message);
      loadPlans(plan.id);
    } catch (error) {
      handleFormError(customForm, alertBox, error);
    } finally {
      setBusy(customSubmit, false);
    }
  });

  async function removeCustom(c) {
    if (busy) return;
    if (!window.confirm(`Xoá môn cá nhân "${c.name}" khỏi phương án?`)) return;
    busy = true;
    hideAlert(alertBox);
    try {
      const data = await api(`/api/plans/${plan.id}/custom-courses/${c.id}`, { method: "DELETE" });
      if (editingCustom?.id === c.id) closeCustom();
      showPlan(data);
      showAlert(alertBox, "success", `Đã xoá môn cá nhân "${c.name}".`);
      loadPlans(plan.id);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    } finally {
      busy = false;
    }
  }

  // ---------------------------------------------------------------- Tạo, đổi tên, sao chép, đặt chính, xoá

  newForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearErrors(newForm);
    hideAlert(alertBox);
    setBusy(newSubmit, true, "Đang tạo…");
    try {
      const data = await api("/api/plans", {
        method: "POST", body: { semesterId: Number(semesterSelect.value), name: newName.value.trim() },
      });
      newName.value = "";
      showPlan(data);
      showAlert(alertBox, "success", `Đã tạo phương án "${data.name}". Tìm lớp ở khung "Tìm lớp học phần" để thêm vào.`);
      loadPlans(data.id);
    } catch (error) {
      handleFormError(newForm, alertBox, error);
    } finally {
      setBusy(newSubmit, false);
    }
  });

  function openEdit(mode) {
    editMode = mode;
    closeCustom();
    clearErrors(editForm);
    editForm.hidden = false;
    editNoteField.hidden = mode === "copy";
    editNameLabel.textContent = mode === "copy" ? "Tên phương án mới" : "Tên phương án";
    editSubmit.textContent = mode === "copy" ? "Sao chép" : "Lưu";
    editName.value = mode === "copy" ? `${plan.name} (bản sao)`.slice(0, 100) : plan.name;
    editNote.value = plan.note ?? "";
    editName.focus();
    editName.select();
  }

  function closeEdit() {
    editMode = null;
    editForm.hidden = true;
  }

  renameButton.addEventListener("click", () => openEdit("rename"));
  copyButton.addEventListener("click", () => openEdit("copy"));
  editCancel.addEventListener("click", closeEdit);

  editForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearErrors(editForm);
    hideAlert(alertBox);
    setBusy(editSubmit, true, "Đang lưu…");
    try {
      const data = editMode === "copy"
        ? await api(`/api/plans/${plan.id}/copy`, { method: "POST", body: { name: editName.value.trim() } })
        : await api(`/api/plans/${plan.id}`, {
          method: "PUT", body: { name: editName.value.trim(), note: editNote.value.trim() || null },
        });
      const copied = editMode === "copy";
      closeEdit();
      showPlan(data);
      showAlert(alertBox, "success", copied ? `Đã sao chép thành "${data.name}".` : "Đã lưu.");
      loadPlans(data.id);
    } catch (error) {
      handleFormError(editForm, alertBox, error);
    } finally {
      setBusy(editSubmit, false);
    }
  });

  setPrimaryButton.addEventListener("click", async () => {
    hideAlert(alertBox);
    setBusy(setPrimaryButton, true, "Đang đặt…");
    try {
      const data = await api(`/api/plans/${plan.id}/primary`, { method: "POST" });
      showPlan(data);
      showAlert(alertBox, "success", `"${data.name}" là phương án chính của học kỳ.`);
      loadPlans(data.id);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    } finally {
      setBusy(setPrimaryButton, false);
    }
  });

  deleteButton.addEventListener("click", async () => {
    if (!window.confirm(`Xoá phương án "${plan.name}"? Thao tác này không hoàn tác được.`)) return;
    hideAlert(alertBox);
    try {
      const result = await api(`/api/plans/${plan.id}`, { method: "DELETE" });
      plan = null;
      showAlert(alertBox, "success", result.message);
      await loadPlans();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  });

  // ---------------------------------------------------------------- Học kỳ

  semesterSelect.addEventListener("change", () => {
    plan = null;
    regCourses = null;
    planPanel.hidden = true;
    findPanel.hidden = true;
    hideAlert(alertBox);
    writeStore({ semesterId: Number(semesterSelect.value) });
    loadPlans();
  });

  /** Học kỳ mặc định: lần trước xem -> đang diễn ra -> sắp tới gần nhất -> mới nhất. */
  function defaultSemester(stored) {
    if (semesters.some((s) => s.id === stored.semesterId)) return stored.semesterId;
    const current = semesters.find((s) => s.isCurrent);
    if (current) return current.id;
    const today = new Date().toISOString().slice(0, 10);
    const upcoming = semesters.filter((s) => s.startDate > today).sort((a, b) => a.startDate.localeCompare(b.startDate))[0];
    return (upcoming ?? semesters[0])?.id;
  }

  async function init() {
    try {
      const [semesterList, periodList, profile] = await Promise.all([
        api("/api/semesters"), api("/api/class-periods"), api("/api/profile").catch(() => null),
      ]);
      semesters = semesterList;
      periods = periodList;
      cohortInput.value = profile?.student?.cohort ?? "";

      if (semesters.length === 0) {
        showAlert(alertBox, "info", "Chưa có học kỳ nào. Hãy chờ quản trị viên tạo học kỳ và nhập lịch học.");
        newForm.hidden = true;
        return;
      }
      const stored = readStore();
      const selected = defaultSemester(stored);
      semesterSelect.replaceChildren(...semesters.map((s) => option(s.id, s.displayName, s.id === selected)));
      await loadPlans(stored.planId);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  init();
}
