import { api, requireLogin } from "../api.js";
import { initAppShell, requireAdmin } from "../app-shell.js";
import { dayName, formatDate } from "../profile-format.js";
import { clearErrors, handleFormError, hideAlert, readForm, setBusy, showAlert } from "../ui.js";

if (requireLogin() && requireAdmin()) {
  initAppShell();

  const form = document.getElementById("semester-form");
  const alertBox = document.getElementById("alert");
  const submit = document.getElementById("submit");
  const cancelEdit = document.getElementById("cancel-edit");
  const formTitle = document.getElementById("form-title");
  const preview = document.getElementById("preview");
  const rows = document.getElementById("semester-rows");
  const table = document.getElementById("semester-table");
  const empty = document.getElementById("empty");

  let semesters = [];
  let editingId = null;

  // ---------------------------------------------------------------- Xem trước số tuần

  function updatePreview() {
    const start = form.startDate.value;
    const end = form.endDate.value;
    if (!start || !end) {
      preview.textContent = "Chọn ngày bắt đầu và kết thúc để xem số tuần.";
      return;
    }
    const days = (Date.parse(end) - Date.parse(start)) / 86_400_000 + 1;
    const weeks = Math.floor(days / 7);
    const problems = [];
    if (dayName(start) !== "thứ Hai") problems.push(`ngày bắt đầu đang là ${dayName(start)}`);
    if (dayName(end) !== "Chủ nhật") problems.push(`ngày kết thúc đang là ${dayName(end)}`);

    preview.textContent = problems.length
      ? `Chưa hợp lệ: ${problems.join(", ")}.`
      : `${weeks} tuần, từ thứ Hai ${formatDate(start)} đến Chủ nhật ${formatDate(end)}.`;
  }

  form.startDate.addEventListener("change", updatePreview);
  form.endDate.addEventListener("change", updatePreview);

  // ---------------------------------------------------------------- Danh sách

  function cell(text, className) {
    const td = document.createElement("td");
    td.textContent = text;
    if (className) td.className = className;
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
    table.hidden = semesters.length === 0;
    empty.hidden = semesters.length > 0;

    rows.replaceChildren(
      ...semesters.map((s) => {
        const tr = document.createElement("tr");
        tr.classList.toggle("is-editing", s.id === editingId);

        const status = document.createElement("td");
        if (s.isCurrent) {
          const badge = document.createElement("span");
          badge.className = "badge badge-active";
          badge.textContent = `Đang diễn ra, tuần ${s.currentWeek}`;
          status.append(badge);
        }

        const actions = document.createElement("td");
        const box = document.createElement("div");
        box.className = "row-actions";
        box.append(
          actionButton("Sửa", () => startEdit(s), ""),
          actionButton("Xoá", () => remove(s), "danger"),
        );
        actions.append(box);

        const nameCell = document.createElement("td");
        const code = document.createElement("strong");
        code.textContent = s.name;
        const label = document.createElement("span");
        label.className = "cell-sub";
        label.textContent = s.displayName;
        nameCell.append(code, label);

        tr.append(
          nameCell,
          cell(`${formatDate(s.startDate)} - ${formatDate(s.endDate)}`),
          cell(String(s.weeks), "num"),
          status,
          actions,
        );
        return tr;
      }),
    );
  }

  async function load() {
    try {
      semesters = await api("/api/semesters");
      render();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  // ---------------------------------------------------------------- Thêm / sửa

  function startEdit(semester) {
    editingId = semester.id;
    form.name.value = semester.name;
    form.startDate.value = semester.startDate;
    form.endDate.value = semester.endDate;
    formTitle.textContent = `Sửa học kỳ ${semester.name} (${semester.displayName})`;
    submit.textContent = "Lưu thay đổi";
    cancelEdit.hidden = false;
    clearErrors(form);
    hideAlert(alertBox);
    updatePreview();
    render();
    form.name.focus();
  }

  function resetForm() {
    editingId = null;
    form.reset();
    formTitle.textContent = "Thêm học kỳ";
    submit.textContent = "Thêm học kỳ";
    cancelEdit.hidden = true;
    clearErrors(form);
    updatePreview();
    render();
  }

  cancelEdit.addEventListener("click", resetForm);

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    clearErrors(form);
    hideAlert(alertBox);

    const values = readForm(form);
    const body = { name: values.name, startDate: values.startDate || null, endDate: values.endDate || null };
    const isEdit = editingId !== null;

    setBusy(submit, true, "Đang lưu...");
    try {
      const saved = isEdit
        ? await api(`/api/admin/semesters/${editingId}`, { method: "PUT", body })
        : await api("/api/admin/semesters", { method: "POST", body });
      setBusy(submit, false);
      resetForm();
      showAlert(alertBox, "success",
        `${isEdit ? "Đã lưu" : "Đã thêm"} học kỳ ${saved.name} (${saved.displayName}).`);
      await load();
    } catch (error) {
      setBusy(submit, false);
      handleFormError(form, alertBox, error);
    }
  });

  // ---------------------------------------------------------------- Xoá

  async function remove(semester) {
    if (!window.confirm(`Xoá học kỳ ${semester.name} (${semester.displayName})? Thao tác này không hoàn tác được.`)) return;
    hideAlert(alertBox);
    try {
      const result = await api(`/api/admin/semesters/${semester.id}`, { method: "DELETE" });
      if (editingId === semester.id) resetForm();
      showAlert(alertBox, "success", result.message);
      await load();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  load();
}
