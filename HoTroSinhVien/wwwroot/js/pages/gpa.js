// Điểm và GPA: tab Bảng điểm (điểm thật) và tab Giả lập GPA (bản sao để thử điểm, GPA mục tiêu).
// Ghép giao diện bản GPA-Nhaphockma (grades.html) vào giao diện chung, dùng api.js (token tự gia hạn).
import { api, ApiError, requireLogin, session } from "../api.js";
import { initAppShell } from "../app-shell.js";
import { clearErrors, handleFormError, hideAlert, setBusy, showAlert } from "../ui.js";

const STATUS = {
  PASSED: ["Đạt", "badge-active"],
  FAILED: ["Trượt", "badge-locked"],
  DEBT: ["Nợ môn", "badge-locked"],
  PENDING: ["Chưa có điểm", "badge-pending"],
  UNMAPPED: ["Chưa quy đổi được", "badge-pending"],
};

if (requireLogin()) {
  if (session.user?.role !== "STUDENT") {
    window.location.replace("/home.html");   // bảng điểm chỉ dành cho sinh viên
  } else {
    initAppShell();
    start();
  }
}

// ===== Tiện ích =====

function el(tag, props = {}, ...children) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(props)) {
    if (value === undefined || value === null || value === false) continue;
    if (key === "class") node.className = value;
    else if (key === "text") node.textContent = value;
    else if (key in node && key !== "list") node[key] = value;
    else node.setAttribute(key, value === true ? "" : value);
  }
  node.append(...children.filter((c) => c !== null && c !== undefined));
  return node;
}

const fmt = (n, digits = 2) => n === null || n === undefined || n === ""
  ? "–"
  : Number(n).toLocaleString("vi-VN", { maximumFractionDigits: digits });
// Điểm hệ 10: luôn 1 chữ số thập phân (4,0); GPA: luôn 2 chữ số (3,20)
const score = (n) => (n === null || n === undefined ? "–" : Number(n).toLocaleString("vi-VN", { minimumFractionDigits: 1, maximumFractionDigits: 2 }));
const gpa = (n) => (n === null || n === undefined ? "–" : Number(n).toLocaleString("vi-VN", { minimumFractionDigits: 2, maximumFractionDigits: 2 }));

const termText = (term) => (Number(term) === 3 ? "Hè" : `HK${term}`);
const semesterText = (year, term) => `${termText(term)} ${year}`;

const numberOrNull = (value) => {
  const text = String(value ?? "").trim().replace(",", ".");
  if (text === "") return null;
  const number = Number(text);
  return Number.isFinite(number) ? number : NaN;
};

const nameKey = (name) => String(name ?? "").normalize("NFC").replace(/\s+/g, " ").trim().toLocaleLowerCase("vi-VN");

function statusBadge(status) {
  const [text, cls] = STATUS[status] ?? STATUS.PENDING;
  return el("span", { class: `badge ${cls}`, text });
}

