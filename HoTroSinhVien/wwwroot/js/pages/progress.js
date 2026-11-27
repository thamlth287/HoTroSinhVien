import { api, requireLogin, session } from "../api.js";
import { initAppShell } from "../app-shell.js";
import { hideAlert, setBusy, showAlert } from "../ui.js";

const STATUS = {
  PASSED: ["Đạt", "badge-active"],
  IN_PROGRESS: ["Đang học", "badge-today"],
  FAILED: ["Trượt / nợ", "badge-locked"],
  NOT_TAKEN: ["Chưa học", "badge-role"]
};
const TRACK_TEXT = { DO_AN: "Đồ án TN", THI_TN: "Thi TN" };

function el(tag, attrs = {}, ...children) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(attrs)) {
    if (value === null || value === undefined || value === false) continue;
    if (key === "text") node.textContent = value;
    else if (key === "class") node.className = value;
    else node.setAttribute(key, value === true ? "" : value);
  }
  node.append(...children.filter((c) => c !== null && c !== undefined));
  return node;
}

const semesterText = (c) => (c.academicYear ? `${c.academicYear} · HK${c.termNo === 3 ? " hè" : c.termNo}` : "");

function statusCell(c) {
  const [text, cls] = STATUS[c.status] ?? [c.status, "badge-role"];
  const td = el("td", {}, el("span", { class: `badge ${cls}`, text }));
  if (c.letterGrade) td.append(" ", el("span", { class: "hint", text: c.letterGrade }));
  return td;
}

function courseRow(c, extraClass) {
  return el("tr", { class: extraClass, "data-status": c.status },
    el("td", {}, c.code ? el("strong", { text: c.code }) : el("span", { class: "badge badge-pending", text: "Chưa có mã" })),
    el("td", {}, c.name, c.track ? el("span", { class: "hint", text: ` (${TRACK_TEXT[c.track] ?? c.track})` }) : null),
    el("td", { class: "num", text: c.credits ?? "–" }),
    el("td", { text: semesterText(c) }),
    statusCell(c));
}

const visibleFor = (filter, status) =>
  !filter || (filter === "TODO" ? status === "NOT_TAKEN" || status === "FAILED" : status === filter);

