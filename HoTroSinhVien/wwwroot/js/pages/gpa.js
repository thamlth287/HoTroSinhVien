// Điểm và GPA: tab Bảng điểm (điểm thật) và tab Giả lập GPA (bản sao để thử điểm, GPA mục tiêu).
// Ghép giao diện bản GPA-Nhaphockma (grades.html) vào giao diện chung, dùng api.js (token tự gia hạn).
import { api, ApiError, requireLogin, session } from "../api.js";
import { initAppShell } from "../app-shell.js";
import { hideAlert, setBusy, showAlert } from "../ui.js";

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
    let courses = [];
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
        ? "Chưa có môn nào. Điểm sẽ hiện ở đây khi quản trị viên nhập."
        : "Không có môn nào khớp bộ lọc.";
      rowsBody.replaceChildren(...shown.map(row));
    }

    // Bảng điểm chỉ để xem: sinh viên không thêm / sửa / xoá môn (quản trị viên nhập điểm)
    function row(c) {
      const name = el("td", { class: "wrap" }, el("span", { text: c.courseName }));
      const tags = [];
      if (c.isOfficial) tags.push(el("span", { class: "badge badge-qldt", text: "Khảo thí" }));
      if (c.isRetakeResult) tags.push(el("span", { class: "badge badge-role", text: "Thi lại" }));
      if (c.attempts > 1) tags.push(el("span", { class: "badge badge-pending", text: `Học ${c.attempts} lần, tính lần mới nhất` }));
      if (tags.length) name.append(el("span", { class: "cell-sub grade-tags" }, ...tags));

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
        el("td", {}, statusBadge(c.status)));
    }

    search.addEventListener("input", render);
    statusFilter.addEventListener("change", render);
    document.getElementById("grade-tools").addEventListener("submit", (e) => e.preventDefault());

    return { load, all: () => courses };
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
      mix.show(goal, data?.courses ?? []);
    }

    // ----- Cần bao nhiêu môn A+, A, B+, B, C+, C -----
    // Điểm cần có ở R tín chỉ còn lại: P = mục tiêu x (K + R) - GPA hiện tại x K (K = tín chỉ đã có điểm).
    // Mỗi phương án dùng 2 mức: "cao" (>= trung bình cần) cho một số môn, "thấp" (< trung bình cần) cho các môn còn lại.
    const mix = (() => {
      const box = document.getElementById("goal-mix");
      const creditsInput = document.getElementById("mix-credits");
      const source = document.getElementById("mix-source");
      const mixVerdict = document.getElementById("mix-verdict");
      const wrap = document.getElementById("mix-wrap");
      const rows = document.getElementById("mix-rows");
      const note = document.getElementById("mix-note");
      const LEVELS = ["A+", "A", "B+", "B", "C+", "C"];
      const UNIT = 3;   // không biết từng môn bao nhiêu tín chỉ: coi mỗi môn 3 tín chỉ
      const EPS = 1e-9;
      let override = null;        // số tín chỉ SV tự nhập (null = tự lấy)
      let programRemaining;       // undefined = chưa hỏi; null = chưa chọn CTĐT / lỗi
      let last = null;

      async function loadProgram() {
        if (programRemaining !== undefined) return;
        programRemaining = null;
        try {
          const p = await api("/api/gpa/progress");
          const t = p.totals;
          if (t) programRemaining = Math.max(0, t.requiredCredits - t.earnedCredits - t.inProgressCredits);
        } catch { /* không bắt buộc */ }
        if (last) show(...last);
      }

      const count = (n, letter, credits, approx) =>
        `${approx ? "khoảng " : ""}${n} môn ${letter} (${credits} tín chỉ)`;

      function show(goal, courses) {
        last = [goal, courses];
        if (!goal || !goal.reliable) {
          box.hidden = true;
          return;
        }
        box.hidden = false;

        // Môn chưa có điểm trong bảng (đủ cả khoá chỉ khi không lọc học kỳ)
        const pending = courses
          .filter((c) => c.status === "PENDING" && c.includeInGpa && c.credits > 0 && !deleted.has(c.simulationCourseId))
          .map((c) => Number(c.credits));
        const pendingSum = pending.reduce((a, b) => a + b, 0);

        let R = override;
        if (R === null) {
          if (goal.pendingCredits > 0) {
            R = goal.pendingCredits;
            source.textContent = "Lấy theo các môn chưa có điểm trong bảng giả lập. Sửa số này nếu bạn còn môn chưa thêm vào bảng.";
          } else if (programRemaining > 0) {
            R = programRemaining;
            source.textContent = "Lấy theo chương trình đào tạo (tín chỉ còn thiếu, có thể gồm GDTC, GDQP không tính GPA). Sửa nếu cần.";
          } else {
            loadProgram();
            source.textContent = "Nhập số tín chỉ bạn còn phải học, hoặc thêm các môn sắp học vào bảng (để trống điểm).";
          }
        } else {
          source.textContent = "Số tín chỉ bạn tự nhập. Xoá ô để lấy lại tự động.";
        }
        if (document.activeElement !== creditsInput) creditsInput.value = R ?? "";

        rows.replaceChildren();
        wrap.hidden = true;
        note.textContent = "";
        mixVerdict.className = "goal-verdict";
        if (!R || R <= 0) {
          mixVerdict.textContent = "Chưa biết số tín chỉ còn lại nên chưa tính được.";
          return;
        }

        const K = goal.knownCredits;
        const target = Number(goal.targetGpa);
        const have = Number(goal.currentGpa ?? 0) * K;
        const P = target * (K + R) - have;
        const need = P / R;
        const scale = new Map(goal.gradeScales.map((g) => [g.letterGrade, Number(g.gradePoint)]));
        const levels = LEVELS.filter((l) => scale.has(l)).map((l) => ({ letter: l, point: scale.get(l) }));
        if (levels.length === 0) {
          mixVerdict.textContent = "Bảng quy đổi điểm chưa có các mức A+ đến C.";
          return;
        }
        const finalGpa = (points) => (have + points) / (K + R);

        if (need > levels[0].point + EPS) {
          mixVerdict.textContent = `Không đạt được GPA ${gpa(target)} với ${R} tín chỉ còn lại: dù tất cả đạt ${levels[0].letter}, GPA cuối khoá chỉ là ${gpa(finalGpa(levels[0].point * R))}.`;
          mixVerdict.classList.add("is-bad");
          return;
        }
        const lowest = levels.at(-1);
        if (need <= lowest.point + EPS) {
          mixVerdict.textContent = need <= 0
            ? `Bạn đã chắc chắn đạt GPA ${gpa(target)}, chỉ cần qua các môn còn lại.`
            : `Chỉ cần ${R} tín chỉ còn lại đều đạt ${lowest.letter} trở lên (trung bình ${gpa(need)}) là đạt GPA ${gpa(target)}.`;
          mixVerdict.classList.add("is-ok");
          return;
        }

        // Biết từng môn còn lại (đúng tổng tín chỉ): đếm môn thật, môn nhiều tín chỉ nhận mức cao trước
        const exact = override === null && pending.length > 0 && pendingSum === R;
        const sorted = exact ? [...pending].sort((a, b) => b - a) : [];
        const totalCourses = exact ? pending.length : Math.ceil(R / UNIT);

        function split(x) {   // x = số tín chỉ tối thiểu ở mức cao
          if (exact) {
            let n = 0, credits = 0;
            while (credits < x - EPS && n < sorted.length) credits += sorted[n++];
            return { n, credits };
          }
          const n = Math.ceil((x - EPS) / UNIT);
          return { n, credits: Math.min(R, n * UNIT) };
        }

        const highs = levels.filter((l) => l.point >= need - EPS).reverse();   // từ mức vừa đủ lên A+
        const lows = levels.filter((l) => l.point < need - EPS);                // từ mức ngay dưới xuống C
        const plans = [];
        const all = highs[0];
        plans.push({ high: `Tất cả ${totalCourses} môn đạt ${all.letter} trở lên`, low: "–", gpa: finalGpa(all.point * R) });
        for (const low of lows) {
          for (const high of highs) {
            const x = (P - low.point * R) / (high.point - low.point);
            const { n, credits } = split(x);
            if (n >= totalCourses) continue;   // = "tất cả đạt mức cao"
            plans.push({
              high: count(n, high.letter, credits, !exact),
              low: `${count(totalCourses - n, low.letter, R - credits, !exact)} trở lên`,
              gpa: finalGpa(high.point * credits + low.point * (R - credits)),
            });
          }
        }

        mixVerdict.textContent = `Để đạt GPA ${gpa(target)}, ${R} tín chỉ còn lại cần trung bình ${gpa(need)} (hệ 4). Một số cách phân bổ:`;
        mixVerdict.classList.add("is-ok");
        rows.replaceChildren(...plans.slice(0, 12).map((p, i) => el("tr", {},
          el("td", { text: i === 0 ? "Đều nhau" : `Cách ${i}` }),
          el("td", {}, el("strong", { text: p.high })),
          el("td", { text: p.low }),
          el("td", { class: "num", text: gpa(p.gpa) }))));
        wrap.hidden = false;
        note.textContent = exact
          ? "Đếm theo các môn chưa có điểm trong bảng, môn nhiều tín chỉ được tính đạt mức cao trước (ít môn nhất)."
          : `Không biết từng môn bao nhiêu tín chỉ nên tạm coi mỗi môn ${UNIT} tín chỉ.`;
      }

      creditsInput.addEventListener("input", () => {
        const v = numberOrNull(creditsInput.value);
        override = v === null || Number.isNaN(v) || v <= 0 ? null : Math.round(v);
        if (last) show(...last);
      });
      document.getElementById("mix-form").addEventListener("submit", (e) => e.preventDefault());

      return { show };
    })();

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
      // Không có cột Học kỳ: môn dự kiến tự gán học kỳ (defaultSemester), GPA mục tiêu tính trên toàn khoá

      // Môn chép từ bảng điểm thật: điểm thật không sửa / xoá được (máy chủ cũng chặn).
      // Đã có kết quả -> khoá cả dòng; đang học -> chỉ thử được điểm còn trống.
      const real = Boolean(c.fromTranscript);
      const lockedAll = Boolean(c.locked);
      const nameCell = el("td", { class: "wrap" });
      if (isNew) {
        nameCell.append(input(c, "courseName", { type: "text", maxLength: 200, placeholder: "Tên môn", "aria-label": "Tên" }));
      } else {
        nameCell.append(el("span", { text: c.courseName }));
        if (lockedAll) nameCell.append(el("span", { class: "cell-sub", text: "Điểm thật, không sửa được" }));
        else if (real) nameCell.append(el("span", { class: "cell-sub", text: "Đang học: thử được điểm còn trống" }));
        else nameCell.append(el("span", { class: "cell-sub", text: "Môn dự kiến" }));
        if (c.attempts > 1) nameCell.append(el("span", { class: "cell-sub", text: `Học ${c.attempts} lần, tính lần mới nhất` }));
      }

      const fixed = (text) => el("span", { class: "cell-fixed", text });
      const scoreInput = (field, label, locked) => el("td", { class: "num" }, locked
        ? fixed(score(value(c, field)))
        : input(c, field, { type: "number", min: 0, max: 10, step: 0.1, inputMode: "decimal", class: "input-score", "aria-label": label }));

      const tr = el("tr", { "data-id": id, class: [isNew ? "is-new" : "", drafts.has(id) ? "is-dirty" : "", lockedAll ? "is-locked" : ""].join(" ").trim() },
        nameCell,
        el("td", { class: "num" }, real
          ? fixed(fmt(c.credits))
          : input(c, "credits", { type: "number", min: 1, max: 15, step: 1, inputMode: "numeric", class: "input-score", "aria-label": "Số tín chỉ" })),
        scoreInput("componentScore1", "TP1", lockedAll || c.lockedTP1),
        scoreInput("componentScore2", "TP2", lockedAll || c.lockedTP2),
        scoreInput("finalExamScore", "Điểm thi", lockedAll),
        el("td", {}, lockedAll
          ? fixed(c.resultCode ?? "")
          : input(c, "resultCode", { type: "text", maxLength: 10, class: "input-code", placeholder: "", spellcheck: false, "aria-label": "Mã kết quả" })),
        el("td", { class: "num", "data-cell": "score" }),
        el("td", { "data-cell": "letter" }),
        el("td", { "data-cell": "status" }),
        el("td", { class: "row-actions" }, real
          ? null
          : el("button", { class: "button button-link danger", type: "button", text: "Xoá", "aria-label": `Xoá ${c.courseName || "môn mới"} khỏi bảng giả lập`, onclick: () => removeRow(c) })));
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
    setView(view);
  })();
}
