// Quản trị: bảng điểm từng sinh viên. Chỉ quản trị viên thêm / sửa / xoá môn; sinh viên chỉ xem (trang Điểm & GPA).
// Môn lấy từ file PDF Khảo thí cũng sửa / xoá được: sửa xong thành điểm nhập tay (tính lại từ TP1, TP2, Thi).
import { api, ApiError, requireLogin } from "../api.js";
import { initAppShell, requireAdmin } from "../app-shell.js";
import { clearErrors, handleFormError, hideAlert, queryParam, setBusy, showAlert } from "../ui.js";

const STATUS = {
  PASSED: ["Đạt", "badge-active"],
  FAILED: ["Trượt", "badge-locked"],
  DEBT: ["Nợ môn", "badge-locked"],
  PENDING: ["Chưa có điểm", "badge-pending"],
  UNMAPPED: ["Chưa quy đổi được", "badge-pending"],
};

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
  const [text, cls] = STATUS[status] ?? [status, "badge-pending"];
  return el("span", { class: `badge ${cls}`, text });
}

if (requireLogin() && requireAdmin()) {
  initAppShell();
  start();
}

function start() {
  const alertBox = document.getElementById("alert");
  const pickForm = document.getElementById("pick-form");
  const pickInput = document.getElementById("p-student");
  const pickOptions = document.getElementById("p-options");
  const pickButton = document.getElementById("p-open");
  const info = document.getElementById("p-info");
  const view = document.getElementById("student-view");
  const yearSelect = document.getElementById("f-year");
  const termSelect = document.getElementById("f-term");
  const table = document.getElementById("grade-table");
  const rowsBody = document.getElementById("grade-rows");
  const empty = document.getElementById("grades-empty");
  const search = document.getElementById("g-search");
  const statusFilter = document.getElementById("g-status");
  const panel = document.getElementById("course-panel");
  const form = document.getElementById("course-form");
  const title = document.getElementById("course-title");
  const submit = document.getElementById("c-submit");
  const semesterSelect = document.getElementById("c-semester");
  const nameInput = document.getElementById("c-name");
  const creditsInput = document.getElementById("c-credits");
  const courseOptions = document.getElementById("c-options");

  let student = null;          // { userId, fullName, email }
  let found = new Map();       // mã SV (in hoa) -> tài khoản trong gợi ý
  let courses = [];
  let editing = null;
  let catalog = new Map();     // tên môn chuẩn hoá -> môn danh mục
  let request = 0;

  const base = () => `/api/admin/student-grades/${encodeURIComponent(student.userId)}`;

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

  // ----- Chọn sinh viên -----

  // Ô nhập có dạng "CT080101" hoặc "CT080101 - Nguyễn Văn A" (chọn từ gợi ý)
  const codeOf = (text) => String(text ?? "").trim().split(/\s+-\s+|\s+/)[0].toUpperCase();

  async function suggest(q) {
    const data = await api(`/api/admin/users?role=STUDENT&pageSize=20&search=${encodeURIComponent(q)}`);
    found = new Map(data.items.map((u) => [u.userId.toUpperCase(), u]));
    pickOptions.replaceChildren(...data.items.map((u) =>
      el("option", { value: `${u.userId} - ${u.fullName}`, label: u.email })));
    return data.items;
  }

  let pickTimer = null;
  pickInput.addEventListener("input", () => {
    clearTimeout(pickTimer);
    const q = pickInput.value.trim();
    if (q.length < 2 || q.includes(" - ")) return;
    pickTimer = setTimeout(() => suggest(q).catch(() => { /* gợi ý không bắt buộc */ }), 300);
  });

  async function openStudent(text) {
    hideAlert(alertBox);
    const code = codeOf(text);
    if (!code) {
      showAlert(alertBox, "error", "Nhập mã sinh viên hoặc họ tên.");
      return;
    }
    setBusy(pickButton, true, "Đang mở…");
    try {
      let account = found.get(code);
      if (!account) {
        // Gõ họ tên hoặc mã chưa có trong gợi ý: tìm lại, đúng 1 kết quả thì lấy luôn
        const items = await suggest(String(text).trim());
        account = items.find((u) => u.userId.toUpperCase() === code) ?? (items.length === 1 ? items[0] : null);
        if (!account) {
          showAlert(alertBox, "error", items.length ? "Có nhiều sinh viên khớp, hãy chọn một người trong danh sách gợi ý." : "Không tìm thấy sinh viên.");
          return;
        }
      }
      student = account;
      pickInput.value = `${account.userId} - ${account.fullName}`;
      info.textContent = `Đang xem: ${account.fullName} (${account.userId}), ${account.email}`;
      history.replaceState(null, "", `?student=${encodeURIComponent(account.userId)}`);
      closeForm();
      view.hidden = false;
      await load();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    } finally {
      setBusy(pickButton, false);
    }
  }

  pickForm.addEventListener("submit", (e) => {
    e.preventDefault();
    openStudent(pickInput.value);
  });

  // ----- Bảng điểm -----

  async function load() {
    if (!student) return;
    const no = ++request;
    try {
      const data = await api(`${base()}?${filters()}`);
      if (no !== request) return;
      courses = data.courses ?? [];
      showSummary(data.summary ?? {});
      render();
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) view.hidden = true;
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
      ? "Sinh viên chưa có môn nào. Bấm Thêm môn để nhập điểm."
      : "Không có môn nào khớp bộ lọc.";
    rowsBody.replaceChildren(...shown.map(row));
  }

  function row(c) {
    const name = el("td", { class: "wrap" }, el("span", { text: c.courseName }));
    const tags = [];
    if (c.courseCode) tags.push(el("span", { text: c.courseCode }));
    if (c.isOfficial) tags.push(el("span", { class: "badge badge-qldt", text: "Khảo thí" }));
    if (c.isRetakeResult) tags.push(el("span", { class: "badge badge-role", text: "Thi lại" }));
    if (c.attempts > 1) tags.push(el("span", { class: "badge badge-pending", text: `Học ${c.attempts} lần, tính lần mới nhất` }));
    if (tags.length) name.append(el("span", { class: "cell-sub grade-tags" }, ...tags));

    const actions = el("td", { class: "row-actions" },
      el("button", { class: "button button-link", type: "button", text: "Sửa", "aria-label": `Sửa ${c.courseName}`, onclick: () => openForm(c) }),
      el("button", { class: "button button-link danger", type: "button", text: "Xoá", "aria-label": `Xoá ${c.courseName}`, onclick: () => remove(c) }));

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

  // ----- Thêm / sửa môn -----

  function openForm(c = null) {
    editing = c;
    form.reset();
    clearErrors(form);
    hideAlert(alertBox);
    title.textContent = c ? `Sửa môn ${c.courseName}` : `Thêm môn cho ${student.fullName}`;
    if (c?.isOfficial) {
      showAlert(alertBox, "info", "Môn này lấy từ file PDF Khảo thí. Lưu thay đổi thì điểm thành điểm nhập tay: điểm học phần và điểm chữ tính lại từ TP1, TP2, Thi; huỷ đợt nhập sau này sẽ không đụng tới môn này.");
    }
    submit.textContent = c ? "Lưu thay đổi" : "Thêm môn";
    if (c) {
      semesterSelect.value = c.semesterId;
      nameInput.value = c.courseName;
      creditsInput.value = c.credits ?? "";
      document.getElementById("c-tp1").value = c.tP1 ?? "";
      document.getElementById("c-tp2").value = c.tP2 ?? "";
      document.getElementById("c-exam").value = c.finalExam ?? "";
      document.getElementById("c-special").value = c.specialGradeCode ?? "";
      if (c.courseId) {
        catalog.set(nameKey(c.courseName), { courseId: c.courseId, courseName: c.courseName, credits: c.credits });
      }
    }
    panel.hidden = false;
    panel.scrollIntoView({ behavior: "smooth", block: "start" });
    nameInput.focus({ preventScroll: true });
  }

  function closeForm() {
    editing = null;
    panel.hidden = true;
  }

  let courseTimer = null;
  nameInput.addEventListener("input", () => {
    clearTimeout(courseTimer);
    const match = catalog.get(nameKey(nameInput.value));
    if (match?.credits) creditsInput.value = match.credits;
    courseTimer = setTimeout(async () => {
      const q = nameInput.value.trim();
      if (q.length < 2) return;
      try {
        const items = await api(`/api/admin/student-grades/courses?search=${encodeURIComponent(q)}`);
        catalog = new Map(items.filter((i) => !i.isPersonal).map((i) => [nameKey(i.courseName), i]));
        courseOptions.replaceChildren(...[...catalog.values()].map((i) =>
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
      semesterId: Number(semesterSelect.value) || 0,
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
        ? await api(`${base()}/courses/${editing.studentCourseId}`, { method: "PUT", body })
        : await api(`${base()}/courses`, { method: "POST", body });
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
    const from = c.isOfficial ? " Điểm này lấy từ file PDF Khảo thí." : "";
    if (!window.confirm(`Xoá môn "${c.courseName}" khỏi bảng điểm của ${student.fullName}?${from}`)) return;
    try {
      const result = await api(`${base()}/courses/${c.studentCourseId}`, { method: "DELETE" });
      await load();
      showAlert(alertBox, "success", result.message);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  document.getElementById("add-course").addEventListener("click", () => openForm());
  document.getElementById("c-cancel").addEventListener("click", closeForm);
  document.getElementById("grade-tools").addEventListener("submit", (e) => e.preventDefault());
  document.getElementById("filter-form").addEventListener("submit", (e) => e.preventDefault());
  search.addEventListener("input", render);
  statusFilter.addEventListener("change", render);
  yearSelect.addEventListener("change", load);
  termSelect.addEventListener("change", load);

  // ----- Khởi động -----

  (async () => {
    try {
      const semesters = await api("/api/admin/student-grades/semesters");
      const years = [...new Set(semesters.map((s) => s.academicYear))].sort().reverse();
      yearSelect.append(...years.map((y) => el("option", { value: y, text: y })));
      semesterSelect.append(
        el("option", { value: "", text: "Chọn học kỳ" }),
        ...semesters.map((s) => el("option", { value: s.semesterId, text: `${s.termNo === 3 ? "Học kỳ hè" : `Học kỳ ${s.termNo}`}, ${s.academicYear}` })));
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
    const initial = queryParam("student");
    if (initial) {
      pickInput.value = initial;
      openStudent(initial);
    }
  })();
}
