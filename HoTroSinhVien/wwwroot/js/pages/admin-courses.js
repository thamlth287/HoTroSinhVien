import { api, requireLogin } from "../api.js";
import { requireAdmin } from "../app-shell.js";
import { initAdminShell, scrollToAdminPanel } from "../admin-shell.js";
import { clearErrors, handleFormError, hideAlert, setBusy, showAlert, showFieldErrors } from "../ui.js";
import { cell, actionButton, confirmAdmin, element } from "../admin-ui.js";

const PAGE_SIZE = 20;

if (requireLogin() && requireAdmin()) {
  initAdminShell();

  const form = document.getElementById("course-form");
  const alertBox = document.getElementById("alert");
  const submit = document.getElementById("submit");
  const cancelEdit = document.getElementById("cancel-edit");
  const formTitle = document.getElementById("form-title");
  const rows = document.getElementById("course-rows");
  const table = document.getElementById("course-table");
  const summary = document.getElementById("summary");
  const filterForm = document.getElementById("filter-form");
  const searchInput = document.getElementById("search");
  const gpaFilter = document.getElementById("gpa-filter");
  const codeFilter = document.getElementById("code-filter");
  const pager = document.getElementById("pager");
  const prev = document.getElementById("prev");
  const next = document.getElementById("next");
  const pageInfo = document.getElementById("page-info");

  // Lấy ô nhập theo id, KHÔNG dùng form.name / form.code: form.name là thuộc tính name của chính thẻ form
  const codeInput = document.getElementById("code");
  const nameInput = document.getElementById("name");
  const creditsInput = document.getElementById("credits");
  const gpaInput = document.getElementById("countsTowardGpa");

  let page = 1;
  let result = { items: [], totalCount: 0, totalPages: 0 };
  let editingId = null;

  // Gõ chữ thường vẫn thấy in hoa ngay (máy chủ cũng tự viết hoa)
  codeInput.addEventListener("input", () => {
    const { selectionStart, selectionEnd } = codeInput;
    codeInput.value = codeInput.value.toUpperCase();
    codeInput.setSelectionRange(selectionStart, selectionEnd);
  });

  // Danh sách

  function render() {
    const { items, totalCount, totalPages } = result;
    const filtered = searchInput.value.trim() !== "" || gpaFilter.value !== "" || codeFilter.value !== "";

    table.hidden = items.length === 0;
    summary.textContent = totalCount === 0
      ? (filtered ? "Không có môn nào khớp bộ lọc." : "Chưa có môn học nào. Thêm môn đầu tiên ở khung trên.")
      : `${totalCount} môn${filtered ? " khớp bộ lọc" : ""}.`;

    rows.replaceChildren(
      ...items.map((c) => {
        const tr = document.createElement("tr");
        tr.classList.toggle("is-editing", c.id === editingId);

        const code = document.createElement("td");
        if (c.code) {
          const strong = document.createElement("strong");
          strong.textContent = c.code;
          code.append(strong);
        } else {
          const missing = document.createElement("span");
          missing.className = "badge badge-pending";
          missing.textContent = "Chưa có mã";
          code.append(missing);
        }

        const gpa = document.createElement("td");
        const badge = document.createElement("span");
        badge.className = c.countsTowardGpa ? "badge badge-active" : "badge badge-role";
        badge.textContent = c.countsTowardGpa ? "Có tính" : "Không tính";
        gpa.append(badge);

        const actions = document.createElement("td");
        const box = document.createElement("div");
        box.className = "row-actions";
        box.append(
          actionButton("Sửa", () => startEdit(c)),
          actionButton("Kỹ năng", () => editSkills(c)),
          actionButton("Xoá", () => remove(c), "danger"),
        );
        actions.append(box);

        tr.append(code, cell(c.name, "wrap"), cell(c.credits ?? "Chưa rõ", "num"), gpa, actions);
        return tr;
      }),
    );

    pager.hidden = totalPages <= 1;
    pageInfo.textContent = `Trang ${page}/${totalPages}`;
    prev.disabled = page <= 1;
    next.disabled = page >= totalPages;
  }

  const dialog = document.getElementById("skill-dialog");
  const skillForm = document.getElementById("skill-form");
  const saveSkills = document.getElementById("skill-save");
  const closeSkills = document.getElementById("skill-close");
  closeSkills.onclick = () => dialog.close();
  dialog.oncancel = event => { if (closeSkills.disabled) event.preventDefault(); };

  async function editSkills(course) {
    const path = `/api/admin/courses/${course.id}/skills`;
    const errorBox = document.getElementById("skill-error");
    try {
      const { skills, weights } = await api(path);
      if (dialog.open) return;
      skillForm.reset();
      errorBox.textContent = "";
      document.getElementById("skill-title").textContent = "Kỹ năng · " + course.name;
      document.getElementById("skill-current").textContent = weights.length
        ? (weights[0].isVerified ? "Đã xác minh" : "Đề xuất") + " · " + [...new Set(weights.map(w => w.source))].join(", ")
        : "Chưa có trọng số";
      const inputs = [];
      const fields = document.getElementById("skill-fields");
      fields.replaceChildren();
      for (const skill of skills) {
        const old = weights.find(w => w.skillId === skill.skillId);
        if (!skill.isActive && !old) continue;
        const input = element("input", { type:"number", min:0, max:100, step:0.0001,
          value:old ? +(old.weight * 100).toFixed(4) : "", disabled:!skill.isActive });
        fields.append(element("label", {class:"field"}, skill.skillName +
          (skill.isActive ? " (%)" : " (ngừng dùng, sẽ bỏ khi lưu)"), input));
        if (skill.isActive) inputs.push({input, skillId:skill.skillId});
      }
      const units = input => Math.round((input.valueAsNumber || 0) * 10000);
      function refresh() {
        const sum = inputs.reduce((s, x) => s + units(x.input), 0);
        document.getElementById("skill-total").textContent = `Tổng ${sum/10000}% / 100%`;
        saveSkills.disabled = sum !== 1000000;
      }
      fields.oninput = refresh;
      refresh();
      skillForm.onsubmit = async event => {
        event.preventDefault();
        if (saveSkills.disabled || closeSkills.disabled) return;
        const source = document.getElementById("skill-source").value.trim();
        const isVerified = document.getElementById("skill-verified").checked;
        if (!source) { errorBox.textContent = "Hãy nhập nguồn đối chiếu."; return; }
        if (weights[0]?.isVerified && !isVerified &&
            !window.confirm("Lưu dưới dạng đề xuất sẽ bỏ trạng thái đã xác minh của môn. Tiếp tục?")) return;
        const next = inputs.map(({input,skillId}) => ({skillId,weight:units(input)/1000000,source,isVerified}))
          .filter(w => w.weight > 0);
        closeSkills.disabled = true;
        setBusy(saveSkills,true,"Đang lưu…");
        try {
          await api(path,{method:"PUT", body:{previous:weights, weights:next}});
          dialog.close();
          showAlert(alertBox,"success","Đã lưu trọng số cho " + course.name);
        } catch (error) {
          errorBox.textContent = error.message;
        } finally {
          closeSkills.disabled = false;
          setBusy(saveSkills,false);
          refresh();
        }
      };
      dialog.showModal();
    } catch (error) {
      showAlert(alertBox,"error",error.message);
    }
  }

  async function load() {
    const params = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE) });
    const search = searchInput.value.trim();
    if (search) params.set("search", search);
    if (gpaFilter.value) params.set("countsTowardGpa", gpaFilter.value);
    if (codeFilter.value) params.set("missingCode", codeFilter.value);

    try {
      result = await api(`/api/courses?${params}`);
      // Xoá môn cuối cùng của trang cuối -> lùi về trang trước
      if (result.items.length === 0 && page > 1) {
        page = Math.max(1, result.totalPages);
        return load();
      }
      render();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  // Gõ xong 300 ms mới tìm, tránh gọi API sau từng phím
  let searchTimer;
  searchInput.addEventListener("input", () => {
    clearTimeout(searchTimer);
    searchTimer = setTimeout(() => { page = 1; load(); }, 300);
  });
  gpaFilter.addEventListener("change", () => { page = 1; load(); });
  codeFilter.addEventListener("change", () => { page = 1; load(); });
  filterForm.addEventListener("submit", (event) => {
    event.preventDefault();
    clearTimeout(searchTimer);
    page = 1;
    load();
  });
  prev.addEventListener("click", () => { page -= 1; load(); });
  next.addEventListener("click", () => { page += 1; load(); });

  // Thêm / sửa

  /** "MÃ - Tên", hoặc chỉ tên khi môn chưa có mã. */
  const label = (c) => (c.code ? `${c.code} - ${c.name}` : c.name);

  function startEdit(course) {
    editingId = course.id;
    codeInput.value = course.code ?? "";
    nameInput.value = course.name;
    creditsInput.value = course.credits ?? "";
    gpaInput.checked = course.countsTowardGpa;
    formTitle.textContent = course.code ? `Sửa môn ${course.code}` : `Sửa môn ${course.name} (chưa có mã)`;
    submit.textContent = "Lưu thay đổi";
    cancelEdit.hidden = false;
    clearErrors(form);
    hideAlert(alertBox);
    render();
    scrollToAdminPanel(form.closest(".panel"), nameInput);
  }

  function resetForm() {
    editingId = null;
    form.reset();
    formTitle.textContent = "Thêm môn học";
    submit.textContent = "Thêm môn học";
    cancelEdit.hidden = true;
    clearErrors(form);
    render();
  }

  cancelEdit.addEventListener("click", resetForm);

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    clearErrors(form);
    hideAlert(alertBox);

    // Ô number trả về "" khi gõ chữ hoặc để trống; số lẻ (2.5) sẽ bị bộ đọc JSON của máy chủ từ chối
    const creditsText = creditsInput.value.trim();
    if (creditsInput.validity.badInput || (creditsText !== "" && !Number.isInteger(Number(creditsText)))) {
      showFieldErrors(form, { credits: ["Số tín chỉ phải là số nguyên từ 1 đến 15."] });
      return;
    }
    const body = {
      code: codeInput.value.trim() === "" ? null : codeInput.value.trim(),
      name: nameInput.value.trim(),
      credits: creditsText === "" ? null : Number(creditsText),
      countsTowardGpa: gpaInput.checked,
    };
    const isEdit = editingId !== null;

    setBusy(submit, true, "Đang lưu...");
    try {
      const saved = isEdit
        ? await api(`/api/admin/courses/${editingId}`, { method: "PUT", body })
        : await api("/api/admin/courses", { method: "POST", body });
      setBusy(submit, false);
      resetForm();
      showAlert(alertBox, "success", `${isEdit ? "Đã lưu" : "Đã thêm"} môn ${label(saved)}.`);
      await load();
    } catch (error) {
      setBusy(submit, false);
      handleFormError(form, alertBox, error);
    }
  });

  // Xoá

  async function remove(course) {
    if (!await confirmAdmin(`Xoá môn ${label(course)}? Thao tác này không hoàn tác được.`)) return;
    hideAlert(alertBox);
    try {
      const response = await api(`/api/admin/courses/${course.id}`, { method: "DELETE" });
      if (editingId === course.id) resetForm();
      showAlert(alertBox, "success", response.message);
      await load();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  // Nhập từ Excel

  const importForm = document.getElementById("import-form");
  const importFile = document.getElementById("import-file");
  const importCheck = document.getElementById("import-check");
  const importSave = document.getElementById("import-save");
  const importAlert = document.getElementById("import-alert");
  const importResult = document.getElementById("import-result");
  const importSummary = document.getElementById("import-summary");
  const importRows = document.getElementById("import-rows");

  const ACTION_TEXT = { CREATE: "Thêm mới", UPDATE: "Cập nhật", FILL_CODE: "Điền mã", UNCHANGED: "Giữ nguyên", ERROR: "Lỗi" };
  const ACTION_BADGE = { CREATE: "badge-active", UPDATE: "badge-pending", FILL_CODE: "badge-pending", UNCHANGED: "badge-role", ERROR: "badge-locked" };
  const MAX_FILE_BYTES = 2 * 1024 * 1024;

  function resetImport() {
    importResult.hidden = true;
    importSave.hidden = true;
    importRows.replaceChildren();
    hideAlert(importAlert);
  }

  // Đổi file -> phải kiểm tra lại trước khi lưu
  importFile.addEventListener("change", resetImport);

  function renderImport(report) {
    // Gộp các lỗi của cùng một dòng thành một câu
    const messages = new Map();
    for (const error of report.errors) {
      messages.set(error.rowNumber, [...(messages.get(error.rowNumber) ?? []), error.message]);
    }

    importRows.replaceChildren(
      ...report.rows.map((row) => {
        const tr = document.createElement("tr");
        const isError = row.action === "ERROR";
        tr.classList.toggle("is-error", isError);

        const badgeCell = document.createElement("td");
        const badge = document.createElement("span");
        badge.className = `badge ${ACTION_BADGE[row.action]}`;
        badge.textContent = ACTION_TEXT[row.action];
        badgeCell.append(badge);

        tr.append(
          cell(String(row.rowNumber), "num"),
          cell(row.code || (isError ? "(trống)" : "Chưa có mã")),
          isError ? cell(messages.get(row.rowNumber).join(" "), "error-text") : cell(row.name, "wrap"),
          cell(isError ? "" : (row.credits ?? "Chưa rõ"), "num"),
          cell(isError ? "" : (row.countsTowardGpa ? "Có" : "Không")),
          badgeCell,
        );
        return tr;
      }),
    );

    const errorRows = messages.size;
    const changes = report.created + report.updated;
    const counts = `${report.totalRows} dòng: ${report.created} thêm mới, ${report.updated} cập nhật, ${report.unchanged} giữ nguyên`;

    if (report.saved) {
      importSummary.textContent = `Đã lưu. ${counts}.`;
      importSave.hidden = true;
    } else if (errorRows > 0) {
      importSummary.textContent = `${counts}, ${errorRows} dòng lỗi. Sửa các dòng tô đỏ trong file rồi tải lên lại - chưa lưu dòng nào.`;
      importSave.hidden = true;
    } else if (changes === 0) {
      importSummary.textContent = `${counts}. Không có gì thay đổi so với hệ thống.`;
      importSave.hidden = true;
    } else {
      importSummary.textContent = `File hợp lệ. ${counts}. Kiểm tra lại bảng bên dưới rồi bấm Lưu.`;
      importSave.hidden = false;
      importSave.textContent = `Lưu ${changes} môn vào hệ thống`;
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
      const report = await api(`/api/admin/courses/import?dryRun=${dryRun}`, { method: "POST", body });
      setBusy(button, false);
      renderImport(report);
      if (report.saved) {
        importForm.reset();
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

  load();
}
