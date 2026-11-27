import { api, requireLogin } from "../api.js";
import { initAppShell, requireAdmin } from "../app-shell.js";
import { hideAlert, setBusy, showAlert } from "../ui.js";

const TRACK_TEXT = { DO_AN: "Làm đồ án TN", THI_TN: "Thi tốt nghiệp" };
const MAX_FILE_BYTES = 2 * 1024 * 1024;

/** Tạo thẻ: el("td", { class: "num", text: "3" }, con...) */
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

const codeCell = (code) => (code
  ? el("td", {}, el("strong", { text: code }))
  : el("td", {}, el("span", { class: "badge badge-pending", text: "Chưa có mã" })));

const formatDate = (iso) => new Date(iso).toLocaleString("vi-VN", { dateStyle: "short", timeStyle: "short" });

if (requireLogin() && requireAdmin()) {
  initAppShell();

  const alertBox = document.getElementById("alert");
  const rows = document.getElementById("program-rows");
  const table = document.getElementById("program-table");
  const summary = document.getElementById("summary");
  const detail = document.getElementById("detail");
  const detailTitle = document.getElementById("detail-title");
  const detailSub = document.getElementById("detail-sub");
  const detailAlert = document.getElementById("detail-alert");
  const detailBody = document.getElementById("detail-body");

  let programs = [];
  let openId = null;

  // Danh sách

  function renderList() {
    table.hidden = programs.length === 0;
    summary.textContent = programs.length === 0
      ? "Chưa có chương trình nào. Nhập file kế hoạch giảng dạy ở khung trên."
      : `${programs.length} chương trình.`;

    rows.replaceChildren(...programs.map((p) => {
      const actions = el("div", { class: "row-actions" },
        el("button", { type: "button", class: "button button-link", text: openId === p.id ? "Đang xem" : "Xem" }),
        el("button", { type: "button", class: "button button-link danger", text: "Xoá" }));
      const [view, remove] = actions.children;
      view.addEventListener("click", () => openDetail(p.id));
      remove.addEventListener("click", () => removeProgram(p));

      const tr = el("tr", {},
        el("td", { class: "wrap" }, el("strong", { text: p.name }), p.note ? el("span", { class: "cell-sub", text: p.note }) : null),
        el("td", { class: "num", text: String(p.courseCount) }),
        el("td", { class: "num", text: String(p.groupCount) }),
        el("td", { text: formatDate(p.updatedAt) }),
        el("td", {}, actions));
      tr.classList.toggle("is-editing", p.id === openId);
      return tr;
    }));
  }

  async function loadList() {
    try {
      programs = await api("/api/admin/programs");
      renderList();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  async function removeProgram(p) {
    if (!window.confirm(`Xoá chương trình ${p.name}? Môn học trong danh mục vẫn giữ nguyên. Thao tác này không hoàn tác được.`)) return;
    hideAlert(alertBox);
    try {
      const response = await api(`/api/admin/programs/${p.id}`, { method: "DELETE" });
      if (openId === p.id) { openId = null; detail.hidden = true; }
      showAlert(alertBox, "success", response.message);
      await loadList();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  // Chi tiết theo học kỳ

  function courseRow(c, isOption) {
    const tr = el("tr", { class: isOption ? "option-row" : null },
      codeCell(c.code),
      el("td", { class: isOption ? "wrap option-name" : "wrap", text: c.name }),
      el("td", { class: "num", text: c.credits ?? "Chưa rõ" }),
      el("td", { text: isOption ? "Tự chọn" : "Bắt buộc" }),
      el("td", { text: TRACK_TEXT[c.track] ?? "" }));
    return tr;
  }

  function groupRows(g) {
    const title = el("td", { class: "wrap", colspan: "2" },
      el("strong", { text: g.title }),
      g.groupCode ? el("span", { class: "cell-sub", text: `Mã nhóm ${g.groupCode}` }) : null,
      g.note ? el("span", { class: "cell-sub", text: g.note }) : null,
      g.options.length === 0 ? el("span", { class: "cell-sub is-warning", text: "Nhóm chưa có môn nào." }) : null);
    const edit = el("button", { type: "button", class: "button button-link", text: "Sửa nhóm" });
    const head = el("tr", { class: "group-row" },
      title,
      el("td", { class: "num", text: `Cần ${g.creditsRequired}` }),
      el("td", { text: `Nhóm tự chọn (${g.options.length} môn)` }),
      el("td", {}, edit));
    edit.addEventListener("click", () => head.replaceWith(editRow(g, head)));
    return [head, ...g.options.map((o) => courseRow(o, true))];
  }

  function editRow(g, original) {
    const titleInput = el("input", { id: `g-title-${g.id}`, maxlength: "200", value: g.title });
    const creditsInput = el("input", { id: `g-credits-${g.id}`, type: "number", min: "1", max: "60", step: "1", value: String(g.creditsRequired) });
    const noteInput = el("input", { id: `g-note-${g.id}`, maxlength: "500", value: g.note ?? "" });
    const save = el("button", { type: "button", class: "button button-primary", text: "Lưu" });
    const cancel = el("button", { type: "button", class: "button button-secondary", text: "Huỷ" });
    const box = el("div", { class: "group-edit" },
      el("div", { class: "field toolbar-grow" }, el("label", { for: titleInput.id, text: "Tên nhóm" }), titleInput),
      el("div", { class: "field" }, el("label", { for: creditsInput.id, text: "Số TC phải chọn" }), creditsInput),
      el("div", { class: "field toolbar-grow" }, el("label", { for: noteInput.id, text: "Ghi chú" }), noteInput),
      save, cancel);
    const tr = el("tr", { class: "group-row" }, el("td", { colspan: "5" }, box));
    cancel.addEventListener("click", () => tr.replaceWith(original));
    save.addEventListener("click", async () => {
      hideAlert(detailAlert);
      const credits = Number(creditsInput.value);
      if (!Number.isInteger(credits) || credits < 1 || credits > 60) {
        showAlert(detailAlert, "error", "Số TC phải chọn là số nguyên từ 1 đến 60.");
        return;
      }
      setBusy(save, true, "Đang lưu...");
      try {
        await api(`/api/admin/programs/groups/${g.id}`, {
          method: "PUT",
          body: { title: titleInput.value.trim(), creditsRequired: credits, note: noteInput.value.trim() || null },
        });
        showAlert(detailAlert, "success", "Đã lưu nhóm tự chọn.");
        await openDetail(openId, false);
      } catch (error) {
        setBusy(save, false);
        showAlert(detailAlert, "error", error.message);
      }
    });
    return tr;
  }

  function renderDetail(p) {
    detailTitle.textContent = p.name;
    detailSub.textContent = `${p.note ? `${p.note}. ` : ""}Tổng ${p.totalCredits} tín chỉ (tính theo hướng làm đồ án tốt nghiệp; nhóm tự chọn tính số TC phải chọn).`;
    detailBody.replaceChildren(...p.semesters.map((s) => {
      const body = el("tbody", {},
        ...s.required.map((c) => courseRow(c, false)),
        ...s.groups.flatMap(groupRows));
      return el("div", { class: "program-semester" },
        el("h3", {}, `Học kỳ ${s.semesterNo}`, el("small", { text: `${s.credits} TC` })),
        el("div", { class: "table-wrap" },
          el("table", { class: "table" },
            el("thead", {}, el("tr", {},
              el("th", { scope: "col", text: "Mã HP" }),
              el("th", { scope: "col", text: "Tên học phần" }),
              el("th", { scope: "col", class: "num", text: "Số TC" }),
              el("th", { scope: "col", text: "Loại" }),
              el("th", { scope: "col", text: "Hướng TN" }))),
            body)));
    }));
  }

  async function openDetail(id, scroll = true) {
    hideAlert(alertBox);
    try {
      const p = await api(`/api/admin/programs/${id}`);
      openId = id;
      renderDetail(p);
      detail.hidden = false;
      renderList();
      if (scroll) detail.scrollIntoView({ behavior: "smooth", block: "start" });
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  // Nhập file

  const importForm = document.getElementById("import-form");
  const importFile = document.getElementById("import-file");
  const importCheck = document.getElementById("import-check");
  const importSave = document.getElementById("import-save");
  const importAlert = document.getElementById("import-alert");
  const importResult = document.getElementById("import-result");
  const importSummary = document.getElementById("import-summary");
  const importPrograms = document.getElementById("import-programs");

  function resetImport() {
    importResult.hidden = true;
    importSave.hidden = true;
    hideAlert(importAlert);
  }
  importFile.addEventListener("change", resetImport);

  function fillList(boxId, titleId, listId, items, title, toText) {
    const box = document.getElementById(boxId);
    box.hidden = items.length === 0;
    document.getElementById(titleId).textContent = title;
    document.getElementById(listId).replaceChildren(...items.map((i) => el("li", { text: toText(i) })));
  }

  function renderImport(report) {
    importPrograms.replaceChildren(...report.programs.map((p) => el("tr", {},
      el("td", { class: "wrap" }, el("strong", { text: p.name })),
      el("td", {}, el("span", {
        class: `badge ${p.action === "CREATE" ? "badge-active" : "badge-pending"}`,
        text: p.action === "CREATE" ? "Thêm mới" : "Thay toàn bộ",
      })),
      el("td", { class: "num", text: String(p.requiredCourses) }),
      el("td", { class: "num", text: String(p.electiveGroups) }),
      el("td", { class: "num", text: String(p.electiveOptions) }),
      el("td", { class: "num", text: String(p.totalCredits) }))));

    const errorsBox = document.getElementById("import-errors-box");
    errorsBox.hidden = report.errors.length === 0;
    document.getElementById("import-errors").replaceChildren(...report.errors.map((e) => el("tr", { class: "is-error" },
      el("td", { text: e.sheet }), el("td", { class: "num", text: e.row ?? "" }), el("td", { class: "wrap error-text", text: e.message }))));

    fillList("import-courses-box", "import-courses-title", "import-courses", report.coursesCreated,
      `${report.coursesCreated.length} môn mới sẽ thêm vào danh mục`,
      (c) => `${c.code ?? "Chưa có mã"} – ${c.name}${c.credits ? ` (${c.credits} TC)` : ""}`);
    fillList("import-filled-box", "import-filled-title", "import-filled", report.codesFilled,
      `${report.codesFilled.length} môn chưa có mã được điền mã`, (t) => t);
    fillList("import-warnings-box", "import-warnings-title", "import-warnings", report.warnings,
      `${report.warnings.length} cảnh báo (không chặn việc lưu)`,
      (w) => `${w.sheet}${w.row ? `, dòng ${w.row}` : ""}: ${w.message}`);

    const skipped = report.skippedSheets.length ? ` Bỏ qua sheet: ${report.skippedSheets.join(", ")}.` : "";
    const counts = `${report.programs.length} chương trình, ${report.coursesCreated.length} môn mới.${skipped}`;
    if (report.saved) {
      importSummary.textContent = `Đã lưu. ${counts}`;
      importSave.hidden = true;
    } else if (report.errors.length > 0) {
      importSummary.textContent = `${counts} Có ${report.errors.length} lỗi: sửa trong file rồi tải lên lại, chưa lưu gì.`;
      importSave.hidden = true;
    } else {
      importSummary.textContent = `File hợp lệ. ${counts} Kiểm tra bảng bên dưới rồi bấm Lưu.`;
      importSave.hidden = false;
      importSave.textContent = `Lưu ${report.programs.length} chương trình`;
    }
    importResult.hidden = false;
  }

  async function sendImport(dryRun, button) {
    hideAlert(importAlert);
    const file = importFile.files[0];
    if (!file) { showAlert(importAlert, "error", "Vui lòng chọn file Excel."); return; }
    if (file.size > MAX_FILE_BYTES) { showAlert(importAlert, "error", "File quá lớn, tối đa 2 MB."); return; }

    const body = new FormData();
    body.append("file", file);
    setBusy(button, true, dryRun ? "Đang kiểm tra..." : "Đang lưu...");
    try {
      const report = await api(`/api/admin/programs/import?dryRun=${dryRun}`, { method: "POST", body });
      setBusy(button, false);
      renderImport(report);
      if (report.saved) {
        importForm.reset();
        await loadList();
        if (openId) await openDetail(openId, false);
      }
    } catch (error) {
      setBusy(button, false);
      resetImport();
      showAlert(importAlert, "error", error.message);
    }
  }

  importForm.addEventListener("submit", (event) => { event.preventDefault(); sendImport(true, importCheck); });
  importSave.addEventListener("click", () => sendImport(false, importSave));

  loadList();
}
