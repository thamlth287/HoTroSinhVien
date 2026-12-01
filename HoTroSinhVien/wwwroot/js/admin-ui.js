// Thành phần DOM dùng chung riêng cho Admin. Không phụ thuộc API hoặc backend.
function buildElement(tag, props, children, attributesOnly = false) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(props)) {
    if (value === null || value === undefined || value === false) continue;
    if (key === "class") node.className = value;
    else if (key === "text") node.textContent = value;
    else if (!attributesOnly && key in node && key !== "list") node[key] = value;
    else node.setAttribute(key, value === true ? "" : value);
  }
  node.append(...children.filter(c => c !== null && c !== undefined));
  return node;
}
export function element(tag, props = {}, ...children) {
  return buildElement(tag, props, children);
}
// Giữ cách đặt thuộc tính gốc của trang chương trình đào tạo.
export function attributeElement(tag, props = {}, ...children) {
  return buildElement(tag, props, children, true);
}
// Tương thích với chữ ký el(tag, className, text) của trang người dùng.
export function textElement(tag, className, text) {
  return element(tag, { class: className, text });
}
export function cell(text, className) {
  const td = document.createElement("td");
  td.textContent = text;
  if (className) td.className = className;
  return td;
}
export function actionButton(text, onClick, extra = "", label = text) {
  const button = element("button", {
    type: "button", class: `button button-link ${extra}`.trim(), text,
    "aria-label": label
  });
  button.addEventListener("click", onClick);
  return button;
}

// Hộp xác nhận dùng chung. Không tự thực hiện thao tác; chỉ trả true khi xác nhận.
let activeDialog = null;
export function confirmAdmin(message) {
  if (activeDialog) return Promise.resolve(false);
  const dialog = document.createElement("dialog");
  if (typeof dialog.showModal !== "function") return Promise.resolve(window.confirm(message));
  const previousFocus = document.activeElement;
  dialog.className = "admin-confirm";
  dialog.setAttribute("aria-labelledby", "admin-confirm-title");
  dialog.setAttribute("aria-describedby", "admin-confirm-message");
  const title = element("h2", { id: "admin-confirm-title", text: "Xác nhận thao tác" });
  const content = element("p", { id: "admin-confirm-message", text: message });
  const cancel = element("button", { type: "button", class: "button button-secondary", text: "Huỷ" });
  const confirm = element("button", { type: "button", class: "button button-primary", text: "Xác nhận" });
  const actions = element("div", { class: "actions admin-confirm-actions" }, cancel, confirm);
  dialog.append(title, content, actions);
  return new Promise(resolve => {
    let accepted = false;
    const finish = () => {
      dialog.remove();
      activeDialog = null;
      if (previousFocus?.isConnected) previousFocus.focus({ preventScroll: true });
      resolve(accepted);
    };
    cancel.addEventListener("click", () => dialog.close());
    confirm.addEventListener("click", () => { accepted = true; dialog.close(); });
    dialog.addEventListener("cancel", event => { event.preventDefault(); dialog.close(); });
    dialog.addEventListener("close", finish, { once: true });
    activeDialog = dialog;
    document.body.append(dialog);
    try {
      dialog.showModal();
      cancel.focus();
    } catch {
      dialog.remove();
      activeDialog = null;
      resolve(window.confirm(message));
    }
  });
}
