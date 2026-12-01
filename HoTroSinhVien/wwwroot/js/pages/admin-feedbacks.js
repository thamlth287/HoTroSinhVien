// Quản trị viên xem, lọc, xử lý và trả lời góp ý của sinh viên.
import { api, requireLogin } from "../api.js";
import { requireAdmin } from "../app-shell.js";
import { initAdminShell, scrollToAdminPanel } from "../admin-shell.js";
import { feedbackInfo, formatDateTime } from "../feedback-format.js";
import { clearErrors, handleFormError, hideAlert, setBusy, showAlert } from "../ui.js";
import { actionButton } from "../admin-ui.js";

const PAGE_SIZE = 20;
const STATUS_TABS = [
  ["", "Tất cả"],
  ["NEW", "Mới gửi"],
  ["IN_PROGRESS", "Đang xử lý"],
  ["RESOLVED", "Đã xử lý"],
  ["REJECTED", "Không xử lý"],
];

if (requireLogin() && requireAdmin()) {
  initAdminShell();
  start();
}

function start() {
  const alertBox = document.getElementById("alert");
  const tabs = document.getElementById("status-tabs");
  const filterForm = document.getElementById("filter-form");
  const q = document.getElementById("q");
  const category = document.getElementById("category");
  const list = document.getElementById("feedback-list");
  const empty = document.getElementById("empty");
  const more = document.getElementById("load-more");

  let status = "NEW";     // mở trang: xem góp ý mới trước
  let items = [];
  let counts = {};
  let page = 1;
  let total = 0;
  let handling = null;    // id góp ý đang mở khung xử lý

  // Nút lọc trạng thái

  function renderTabs() {
    tabs.replaceChildren(...STATUS_TABS.map(([value, text]) => {
      const button = document.createElement("button");
      button.type = "button";
      button.className = "plan-tab";
      button.setAttribute("aria-pressed", String(value === status));
      const name = document.createElement("span");
      name.className = "plan-tab-name";
      name.textContent = text;
      const count = document.createElement("span");
      count.className = "plan-tab-count";
      const n = value ? counts[value] ?? 0 : Object.values(counts).reduce((a, b) => a + b, 0);
      count.textContent = `${n} góp ý`;
      button.append(name, count);
      button.addEventListener("click", () => {
        status = value;
        load(true);
      });
      return button;
    }));
  }

  // Khung xử lý của một góp ý

  function handleForm(f) {
    const form = document.createElement("form");
    form.className = "form form-grid fb-handle";
    form.noValidate = true;

    const statusField = document.createElement("div");
    statusField.className = "field";
    const statusLabel = document.createElement("label");
    statusLabel.htmlFor = `fb-status-${f.id}`;
    statusLabel.textContent = "Trạng thái";
    const select = document.createElement("select");
    select.id = `fb-status-${f.id}`;
    select.name = "status";
    for (const [value, text] of STATUS_TABS.slice(2)) select.append(new Option(text, value));
    select.value = f.status === "NEW" ? "IN_PROGRESS" : f.status;
    const statusError = document.createElement("p");
    statusError.className = "field-error";
    statusError.id = `${select.id}-error`;
    statusField.append(statusLabel, select, statusError);

    const replyField = document.createElement("div");
    replyField.className = "field field-wide";
    const replyLabel = document.createElement("label");
    replyLabel.htmlFor = `fb-reply-${f.id}`;
    replyLabel.textContent = "Trả lời sinh viên";
    const reply = document.createElement("textarea");
    reply.id = `fb-reply-${f.id}`;
    reply.name = "reply";
    reply.rows = 3;
    reply.maxLength = 1000;
    reply.value = f.adminReply ?? "";
    const hint = document.createElement("p");
    hint.className = "hint";
    hint.textContent = "Bắt buộc khi chọn Đã xử lý hoặc Không xử lý. Sinh viên nhận thông báo kèm câu trả lời.";
    const replyError = document.createElement("p");
    replyError.className = "field-error";
    replyError.id = `${reply.id}-error`;
    reply.setAttribute("aria-describedby", `${replyError.id}`);
    replyField.append(replyLabel, reply, hint, replyError);

    const actions = document.createElement("div");
    actions.className = "actions field-wide";
    const save = document.createElement("button");
    save.type = "submit";
    save.className = "button button-primary";
    save.textContent = "Lưu";
    const cancel = document.createElement("button");
    cancel.type = "button";
    cancel.className = "button button-secondary";
    cancel.textContent = "Huỷ";
    cancel.addEventListener("click", () => {
      handling = null;
      render();
    });
    actions.append(save, cancel);

    form.append(statusField, replyField, actions);
    form.addEventListener("submit", async (e) => {
      e.preventDefault();
      clearErrors(form);
      hideAlert(alertBox);
      if ((select.value === "RESOLVED" || select.value === "REJECTED") && !reply.value.trim()) {
        reply.setAttribute("aria-invalid", "true");
        replyError.textContent = "Nhập câu trả lời để sinh viên biết kết quả.";
        reply.focus();
        return;
      }
      setBusy(save, true, "Đang lưu…");
      try {
        await api(`/api/admin/feedbacks/${f.id}`, {
          method: "PUT", body: { status: select.value, reply: reply.value.trim() || null },
        });
        handling = null;
        await load(true);
        showAlert(alertBox, "success", `Đã lưu góp ý "${f.title}". Sinh viên đã nhận thông báo.`);
      } catch (error) {
        handleFormError(form, alertBox, error);
        setBusy(save, false);
      }
    });
    return form;
  }

  // Danh sách

  function renderItem(f) {
    const li = document.createElement("li");
    li.className = `announce-item${handling === f.id ? " is-editing" : ""}`;
    const meta = `${f.studentId}, ${f.studentName}. Gửi lúc ${formatDateTime(f.createdAt)}`
      + (f.handledByName ? `. Xử lý: ${f.handledByName}` : "");
    li.append(feedbackInfo(f, meta));

    if (handling === f.id) {
      li.append(handleForm(f));
    } else {
      const actions = document.createElement("div");
      actions.className = "actions";
      const label = f.status === "NEW" ? "Xử lý" : "Cập nhật";
      const open = actionButton(label, () => {
        handling = f.id;
        render();
        const field = document.getElementById(`fb-status-${f.id}`);
        if (field) scrollToAdminPanel(field.closest(".fb-handle"), field);
      }, "", `${label} góp ý ${f.title}`);
      actions.append(open);
      li.append(actions);
    }
    return li;
  }

  function render() {
    renderTabs();
    list.replaceChildren(...items.map(renderItem));
    empty.hidden = items.length > 0;
    more.hidden = items.length >= total;
  }

  async function load(reset) {
    if (reset) page = 1;
    const params = new URLSearchParams({ page, pageSize: PAGE_SIZE });
    if (status) params.set("status", status);
    if (category.value) params.set("category", category.value);
    if (q.value.trim()) params.set("q", q.value.trim());
    try {
      const data = await api(`/api/admin/feedbacks?${params}`);
      items = reset ? data.items : items.concat(data.items);
      total = data.totalCount;
      counts = data.statusCounts;
      render();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  // Gõ tìm kiếm: chờ người dùng ngừng gõ 300 ms mới gọi API
  let timer = null;
  q.addEventListener("input", () => {
    clearTimeout(timer);
    timer = setTimeout(() => load(true), 300);
  });
  category.addEventListener("change", () => load(true));
  filterForm.addEventListener("submit", (e) => {
    e.preventDefault();
    load(true);
  });
  more.addEventListener("click", () => {
    page += 1;
    load(false);
  });

  load(true);
}
