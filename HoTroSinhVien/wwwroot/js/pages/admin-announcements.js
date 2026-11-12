// Quản trị viên gửi, sửa, xoá thông báo chung cho sinh viên.
import { api, requireLogin } from "../api.js";
import { initAppShell, requireAdmin } from "../app-shell.js";
import { clearErrors, handleFormError, hideAlert, readForm, setBusy, showAlert } from "../ui.js";

const PAGE_SIZE = 20;
const CONTENT_MAX = 1000;

if (requireLogin() && requireAdmin()) {
  initAppShell();
  start();
}

// "2026-11-12T22:40:00" -> "22:40 12/11/2026" (giờ VN do máy chủ trả).
function formatDateTime(value) {
  const [date, time] = value.split("T");
  const [y, m, d] = date.split("-");
  return `${time.slice(0, 5)} ${d}/${m}/${y}`;
}

function start() {
  const form = document.getElementById("announce-form");
  const alertBox = document.getElementById("alert");
  const formTitle = document.getElementById("form-title");
  const submit = document.getElementById("submit");
  const cancelEdit = document.getElementById("cancel-edit");
  const audience = document.getElementById("audience");
  const targetField = document.getElementById("target-field");
  const targetLabel = document.getElementById("target-label");
  const target = document.getElementById("targetValue");
  const recipients = document.getElementById("recipients");
  const titleInput = document.getElementById("title");
  const content = document.getElementById("content");
  const count = document.getElementById("content-count");
  const list = document.getElementById("announce-list");
  const empty = document.getElementById("empty");
  const more = document.getElementById("load-more");

  let options = null;      // số sinh viên theo từng đối tượng
  let items = [];
  let page = 1;
  let total = 0;
  let editing = null;

  // Đối tượng nhận

  function fillTargets() {
    const kind = audience.value;
    targetField.hidden = kind === "ALL";
    if (kind === "ALL" || !options) return;
    targetLabel.textContent = kind === "MAJOR" ? "Ngành" : "Khóa";
    const choices = kind === "MAJOR" ? options.majors : options.cohorts;
    target.replaceChildren(...choices.map((c) => new Option(`${c.text}, ${c.studentCount} sinh viên`, c.value)));
    if (choices.length === 0) target.append(new Option("Chưa có sinh viên nào khai báo khóa", ""));
  }

  function updateRecipients() {
    if (editing) {
      recipients.textContent = `Đã gửi tới ${editing.audienceText.toLowerCase()} (${editing.recipientCount} sinh viên). Sửa xong, sinh viên thấy nội dung mới.`;
      return;
    }
    if (!options) {
      recipients.textContent = "";
      return;
    }
    let n = options.allCount;
    if (audience.value !== "ALL") {
      const choices = audience.value === "MAJOR" ? options.majors : options.cohorts;
      n = choices.find((c) => c.value === target.value)?.studentCount ?? 0;
    }
    recipients.textContent = n > 0
      ? `Sẽ gửi tới ${n} sinh viên đã xác thực email.`
      : "Không có sinh viên nào thuộc đối tượng này.";
  }

  async function loadAudiences() {
    try {
      options = await api("/api/admin/announcements/audiences");
      fillTargets();
      updateRecipients();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  audience.addEventListener("change", () => {
    fillTargets();
    updateRecipients();
  });
  target.addEventListener("change", updateRecipients);

  function updateCount() {
    const n = content.value.length;
    count.textContent = `${n}/${CONTENT_MAX}`;
    count.classList.toggle("is-over", n > CONTENT_MAX);
  }
  content.addEventListener("input", updateCount);

  // Danh sách đã gửi

  function renderItem(a) {
    const li = document.createElement("li");
    li.className = `announce-item${editing?.id === a.id ? " is-editing" : ""}`;

    const info = document.createElement("div");
    const title = document.createElement("p");
    title.className = "announce-title";
    title.textContent = a.title;
    const text = document.createElement("p");
    text.className = "announce-content";
    text.textContent = a.content;
    const meta = document.createElement("p");
    meta.className = "announce-meta";
    meta.textContent = `${a.audienceText}, ${a.readCount}/${a.recipientCount} đã đọc. Gửi lúc ${formatDateTime(a.createdAt)} bởi ${a.createdByName}`
      + (a.updatedAt ? `, sửa lúc ${formatDateTime(a.updatedAt)}.` : ".");
    info.append(title, text, meta);

    const actions = document.createElement("div");
    actions.className = "actions";
    const edit = document.createElement("button");
    edit.type = "button";
    edit.className = "button button-link";
    edit.textContent = "Sửa";
    edit.setAttribute("aria-label", `Sửa ${a.title}`);
    edit.addEventListener("click", () => startEdit(a));
    const remove = document.createElement("button");
    remove.type = "button";
    remove.className = "button button-link danger";
    remove.textContent = "Xoá";
    remove.setAttribute("aria-label", `Xoá ${a.title}`);
    remove.addEventListener("click", () => removeItem(a));
    actions.append(edit, remove);

    li.append(info, actions);
    return li;
  }

  function render() {
    list.replaceChildren(...items.map(renderItem));
    empty.hidden = items.length > 0;
    more.hidden = items.length >= total;
  }

  async function loadList(reset) {
    if (reset) page = 1;
    try {
      const data = await api(`/api/admin/announcements?page=${page}&pageSize=${PAGE_SIZE}`);
      items = reset ? data.items : items.concat(data.items);
      total = data.totalCount;
      render();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  more.addEventListener("click", () => {
    page += 1;
    loadList(false);
  });

  // Gửi, sửa, xoá

  function startEdit(a) {
    editing = a;
    clearErrors(form);
    hideAlert(alertBox);
    formTitle.textContent = "Sửa thông báo";
    submit.textContent = "Lưu thay đổi";
    cancelEdit.hidden = false;
    audience.disabled = true;
    targetField.hidden = true;
    titleInput.value = a.title;
    content.value = a.content;
    updateCount();
    updateRecipients();
    render();
    form.scrollIntoView({ behavior: "smooth", block: "start" });
    titleInput.focus({ preventScroll: true });
  }

  function stopEdit() {
    editing = null;
    form.reset();
    clearErrors(form);
    formTitle.textContent = "Gửi thông báo mới";
    submit.textContent = "Gửi thông báo";
    cancelEdit.hidden = true;
    audience.disabled = false;
    fillTargets();
    updateCount();
    updateRecipients();
    render();
  }

  cancelEdit.addEventListener("click", stopEdit);

  async function removeItem(a) {
    if (!window.confirm(`Xoá "${a.title}"? Sinh viên sẽ không còn thấy thông báo này.`)) return;
    hideAlert(alertBox);
    try {
      const data = await api(`/api/admin/announcements/${a.id}`, { method: "DELETE" });
      if (editing?.id === a.id) stopEdit();
      await loadList(true);
      showAlert(alertBox, "success", data.message);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearErrors(form);
    hideAlert(alertBox);
    const values = readForm(form);
    setBusy(submit, true, editing ? "Đang lưu…" : "Đang gửi…");
    try {
      if (editing) {
        await api(`/api/admin/announcements/${editing.id}`, {
          method: "PUT", body: { title: values.title, content: values.content },
        });
        stopEdit();
        await loadList(true);
        showAlert(alertBox, "success", "Đã lưu. Sinh viên thấy nội dung mới.");
      } else {
        const body = { audience: values.audience, title: values.title, content: values.content };
        if (values.audience !== "ALL") body.targetValue = values.targetValue;
        const created = await api("/api/admin/announcements", { method: "POST", body });
        stopEdit();
        await loadList(true);
        showAlert(alertBox, "success", `Đã gửi tới ${created.recipientCount} sinh viên.`);
      }
    } catch (error) {
      handleFormError(form, alertBox, error);
    } finally {
      setBusy(submit, false);
      submit.textContent = editing ? "Lưu thay đổi" : "Gửi thông báo";
    }
  });

  updateCount();
  loadAudiences();
  loadList(true);
}
