// Sinh viên gửi góp ý, xem trạng thái và câu trả lời.
import { api, requireLogin, session } from "../api.js";
import { initAppShell } from "../app-shell.js";
import { feedbackInfo, formatDateTime } from "../feedback-format.js";
import { clearErrors, handleFormError, hideAlert, readForm, setBusy, showAlert } from "../ui.js";

const PAGE_SIZE = 20;
const CONTENT_MAX = 2000;

if (requireLogin()) {
  if (session.user?.role !== "STUDENT") {
    window.location.replace("/home.html");
  } else {
    initAppShell();
    start();
  }
}

function start() {
  const form = document.getElementById("feedback-form");
  const alertBox = document.getElementById("alert");
  const submit = document.getElementById("submit");
  const content = document.getElementById("content");
  const count = document.getElementById("content-count");
  const list = document.getElementById("feedback-list");
  const empty = document.getElementById("empty");
  const more = document.getElementById("load-more");
  let items = [];
  let page = 1;
  let total = 0;

  function updateCount() {
    count.textContent = `${content.value.length}/${CONTENT_MAX}`;
  }
  content.addEventListener("input", updateCount);

  function renderItem(f) {
    const li = document.createElement("li");
    li.className = "announce-item";
    li.append(feedbackInfo(f, `Gửi lúc ${formatDateTime(f.createdAt)}`));

    // Chỉ rút lại được khi quản trị viên chưa xem
    if (f.status === "NEW") {
      const actions = document.createElement("div");
      actions.className = "actions";
      const remove = document.createElement("button");
      remove.type = "button";
      remove.className = "button button-link danger";
      remove.textContent = "Rút lại";
      remove.setAttribute("aria-label", `Rút lại góp ý ${f.title}`);
      remove.addEventListener("click", () => withdraw(f));
      actions.append(remove);
      li.append(actions);
    }
    return li;
  }

  function render() {
    list.replaceChildren(...items.map(renderItem));
    empty.hidden = items.length > 0;
    more.hidden = items.length >= total;
  }

  async function load(reset) {
    if (reset) page = 1;
    try {
      const data = await api(`/api/feedbacks?page=${page}&pageSize=${PAGE_SIZE}`);
      items = reset ? data.items : items.concat(data.items);
      total = data.totalCount;
      render();
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  async function withdraw(f) {
    if (!window.confirm(`Rút lại góp ý "${f.title}"?`)) return;
    hideAlert(alertBox);
    try {
      const data = await api(`/api/feedbacks/${f.id}`, { method: "DELETE" });
      await load(true);
      showAlert(alertBox, "success", data.message);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
      await load(true);   // có thể quản trị viên vừa xem: tải lại để thấy trạng thái mới
    }
  }

  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearErrors(form);
    hideAlert(alertBox);
    setBusy(submit, true, "Đang gửi…");
    try {
      await api("/api/feedbacks", { method: "POST", body: readForm(form) });
      form.reset();
      updateCount();
      await load(true);
      showAlert(alertBox, "success", "Đã gửi góp ý. Khi quản trị viên trả lời, bạn sẽ nhận được thông báo.");
    } catch (error) {
      handleFormError(form, alertBox, error);
    } finally {
      setBusy(submit, false);
    }
  });

  more.addEventListener("click", () => {
    page += 1;
    load(false);
  });

  updateCount();
  load(true);
}
