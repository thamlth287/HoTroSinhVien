import { api } from "../api.js";
import { verifyChatAccount, stillSignedIn, guardAccount, historyKey } from "../ruby-account.js";

(async () => {
  const user = await verifyChatAccount();
  if (!user) return;
  guardAccount(user);
  document.getElementById("chat-gate").hidden = true;
  document.querySelector(".chat-workspace").hidden = false;
  const $ = id => document.getElementById(id);

  $("chat-account").textContent =
    user.fullName || user.userId || "Tài khoản hiện tại";

  const home = user.role === "ADMIN"
    ? "/admin/home.html"
    : "/home.html";

  $("chat-home").href = home;
  $("chat-back").href = home;

  const input = $("chat-input");
  const form = $("chat-form");
  const history = $("chat-history");
  const messages = $("chat-messages");
  const workspace = document.querySelector(".chat-workspace");

  const storageKey = historyKey(user);

  let chats = load();
  let current = chats[0] ?? makeChat();
  let busy = false;
  let failed = null;

  function load() {
    if (!storageKey) return [];

    try {
      const stored = JSON.parse(
        localStorage.getItem(storageKey) ?? "[]"
      );

      if (!Array.isArray(stored)) return [];

      return stored
        .filter(c =>
          /^[0-9a-f-]{36}$/i.test(c.id)
          && typeof c.title === "string"
          && Array.isArray(c.messages)
        )
        .slice(0, 20)
        .map(c => ({
          ...c,
          messages: c.messages
            .filter(m =>
              ["user", "assistant"].includes(m.role)
              && typeof m.text === "string"
            )
            .slice(-100)
        }));
    } catch {
      return [];
    }
  }

  function makeChat() {
    const bytes = new Uint8Array(16);
    crypto.getRandomValues(bytes);

    bytes[6] = (bytes[6] & 0x0f) | 0x40;
    bytes[8] = (bytes[8] & 0x3f) | 0x80;

    const hex = Array.from(
      bytes,
      n => n.toString(16).padStart(2, "0")
    ).join("");

    const id = [
      hex.slice(0, 8),
      hex.slice(8, 12),
      hex.slice(12, 16),
      hex.slice(16, 20),
      hex.slice(20)
    ].join("-");

    return {
      id,
      title: "Cuộc trò chuyện mới",
      messages: []
    };
  }

  function save() {
  if (!stillSignedIn(user)) return;
  if (current.messages.length) {
    chats = [
      current,
      ...chats.filter(c => c.id !== current.id)
    ].slice(0, 20);
  }

  if (!storageKey) return;

  try {
    localStorage.setItem(
      storageKey,
      JSON.stringify(
        chats.map(c => ({
          ...c,
          messages: c.messages.slice(-100)
        }))
      )
    );
  } catch {
    showError(
      "Không lưu được lịch sử trên trình duyệt. " +
      "Bạn vẫn có thể tiếp tục trò chuyện."
    );
  }
}

  function showError(text, retry = false) {
    $("chat-error-text").textContent = text;
    $("chat-retry").hidden = !retry;
    $("chat-error").hidden = false;
  }

  function setBusy(value) {
    busy = value;

    $("chat-send").disabled = value;
    $("chat-new").disabled = value;
    $("chat-retry").disabled = value;
    $("chat-pending").hidden = !value;

    messages.setAttribute("aria-busy", String(value));

    for (const button of history.querySelectorAll("button")) {
      button.disabled = value;
    }
  }

  function closeHistory() {
    workspace.classList.remove("history-open");
    $("chat-menu").setAttribute("aria-expanded", "false");
  }

  function renderHistory() {
    history.replaceChildren();

    if (!chats.length) {
      const empty = document.createElement("p");
      empty.className = "chat-empty-history";

      empty.textContent =
        "Các cuộc trò chuyện sẽ xuất hiện ở đây.";

      history.append(empty);
    }

    for (const chat of chats) {
      const row = document.createElement("div");

      row.className =
        `chat-history-item${chat.id === current.id ? " active" : ""}`;

      const open = document.createElement("button");
      open.type = "button";
      open.className = "chat-history-open";
      open.textContent = chat.title;
      open.title = chat.title;
      open.disabled = busy;

      if (chat.id === current.id) {
        open.setAttribute("aria-current", "true");
      }

      open.addEventListener("click", () => {
        if (busy) return;

        current = chat;
        failed = null;
        input.value = "";
        $("chat-error").hidden = true;

        closeHistory();
        render();
        input.focus();
      });

      const remove = document.createElement("button");
      remove.type = "button";
      remove.className = "chat-history-delete";
      remove.textContent = "×";
      remove.disabled = busy;

      remove.setAttribute(
        "aria-label",
        `Xóa cuộc trò chuyện ${chat.title}`
      );

      remove.addEventListener("click", () => {
        if (
          busy ||
          !confirm(
            "Xóa lịch sử cuộc trò chuyện trên trình duyệt này?"
          )
        ) {
          return;
        }

        chats = chats.filter(c => c.id !== chat.id);

        if (current.id === chat.id) {
          current = chats[0] ?? makeChat();
          failed = null;
          $("chat-error").hidden = true;
        }

        save();
        render();
      });

      row.append(open, remove);
      history.append(row);
    }
  }

  function appendMessage(message) {
    const article = document.createElement("article");
    article.className = `chat-message ${message.role}`;

    if (message.role === "assistant") {
      const avatar = document.createElement("span");
      avatar.className = "chat-avatar";
      avatar.textContent = "R";
      avatar.setAttribute("aria-hidden", "true");

      article.append(avatar);
    }

    const content = document.createElement("div");
    content.className = "chat-message-content";

    const label = document.createElement("div");
    label.className = "chat-message-label";

    label.textContent =
      message.role === "user" ? "Bạn" : "Ruby-bot";

    const text = document.createElement("div");
    text.className = "chat-message-text";
    text.textContent = message.text;

    content.append(label, text);
    article.append(content);
    messages.append(article);
  }

  function scrollToEnd() {
    $("chat-scroll").scrollTop =
      $("chat-scroll").scrollHeight;
  }

  function render() {
    renderHistory();
    messages.replaceChildren();

    $("chat-welcome").hidden =
      current.messages.length > 0;

    for (const message of current.messages) {
      appendMessage(message);
    }

    scrollToEnd();
  }

  async function send(text, retry = false) {
    if (busy || !stillSignedIn(user)) return;

    text = text.trim();

    if (!text || text.length > 2000) {
      showError("Nhập câu hỏi từ 1 đến 2.000 ký tự.");
      return;
    }

    $("chat-error").hidden = true;
    failed = null;

    if (!retry) {
      if (!current.messages.length) {
        current.title = text.slice(0, 60);
      }

      current.messages.push({
        role: "user",
        text
      });
    }

    input.value = "";
    input.rows = 2;

    save();
    render();
    setBusy(true);
    scrollToEnd();

    try {
      // Chỉ kiểm tra đăng nhập khi thực sự gửi câu hỏi.
if (!stillSignedIn(user)) return;

const result = await api("/api/chatbot/messages", {
  method: "POST",
  body: {
    conversationId: current.id,
    message: text
  }
});

      if (!stillSignedIn(user)) return;
      const replies = result?.messages?.filter(m =>
        typeof m.text === "string" && m.text.trim()
      );

      if (!replies?.length) {
        throw new Error(
          "Ruby-bot chưa có câu trả lời. " +
          "Bạn có thể diễn đạt câu hỏi cụ thể hơn."
        );
      }

      for (const reply of replies) {
        current.messages.push({
          role: "assistant",
          text: reply.text
        });
      }

      save();
      render();
    } catch (error) {
      failed = text;

      const details = Object
        .values(error.fieldErrors || {})
        .flat()
        .join(" ");

      showError(
        details || error.message || "Không gửi được tin nhắn.",
        true
      );
    } finally {
      setBusy(false);
      input.focus();
      scrollToEnd();
    }
  }

  form.addEventListener("submit", event => {
    event.preventDefault();
    send(input.value);
  });

  input.addEventListener("keydown", event => {
    if (
      event.key === "Enter"
      && !event.shiftKey
      && !event.isComposing
    ) {
      event.preventDefault();
      send(input.value);
    }
  });

  input.addEventListener("input", () => {
    input.rows = Math.min(
      5,
      Math.max(2, input.value.split("\n").length)
    );
  });

  $("chat-retry").addEventListener("click", () => {
    if (failed) send(failed, true);
  });

  $("chat-new").addEventListener("click", () => {
    if (busy) return;

    current = makeChat();
    failed = null;
    input.value = "";
    input.rows = 2;
    $("chat-error").hidden = true;

    closeHistory();
    render();
    input.focus();
  });

  for (
    const button of document.querySelectorAll("[data-question]")
  ) {
    if (button.hasAttribute("data-personal")) button.hidden = user.role !== "STUDENT";
    button.addEventListener("click", () => {
      send(button.dataset.question);
    });
  }

  $("chat-menu").addEventListener("click", () => {
    const open =
      workspace.classList.toggle("history-open");

    $("chat-menu").setAttribute(
      "aria-expanded",
      String(open)
    );

    if (open) $("chat-new").focus();
  });

  document.addEventListener("keydown", event => {
    if (event.key === "Escape") {
      closeHistory();
      $("chat-menu").focus();
    }
  });

  document.addEventListener("pointerdown", event => {
    if (
      !$("chat-sidebar").contains(event.target)
      && !$("chat-menu").contains(event.target)
    ) {
      closeHistory();
    }
  });

  try {
    document.documentElement.dataset.theme =
      localStorage.getItem("htsv.theme") || "light";
  } catch {
    // Giữ giao diện mặc định.
  }

  $("chat-theme").addEventListener("click", () => {
    const theme =
      document.documentElement.dataset.theme === "dark"
        ? "light"
        : "dark";

    document.documentElement.dataset.theme = theme;

    try {
      localStorage.setItem("htsv.theme", theme);
    } catch {
      // Vẫn đổi giao diện trong trang hiện tại.
    }
  });

  render();
  setBusy(false);

})().catch(error => {
  document.getElementById("chat-gate").textContent = error.message || "Không xác minh được phiên đăng nhập. Tải lại trang để thử lại.";
  document.getElementById("chat-account").textContent =
    "Chưa thể mở phiên chat";

  document.getElementById("chat-error-text").textContent =
    error.message ||
    "Không tải được phiên đăng nhập. Vui lòng tải lại trang.";

  document.getElementById("chat-error").hidden = false;
});
