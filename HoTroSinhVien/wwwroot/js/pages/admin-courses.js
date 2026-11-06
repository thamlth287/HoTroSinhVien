import { api, requireLogin } from "../api.js";
import { initAppShell, requireAdmin } from "../app-shell.js";
import { clearErrors, handleFormError, hideAlert, setBusy, showAlert, showFieldErrors } from "../ui.js";

const PAGE_SIZE = 20;

if (requireLogin() && requireAdmin()) {
  initAppShell();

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
    const { items, totalCount, totalPages } = result;
    const filtered = searchInput.value.trim() !== "" || gpaFilter.value !== "";

    table.hidden = items.length === 0;
    summary.textContent = totalCount === 0
      ? (filtered ? "Không có môn nào khớp bộ lọc." : "Chưa có môn học nào. Thêm môn đầu tiên ở khung trên.")
      : `${totalCount} môn${filtered ? " khớp bộ lọc" : ""}.`;

    rows.replaceChildren(
      ...items.map((c) => {
        const tr = document.createElement("tr");
        tr.classList.toggle("is-editing", c.id === editingId);

        const code = document.createElement("td");
        const strong = document.createElement("strong");
        strong.textContent = c.code;
        code.append(strong);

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

  async function load() {
    const params = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE) });
    const search = searchInput.value.trim();
    if (search) params.set("search", search);
    if (gpaFilter.value) params.set("countsTowardGpa", gpaFilter.value);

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
  filterForm.addEventListener("submit", (event) => {
    event.preventDefault();
    clearTimeout(searchTimer);
    page = 1;
    load();
  });
  prev.addEventListener("click", () => { page -= 1; load(); });
  next.addEventListener("click", () => { page += 1; load(); });

  // ---------------------------------------------------------------- Thêm / sửa

  function startEdit(course) {
    editingId = course.id;
    codeInput.value = course.code;
    nameInput.value = course.name;
    creditsInput.value = course.credits ?? "";
    gpaInput.checked = course.countsTowardGpa;
    formTitle.textContent = `Sửa môn ${course.code}`;
    submit.textContent = "Lưu thay đổi";
    cancelEdit.hidden = false;
    clearErrors(form);
    hideAlert(alertBox);
    render();
    form.scrollIntoView({ behavior: "smooth", block: "start" });
    nameInput.focus({ preventScroll: true });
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
    // bằng thông báo tiếng Anh -> chặn ngay tại đây cho dễ hiểu.
    const creditsText = creditsInput.value.trim();
    if (creditsInput.validity.badInput || (creditsText !== "" && !Number.isInteger(Number(creditsText)))) {
      showFieldErrors(form, { credits: ["Số tín chỉ phải là số nguyên từ 1 đến 15."] });
      return;
    }
    const body = {
      code: codeInput.value.trim(),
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
      showAlert(alertBox, "success", `${isEdit ? "Đã lưu" : "Đã thêm"} môn ${saved.code} - ${saved.name}.`);
      await load();
    } catch (error) {
      setBusy(submit, false);
      handleFormError(form, alertBox, error);
    }
  });

  // ---------------------------------------------------------------- Xoá

  async function remove(course) {
    if (!window.confirm(`Xoá môn ${course.code} - ${course.name}? Thao tác này không hoàn tác được.`)) return;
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

  load();
}