function start() {
  const alertBox = document.getElementById("alert");
  const yearSelect = document.getElementById("f-year");
  const termSelect = document.getElementById("f-term");
  const tabs = document.getElementById("view-tabs");

  let semesters = [];
  let view = location.hash === "#gia-lap" ? "simulation" : "official";

  const filters = () => {
    const params = new URLSearchParams();
    if (yearSelect.value) params.set("academicYear", yearSelect.value);
    if (termSelect.value) params.set("termNo", termSelect.value);
    return params;
  };

  function showSummary(summary) {
    document.getElementById("s-gpa").textContent = gpa(summary.gpa4);
    document.getElementById("s-gpa-sub").textContent = summary.gpaCredits ? `Tính trên ${summary.gpaCredits} tín chỉ` : "Chưa có môn tính được GPA";
    document.getElementById("s-earned").textContent = summary.earnedCredits ?? 0;
    document.getElementById("s-registered").textContent = `Đã học ${summary.registeredCredits ?? 0} tín chỉ`;
    document.getElementById("s-debt").textContent = summary.debtCredits ?? 0;
    document.getElementById("s-courses").textContent = summary.totalCourses ?? 0;
    document.getElementById("s-missing").textContent = summary.missingCreditCourses
      ? `${summary.missingCreditCourses} môn chưa rõ số tín chỉ` : "";
  }

  function setView(next) {
    view = next;
    for (const button of tabs.querySelectorAll("[data-view]")) {
      button.setAttribute("aria-pressed", String(button.dataset.view === view));
    }
    document.getElementById("official-view").hidden = view !== "official";
    document.getElementById("sim-view").hidden = view !== "simulation";
    history.replaceState(null, "", view === "simulation" ? "#gia-lap" : location.pathname);
    hideAlert(alertBox);
    reload();
  }

  const reload = () => (view === "official" ? official.load() : sim.load());

  tabs.addEventListener("click", (e) => {
    const button = e.target.closest("[data-view]");
    if (!button || button.dataset.view === view) return;
    if (view === "simulation" && sim.dirty() && !window.confirm("Bảng giả lập có thay đổi chưa lưu. Rời đi và bỏ các thay đổi?")) return;
    setView(button.dataset.view);
  });
  yearSelect.addEventListener("change", reload);
  termSelect.addEventListener("change", reload);
  document.getElementById("filter-form").addEventListener("submit", (e) => e.preventDefault());
  window.addEventListener("beforeunload", (e) => {
    if (sim.dirty()) e.preventDefault();
  });

  // ===================== TAB BẢNG ĐIỂM =====================

  const official = (() => {
    const table = document.getElementById("grade-table");
    const rowsBody = document.getElementById("grade-rows");
    const empty = document.getElementById("grades-empty");
    const search = document.getElementById("g-search");
    const statusFilter = document.getElementById("g-status");
    const panel = document.getElementById("course-panel");
    const form = document.getElementById("course-form");
    const title = document.getElementById("course-title");
    const submit = document.getElementById("c-submit");
    const nameInput = document.getElementById("c-name");
    const creditsInput = document.getElementById("c-credits");
    const options = document.getElementById("c-options");
    let courses = [];
    let editing = null;
    let catalog = new Map();   // tên môn chuẩn hoá -> môn danh mục
    let request = 0;

    async function load() {
      const no = ++request;
      try {
        const data = await api(`/api/gpa/dashboard?${filters()}`);
        if (no !== request) return;   // đổi bộ lọc liên tiếp: bỏ kết quả cũ
        courses = data.courses ?? [];
        showSummary(data.summary ?? {});
        render();
      } catch (error) {
        showAlert(alertBox, "error", error.message);
      }
    }

    function render() {
      const key = nameKey(search.value);
      const status = statusFilter.value;
      const shown = courses.filter((c) => nameKey(c.courseName).includes(key) && (!status || c.status === status));
      table.hidden = shown.length === 0;
      empty.hidden = shown.length > 0;
      empty.textContent = courses.length === 0
        ? "Chưa có môn nào. Bấm Thêm môn, hoặc dán bảng điểm từ trang Khảo thí."
        : "Không có môn nào khớp bộ lọc.";
      rowsBody.replaceChildren(...shown.map(row));
    }

    function row(c) {
      const name = el("td", { class: "wrap" }, el("span", { text: c.courseName }));
      const tags = [];
      if (c.isOfficial) tags.push(el("span", { class: "badge badge-qldt", text: "Khảo thí" }));
      if (c.isRetakeResult) tags.push(el("span", { class: "badge badge-role", text: "Thi lại" }));
      if (c.attempts > 1) tags.push(el("span", { class: "badge badge-pending", text: `Học ${c.attempts} lần, tính lần mới nhất` }));
      if (tags.length) name.append(el("span", { class: "cell-sub grade-tags" }, ...tags));

      const actions = el("td", { class: "row-actions" });
      if (c.isOfficial) {
        actions.append(el("span", { class: "cell-sub", text: "Điểm chính thức" }));
      } else {
        actions.append(
          el("button", { class: "button button-link", type: "button", text: "Sửa", "aria-label": `Sửa ${c.courseName}`, onclick: () => openForm(c) }),
          el("button", { class: "button button-link danger", type: "button", text: "Xoá", "aria-label": `Xoá ${c.courseName}`, onclick: () => remove(c) }),
        );
      }

      const failed = c.status === "FAILED" || c.status === "DEBT";
      return el("tr", { class: failed ? "is-error" : "" },
        el("td", { text: semesterText(c.academicYear, c.termNo) }),
        name,
        el("td", { class: "num", text: fmt(c.credits) }),
        el("td", { class: "num", text: score(c.tP1) }),
        el("td", { class: "num", text: score(c.tP2) }),
        el("td", { class: "num", text: c.specialGradeCode ?? score(c.finalExam) }),
        el("td", { class: "num", text: score(c.courseScore) }),
        el("td", { text: c.letterGrade ?? "–" }),
        el("td", { class: "num", text: fmt(c.grade4, 1) }),
        el("td", {}, statusBadge(c.status)),
        actions);
    }

    // ----- Thêm / sửa -----

    function openForm(c = null) {
      editing = c;
      form.reset();
      clearErrors(form);
      hideAlert(alertBox);
      paste.close();
      title.textContent = c ? `Sửa môn ${c.courseName}` : "Thêm môn";
      submit.textContent = c ? "Lưu thay đổi" : "Thêm môn";
      if (c) {
        document.getElementById("c-semester").value = c.semesterId;
        nameInput.value = c.courseName;
        creditsInput.value = c.credits ?? "";
        document.getElementById("c-tp1").value = c.tP1 ?? "";
        document.getElementById("c-tp2").value = c.tP2 ?? "";
        document.getElementById("c-exam").value = c.finalExam ?? "";
        document.getElementById("c-special").value = c.specialGradeCode ?? "";
      }
      panel.hidden = false;
      panel.scrollIntoView({ behavior: "smooth", block: "start" });
      nameInput.focus({ preventScroll: true });
    }

    function closeForm() {
      editing = null;
      panel.hidden = true;
    }

    // Gợi ý tên môn từ danh mục (chờ ngừng gõ 300 ms)
    let timer = null;
    nameInput.addEventListener("input", () => {
      clearTimeout(timer);
      const match = catalog.get(nameKey(nameInput.value));
      if (match?.credits) creditsInput.value = match.credits;
      timer = setTimeout(async () => {
        const q = nameInput.value.trim();
        if (q.length < 2) return;
        try {
          const items = await api(`/api/student-courses/courses?search=${encodeURIComponent(q)}`);
          catalog = new Map(items.filter((i) => !i.isPersonal).map((i) => [nameKey(i.courseName), i]));
          options.replaceChildren(...[...catalog.values()].map((i) =>
            el("option", { value: i.courseName, label: `${i.courseCode ?? "Chưa có mã"}${i.credits ? `, ${i.credits} tín chỉ` : ""}` })));
        } catch { /* gợi ý không bắt buộc */ }
      }, 300);
    });

    form.addEventListener("submit", async (e) => {
      e.preventDefault();
      clearErrors(form);
      hideAlert(alertBox);
      const name = nameInput.value.trim();
      const match = catalog.get(nameKey(name));
      const body = {
        semesterId: Number(document.getElementById("c-semester").value) || 0,
        courseId: match?.courseId ?? null,
        courseName: name,
        credits: numberOrNull(creditsInput.value),
        tp1: numberOrNull(document.getElementById("c-tp1").value),
        tp2: numberOrNull(document.getElementById("c-tp2").value),
        finalExam: numberOrNull(document.getElementById("c-exam").value),
        specialGradeCode: document.getElementById("c-special").value.trim().toUpperCase() || null,
      };
      setBusy(submit, true, "Đang lưu…");
      try {
        const result = editing
          ? await api(`/api/student-courses/${editing.studentCourseId}`, { method: "PUT", body })
          : await api("/api/student-courses", { method: "POST", body });
        closeForm();
        await load();
        showAlert(alertBox, "success", result.message);
      } catch (error) {
        handleFormError(form, alertBox, error);
      } finally {
        setBusy(submit, false);
      }
    });

    async function remove(c) {
      if (!window.confirm(`Xoá môn "${c.courseName}" khỏi bảng điểm?`)) return;
      try {
        const result = await api(`/api/student-courses/${c.studentCourseId}`, { method: "DELETE" });
        await load();
        showAlert(alertBox, "success", result.message);
      } catch (error) {
        showAlert(alertBox, "error", error.message);
      }
    }

    document.getElementById("add-course").addEventListener("click", () => openForm());
    document.getElementById("c-cancel").addEventListener("click", closeForm);
    search.addEventListener("input", render);
    statusFilter.addEventListener("change", render);
    document.getElementById("grade-tools").addEventListener("submit", (e) => e.preventDefault());

    return { load, all: () => courses, closeForm };
  })();

  // ----- Dán bảng điểm từ trang Khảo thí (giữ từ bản GPA cũ) -----

  const paste = (() => {
    const panel = document.getElementById("paste-panel");
    const text = document.getElementById("paste-text");
    const result = document.getElementById("paste-result");
    const body = document.getElementById("paste-rows");
    const summary = document.getElementById("paste-summary");
    const save = document.getElementById("paste-save");
    let rows = [];

    // Mỗi dòng: ... | 2025-2026 | kỳ | tên môn | lần học | TP1 | TP2 | ĐQT | Thi (hoặc mã N) | ...
    function parse(raw) {
      const list = [];
      for (const line of raw.replace(/\r/g, "").split("\n")) {
        const cells = line.split("\t").map((x) => x.trim());
        const i = cells.findIndex((x) => /^\d{4}\s*[-–]\s*\d{4}$/.test(x));
        if (i < 0) continue;
        const year = cells[i].replace(/\s/g, "").replace("–", "-");
        const term = Number(cells[i + 1]);
        const name = cells[i + 2] ?? "";
        if (!name || ![1, 2, 3].includes(term)) continue;
        const examText = (cells[i + 7] ?? "").toUpperCase();
        const special = /^N\d+$/.test(examText) ? examText : null;
        const r = {
          year, term, name,
          tp1: numberOrNull(cells[i + 4]),
          tp2: numberOrNull(cells[i + 5]),
          exam: special ? null : numberOrNull(examText),
          special,
          semester: semesters.find((s) => s.academicYear === year && s.termNo === term),
          credits: null,
          state: "",
        };
        const ok = (v) => v === null || (v >= 0 && v <= 10);
        r.valid = Boolean(r.semester) && ok(r.tp1) && ok(r.tp2) && ok(r.exam);
        list.push(r);
      }
      return list;
    }

    async function analyse() {
      hideAlert(alertBox);
      rows = parse(text.value);
      if (rows.length === 0) {
        showAlert(alertBox, "error", "Không đọc được dòng nào. Hãy sao chép trực tiếp từ bảng trên trang Khảo thí để giữ các cột.");
        return;
      }
      // Cả bảng điểm (mọi học kỳ) để biết môn nào đã có
      const all = await api("/api/gpa/dashboard");
      const have = new Set(all.courses.map((c) => `${c.semesterId}|${nameKey(c.courseName)}`));
      const seen = new Set();
      for (const r of rows) {
        const key = `${r.semester?.semesterId}|${nameKey(r.name)}`;
        r.state = !r.semester ? "Học kỳ chưa có trong hệ thống"
          : !r.valid ? "Điểm không hợp lệ"
          : have.has(key) || seen.has(key) ? "Đã có, bỏ qua"
          : "";
        seen.add(key);
      }
      render();
      result.hidden = false;
    }

    function render() {
      body.replaceChildren(...rows.map((r) => {
        const credits = el("input", {
          type: "number", min: 1, max: 15, step: 1, value: r.credits ?? "", class: "input-narrow",
          "aria-label": `Số tín chỉ ${r.name}`, disabled: Boolean(r.state),
          oninput: (e) => { r.credits = numberOrNull(e.target.value); },
        });
        return el("tr", { class: r.state && r.state !== "Đã lưu" && r.state !== "Đã có, bỏ qua" ? "is-error" : "" },
          el("td", { text: semesterText(r.year, r.term) }),
          el("td", { class: "wrap", text: r.name }),
          el("td", { class: "num", text: score(r.tp1) }),
          el("td", { class: "num", text: score(r.tp2) }),
          el("td", { class: "num", text: r.special ?? score(r.exam) }),
          el("td", { class: "num" }, credits),
          el("td", { text: r.state || "Nhập số tín chỉ rồi lưu" }));
      }));
      const ready = rows.filter((r) => !r.state).length;
      summary.textContent = `Đọc được ${rows.length} dòng, ${ready} môn có thể thêm.`;
      save.disabled = ready === 0;
    }

    async function saveAll() {
      hideAlert(alertBox);
      setBusy(save, true, "Đang lưu…");
      let saved = 0;
      const errors = [];
      for (const r of rows.filter((x) => !x.state)) {
        if (!Number.isInteger(r.credits) || r.credits < 1 || r.credits > 15) {
          errors.push(`${r.name}: thiếu số tín chỉ`);
          continue;
        }
        try {
          await api("/api/student-courses", {
            method: "POST",
            body: { semesterId: r.semester.semesterId, courseName: r.name, credits: r.credits, tp1: r.tp1, tp2: r.tp2, finalExam: r.exam, specialGradeCode: r.special },
          });
          r.state = "Đã lưu";
          saved++;
        } catch (error) {
          errors.push(`${r.name}: ${error.message}`);
        }
      }
      setBusy(save, false);
      render();
      await official.load();
      showAlert(alertBox, errors.length ? "error" : "success",
        `Đã thêm ${saved} môn.${errors.length ? ` Chưa thêm được: ${errors.join("; ")}` : ""}`);
    }

    function open() {
      official.closeForm();
      hideAlert(alertBox);
      panel.hidden = false;
      panel.scrollIntoView({ behavior: "smooth", block: "start" });
      text.focus({ preventScroll: true });
    }

    function close() {
      panel.hidden = true;
    }

    document.getElementById("open-paste").addEventListener("click", open);
    document.getElementById("paste-close").addEventListener("click", close);
    document.getElementById("paste-parse").addEventListener("click", () => analyse().catch((e) => showAlert(alertBox, "error", e.message)));
    save.addEventListener("click", saveAll);
    return { close };
  })();

  // ===================== TAB GIẢ LẬP =====================

  const sim = (() => {
    const emptyPanel = document.getElementById("sim-empty");
    const main = document.getElementById("sim-main");
    const body = document.getElementById("sim-rows");
    const none = document.getElementById("sim-none");
    const saveButton = document.getElementById("sim-save");
    const discardButton = document.getElementById("sim-discard");
    const goalForm = document.getElementById("goal-form");
    const goalInput = document.getElementById("goal-target");
    const verdict = document.getElementById("goal-verdict");
    const detail = document.getElementById("goal-detail");

    let data = null;              // dashboard gần nhất (đã lưu hoặc xem trước)
    let drafts = new Map();       // id -> dữ liệu môn đang sửa (id âm = môn mới)
    let deleted = new Set();
    let nextNewId = -1;
    let request = 0;
    let previewTimer = null;

    const dirty = () => drafts.size > 0 || deleted.size > 0;

    // Danh sách thay đổi gửi API; ready = bỏ qua môn mới chưa nhập tên / tín chỉ (đang gõ dở)
    function changes(ready = false) {
      const list = [];
      for (const id of deleted) list.push({ id, delete: true });
      for (const [id, course] of drafts) {
        if (ready && id < 0 && !(course.courseName?.trim() && course.credits)) continue;
        list.push({ id, course });
      }
      return list;
    }

    function updateButtons() {
      const n = drafts.size + deleted.size;
      saveButton.disabled = n === 0;
      discardButton.disabled = n === 0;
      saveButton.textContent = n ? `Lưu thay đổi (${n})` : "Lưu thay đổi";
    }

    async function load() {
      const no = ++request;
      try {
        const result = dirty() && data
          ? await api(`/api/simulation/preview?${filters()}`, { method: "POST", body: { rowVersion: data.rowVersion, changes: changes(true) } })
          : await api(`/api/simulation/dashboard?${filters()}`);
        if (no !== request) return;
        show(result, true);
      } catch (error) {
        if (no !== request) return;
        if (error instanceof ApiError && error.status === 404) {
          data = null;
          emptyPanel.hidden = false;
          main.hidden = true;
          showSummary({});
          return;
        }
        showAlert(alertBox, "error", error.message);
      }
    }

    // render = true: vẽ lại cả bảng; false: chỉ cập nhật các ô tính toán (không làm mất con trỏ đang gõ)
    function show(result, render) {
      data = result;
      emptyPanel.hidden = true;
      main.hidden = false;
      showSummary(result.summary);
      showGoal(result.goal);
      document.getElementById("sim-copied").textContent = result.copiedAt
        ? `Chép từ bảng điểm lúc ${new Date(result.copiedAt).toLocaleString("vi-VN", { dateStyle: "short", timeStyle: "short" })}` : "";
      if (render) {
        renderTable(result.courses);
      } else {
        for (const c of result.courses) updateComputed(c);
      }
      updateButtons();
    }

    function showGoal(goal) {
      if (document.activeElement !== goalInput) goalInput.value = Number(goal.targetGpa).toFixed(2);
      verdict.className = "goal-verdict";
      const target = gpa(goal.targetGpa);
      if (goal.alreadyMet && goal.pendingCredits === 0) {
        verdict.textContent = `GPA hiện tại ${gpa(goal.currentGpa)} đã đạt mục tiêu ${target}.`;
        verdict.classList.add("is-ok");
      } else if (!goal.reliable) {
        verdict.textContent = "Chưa tính được điểm cần đạt: còn môn thiếu số tín chỉ hoặc có điểm chưa quy đổi được.";
      } else if (goal.pendingCredits === 0) {
        verdict.textContent = `Chưa có môn nào chưa có điểm. Thêm các môn sắp học (môn dự kiến, để trống điểm) để tính các môn đó cần đạt bao nhiêu.`;
      } else if (goal.achievable === false) {
        verdict.textContent = `Không thể đạt GPA ${target}: dù ${goal.pendingCredits} tín chỉ còn lại đều đạt A+ (4,0) vẫn chưa đủ.`;
        verdict.classList.add("is-bad");
      } else {
        const need = Number(goal.requiredAverage);
        const letter = [...goal.gradeScales].reverse().find((g) => g.gradePoint >= need);
        verdict.textContent = need <= 0
          ? `Bạn đã chắc chắn đạt GPA ${target}, chỉ cần qua các môn còn lại.`
          : `Để đạt GPA ${target}, ${goal.pendingCredits} tín chỉ chưa có điểm cần trung bình ${gpa(need)} (hệ 4)`
            + (letter ? `, tức khoảng ${letter.letterGrade} trở lên mỗi môn.` : ".");
        verdict.classList.add("is-ok");
      }
      detail.textContent = `Tính trên toàn khoá: ${goal.knownCredits} tín chỉ đã có điểm (GPA ${gpa(goal.currentGpa)}), ${goal.pendingCredits} tín chỉ chưa có điểm.`;
    }

    // ----- Bảng -----

    const value = (c, field) => (drafts.get(c.simulationCourseId) ?? requestOf(c))[field];

    // Dữ liệu gửi lên API từ một môn đã lưu
    function requestOf(c) {
      return {
        courseName: c.courseName,
        courseCode: c.courseCode,
        credits: c.credits,
        semesterId: c.semesterId,
        componentScore1: c.tP1,
        componentScore2: c.tP2,
        finalExamScore: c.finalExam,
        resultCode: c.resultCode,
        includeInGpa: c.includeInGpa,
      };
    }

    function renderTable(list) {
      const rows = list.filter((c) => !deleted.has(c.simulationCourseId));
      body.replaceChildren(...rows.map(row));
      none.hidden = rows.length > 0;
    }

    function input(c, field, attrs) {
      const node = el("input", {
        ...attrs,
        value: value(c, field) ?? "",
        "aria-label": `${attrs["aria-label"]} ${value(c, "courseName") || "môn mới"}`,
      });
      node.addEventListener("input", () => edit(c, field, node));
      return node;
    }

    function row(c) {
      const id = c.simulationCourseId;
      const isNew = id < 0;
      const semesterCell = el("td");
      if (isNew) {
        const select = el("select", { "aria-label": "Học kỳ môn mới", class: "input-narrow" },
          ...semesters.map((s) => el("option", { value: s.semesterId, text: semesterText(s.academicYear, s.termNo) })));
        select.value = value(c, "semesterId");
        select.addEventListener("change", () => edit(c, "semesterId", select));
        semesterCell.append(select);
      } else {
        semesterCell.textContent = semesterText(c.academicYear, c.termNo);
      }

      const nameCell = el("td", { class: "wrap" });
      if (isNew) {
        nameCell.append(input(c, "courseName", { type: "text", maxLength: 200, placeholder: "Tên môn", "aria-label": "Tên" }));
      } else {
        nameCell.append(el("span", { text: c.courseName }));
        if (!c.sourceStudentCourseId) nameCell.append(el("span", { class: "cell-sub", text: "Môn dự kiến" }));
        if (c.attempts > 1) nameCell.append(el("span", { class: "cell-sub", text: `Học ${c.attempts} lần, tính lần mới nhất` }));
      }

      const scoreInput = (field, label) => el("td", { class: "num" },
        input(c, field, { type: "number", min: 0, max: 10, step: 0.1, inputMode: "decimal", class: "input-score", "aria-label": label }));

      const tr = el("tr", { "data-id": id, class: [isNew ? "is-new" : "", drafts.has(id) ? "is-dirty" : ""].join(" ").trim() },
        semesterCell,
        nameCell,
        el("td", { class: "num" }, input(c, "credits", { type: "number", min: 1, max: 15, step: 1, inputMode: "numeric", class: "input-score", "aria-label": "Số tín chỉ" })),
        scoreInput("componentScore1", "TP1"),
        scoreInput("componentScore2", "TP2"),
        scoreInput("finalExamScore", "Điểm thi"),
        el("td", {}, input(c, "resultCode", { type: "text", maxLength: 10, class: "input-code", placeholder: "", spellcheck: false, "aria-label": "Mã kết quả" })),
        el("td", { class: "num", "data-cell": "score" }),
        el("td", { "data-cell": "letter" }),
        el("td", { "data-cell": "status" }),
        el("td", { class: "row-actions" },
          el("button", { class: "button button-link danger", type: "button", text: "Xoá", "aria-label": `Xoá ${c.courseName || "môn mới"} khỏi bảng giả lập`, onclick: () => removeRow(c) })));
      fillComputed(tr, c);
      return tr;
    }

    function fillComputed(tr, c) {
      tr.querySelector('[data-cell="score"]').textContent = score(c.courseScore);
      tr.querySelector('[data-cell="letter"]').textContent = c.letterGrade ?? "–";
      tr.querySelector('[data-cell="status"]').replaceChildren(statusBadge(c.status));
      tr.classList.toggle("is-error", c.status === "FAILED" || c.status === "DEBT");
    }

    function updateComputed(c) {
      const tr = body.querySelector(`tr[data-id="${c.simulationCourseId}"]`);
      if (tr) fillComputed(tr, c);
    }

    function edit(c, field, node) {
      const id = c.simulationCourseId;
      const draft = drafts.get(id) ?? requestOf(c);
      let v = node.value;
      if (field === "semesterId") v = Number(v);
      else if (field === "credits" || field.endsWith("Score") || field === "componentScore1" || field === "componentScore2") v = numberOrNull(v);
      else if (field === "resultCode") v = v.trim().toUpperCase() || null;
      draft[field] = Number.isNaN(v) ? null : v;
      drafts.set(id, draft);
      node.closest("tr").classList.add("is-dirty");
      updateButtons();
      schedulePreview();
    }

    function removeRow(c) {
      const id = c.simulationCourseId;
      if (id < 0) drafts.delete(id);
      else {
        drafts.delete(id);
        deleted.add(id);
      }
      body.querySelector(`tr[data-id="${id}"]`)?.remove();
      updateButtons();
      schedulePreview();
    }

    // Học kỳ mặc định của môn dự kiến: học kỳ đang lọc, không thì học kỳ ngay sau học kỳ muộn nhất trong bảng
    function defaultSemester() {
      const order = [...semesters].sort((a, b) => a.academicYear.localeCompare(b.academicYear) || a.termNo - b.termNo);
      if (yearSelect.value && termSelect.value) {
        const picked = order.find((s) => s.academicYear === yearSelect.value && s.termNo === Number(termSelect.value));
        if (picked) return picked.semesterId;
      }
      const used = new Set((data?.courses ?? []).map((c) => c.semesterId));
      const last = order.findLastIndex((s) => used.has(s.semesterId));
      return (order[last + 1] ?? order[last] ?? order.at(-1))?.semesterId;
    }

    function addRow() {
      const id = nextNewId--;
      const course = {
        simulationCourseId: id, courseName: "", courseCode: null, credits: 3,
        semesterId: defaultSemester(),
        tP1: null, tP2: null, finalExam: null, resultCode: null, includeInGpa: true,
        status: "PENDING", attempts: 1,
      };
      drafts.set(id, requestOf(course));
      const tr = row(course);
      body.prepend(tr);
      none.hidden = true;
      tr.querySelector("input")?.focus();
      updateButtons();
    }

    // Xem trước: gửi các thay đổi, máy chủ tính lại (không lưu)
    function schedulePreview() {
      clearTimeout(previewTimer);
      previewTimer = setTimeout(preview, 400);
    }

    async function preview() {
      if (!data) return;
      const ready = changes(true);
      const no = ++request;
      try {
        const result = ready.length === 0
          ? await api(`/api/simulation/dashboard?${filters()}`)
          : await api(`/api/simulation/preview?${filters()}`, { method: "POST", body: { rowVersion: data.rowVersion, changes: ready } });
        if (no !== request) return;
        hideAlert(alertBox);
        show(result, false);
      } catch (error) {
        if (no !== request) return;
        showAlert(alertBox, "error", error.message);
      }
    }

    async function save() {
      clearTimeout(previewTimer);
      hideAlert(alertBox);
      setBusy(saveButton, true, "Đang lưu…");
      try {
        const result = await api("/api/simulation/save", { method: "POST", body: { rowVersion: data.rowVersion, changes: changes() } });
        drafts = new Map();
        deleted = new Set();
        data = result;
        await load();   // tải lại theo bộ lọc đang chọn
        showAlert(alertBox, "success", "Đã lưu bảng giả lập.");
      } catch (error) {
        showAlert(alertBox, "error", error.message);
      } finally {
        setBusy(saveButton, false);
        updateButtons();
      }
    }

    function discard() {
      if (!window.confirm("Bỏ mọi thay đổi chưa lưu?")) return;
      drafts = new Map();
      deleted = new Set();
      hideAlert(alertBox);
      load();
    }

    async function reset() {
      if (!window.confirm("Xoá mọi chỉnh sửa và môn dự kiến, chép lại bảng giả lập từ bảng điểm thật hiện tại? GPA mục tiêu được giữ.")) return;
      try {
        await api("/api/simulation/reset-original", { method: "POST", body: { rowVersion: data.rowVersion, confirmReset: true } });
        drafts = new Map();
        deleted = new Set();
        await load();
        showAlert(alertBox, "success", "Đã chép lại bảng giả lập từ bảng điểm.");
      } catch (error) {
        showAlert(alertBox, "error", error.message);
      }
    }

    async function init() {
      const button = document.getElementById("sim-init");
      setBusy(button, true, "Đang tạo…");
      try {
        const result = await api("/api/simulation/initialize", { method: "POST" });
        await load();
        showAlert(alertBox, "success", result.message);
      } catch (error) {
        showAlert(alertBox, "error", error.message);
      } finally {
        setBusy(button, false);
      }
    }

    goalForm.addEventListener("submit", async (e) => {
      e.preventDefault();
      hideAlert(alertBox);
      const target = numberOrNull(goalInput.value);
      if (target === null || Number.isNaN(target) || target < 0 || target > 4) {
        showAlert(alertBox, "error", "GPA mục tiêu phải từ 0 đến 4.");
        return;
      }
      if (dirty()) {
        showAlert(alertBox, "error", "Lưu hoặc bỏ các thay đổi trong bảng trước khi đổi mục tiêu.");
        return;
      }
      const button = document.getElementById("goal-save");
      setBusy(button, true, "Đang lưu…");
      try {
        const result = await api("/api/simulation/target", { method: "PUT", body: { targetGpa: target, rowVersion: data.rowVersion } });
        await load();
        showAlert(alertBox, "success", result.message);
      } catch (error) {
        showAlert(alertBox, "error", error.message);
      } finally {
        setBusy(button, false);
      }
    });

    document.getElementById("sim-init").addEventListener("click", init);
    document.getElementById("sim-add").addEventListener("click", addRow);
    saveButton.addEventListener("click", save);
    discardButton.addEventListener("click", discard);
    document.getElementById("sim-reset").addEventListener("click", reset);

    return { load, dirty };
  })();

  // ===== Khởi động =====

  (async () => {
    try {
      semesters = await api("/api/gpa/semesters");
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
    const years = [...new Set(semesters.map((s) => s.academicYear))].sort().reverse();
    yearSelect.append(...years.map((y) => el("option", { value: y, text: y })));
    document.getElementById("c-semester").append(
      el("option", { value: "", text: "Chọn học kỳ" }),
      ...semesters.map((s) => el("option", { value: s.semesterId, text: `${s.termNo === 3 ? "Học kỳ hè" : `Học kỳ ${s.termNo}`}, ${s.academicYear}` })));
    setView(view);
  })();
}