if (requireLogin()) {
  initAppShell();
  const alertBox = document.getElementById("alert");
  if (session.user?.role !== "STUDENT") {
    showAlert(alertBox, "info", "Trang này dành cho tài khoản sinh viên.");
  } else {
    const form = document.getElementById("pick-form");
    const programSelect = document.getElementById("p-program");
    const trackField = document.getElementById("p-track-field");
    const trackSelect = document.getElementById("p-track");
    const saveButton = document.getElementById("p-save");
    const statusFilter = document.getElementById("f-status");
    const planBody = document.getElementById("plan-body");
    let data = null;

    function renderPlan() {
      const filter = statusFilter.value;
      planBody.replaceChildren();
      let shown = 0;
      for (const sem of data.semesters) {
        const body = el("tbody");
        for (const c of sem.required) {
          if (visibleFor(filter, c.status)) { body.append(courseRow(c)); shown++; }
        }
        for (const g of sem.groups) {
          const options = g.options.filter((o) => visibleFor(filter, o.status));
          // Lọc "còn phải học": nhóm đã đủ tín chỉ thì ẩn
          if (filter === "TODO" && g.done) continue;
          if (filter && options.length === 0) continue;
          const need = Math.max(0, g.creditsRequired - g.creditsEarned);
          body.append(el("tr", { class: "group-row" },
            el("td", { colspan: "5" },
              el("strong", { text: g.title }), g.groupCode ? ` (${g.groupCode})` : "",
              " — ", el("span", { class: `badge ${g.done ? "badge-active" : "badge-pending"}`,
                text: g.done ? `Đủ ${g.creditsRequired} TC` : `Đã có ${g.creditsEarned}/${g.creditsRequired} TC, còn thiếu ${need} TC` }))));
          for (const o of options) { body.append(courseRow(o, "option-row")); shown++; }
        }
        if (!body.children.length) continue;
        const credits = sem.required.reduce((s, c) => s + (c.credits ?? 0), 0) + sem.groups.reduce((s, g) => s + g.creditsRequired, 0);
        planBody.append(el("div", { class: "program-semester" },
          el("h3", {}, `Học kỳ ${sem.semesterNo} `, el("small", { text: `${credits} tín chỉ` })),
          el("div", { class: "table-wrap" },
            el("table", { class: "table progress-table" },
              el("thead", {}, el("tr", {},
                el("th", { scope: "col", text: "Mã" }), el("th", { scope: "col", text: "Môn học" }),
                el("th", { scope: "col", class: "num", text: "TC" }), el("th", { scope: "col", text: "Đã học" }),
                el("th", { scope: "col", text: "Kết quả" }))),
              body))));
      }
      if (!shown) planBody.append(el("p", { class: "lead", text: "Không có môn nào khớp bộ lọc." }));
    }

    function render(response) {
      data = response;
      const has = data.programId != null;
      if (has) programSelect.value = String(data.programId);
      trackField.hidden = !data.hasTracks;
      if (data.track) trackSelect.value = data.track;
      for (const id of ["stats", "bar", "plan-panel"]) document.getElementById(id).hidden = !has;
      document.getElementById("outside-panel").hidden = !has || data.outsideProgram.length === 0;
      if (!has) return;

      const t = data.totals;
      const pct = t.requiredCredits ? Math.min(100, Math.round((t.earnedCredits * 100) / t.requiredCredits)) : 0;
      document.getElementById("s-earned").textContent = `${t.earnedCredits}/${t.requiredCredits}`;
      document.getElementById("s-required").textContent = `hoàn thành ${pct}% chương trình`;
      document.getElementById("s-progress").textContent = t.inProgressCredits;
      document.getElementById("s-courses").textContent = `${t.passedCourses}/${t.requiredCourses}`;
      document.getElementById("s-courses-sub").textContent = `chưa học ${t.notTakenCourses} · trượt ${t.failedCourses}`;
      document.getElementById("s-groups").textContent = `${t.electiveGroupsDone}/${t.electiveGroups}`;
      const bar = document.getElementById("bar");
      bar.setAttribute("role", "progressbar");
      bar.setAttribute("aria-valuenow", String(pct));
      bar.setAttribute("aria-valuemin", "0");
      bar.setAttribute("aria-valuemax", "100");
      bar.setAttribute("aria-label", "Tín chỉ đã đạt so với chương trình");
      document.getElementById("bar-fill").style.width = `${pct}%`;

      renderPlan();
      document.getElementById("outside-rows").replaceChildren(...data.outsideProgram.map((c) => courseRow(c)));
    }

    async function load(track) {
      hideAlert(alertBox);
      try {
        render(await api(`/api/gpa/progress${track ? `?track=${encodeURIComponent(track)}` : ""}`));
      } catch (error) {
        showAlert(alertBox, "error", error.message);
      }
    }

    form.addEventListener("submit", async (event) => {
      event.preventDefault();
      hideAlert(alertBox);
      setBusy(saveButton, true, "Đang lưu…");
      try {
        const value = programSelect.value;
        render(await api("/api/gpa/program", { method: "PUT", body: { programId: value ? Number(value) : null } }));
        showAlert(alertBox, "success", value ? "Đã lưu chương trình đào tạo của bạn." : "Đã bỏ chọn chương trình.");
      } catch (error) {
        showAlert(alertBox, "error", error.message);
      } finally {
        setBusy(saveButton, false);
      }
    });
    trackSelect.addEventListener("change", () => load(trackSelect.value));
    statusFilter.addEventListener("change", () => data && renderPlan());

    (async () => {
      try {
        const programs = await api("/api/gpa/programs");
        programSelect.append(...programs.map((p) =>
          el("option", { value: String(p.id), text: `${p.suggested ? "★ " : ""}${p.name}` })));
        if (programs.length === 0) {
          document.getElementById("p-hint").textContent = "Quản trị viên chưa nhập chương trình đào tạo nào.";
          saveButton.disabled = true;
        }
      } catch (error) {
        showAlert(alertBox, "error", error.message);
      }
      await load();
    })();
  }
}
