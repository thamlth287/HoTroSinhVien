import { verifyChatAccount, stillSignedIn, guardAccount, historyKey as accountHistoryKey } from "./ruby-account.js";
import { api, session } from "./api.js";

export function mountRubyChat(launcher, initialUser) {
  let toggle;
  let verifying = false;
  async function open(restore = false) {
    if (verifying) return;
    if (toggle && stillSignedIn(initialUser)) { if (!restore) toggle(); return; }
    verifying = true;
    try {
      const user = await verifyChatAccount();
      if (!user) return;
      guardAccount(user);
      toggle = buildDock(launcher, user);
      if (!restore && launcher.getAttribute("aria-expanded") !== "true") toggle();
    } catch (error) { window.alert(error.message || "Không xác minh được phiên đăng nhập."); }
    finally { verifying = false; }
  }
  try {
    if (initialUser?.userId && JSON.parse(sessionStorage.getItem("ruby.dock.v2:" + initialUser.userId))?.open) void open(true);
  } catch {}
  return () => open();
}

function buildDock(launcher, user) {
  const key = "ruby.dock.v2:" + user.userId;
  let state;
  try { state = JSON.parse(sessionStorage.getItem(key)); } catch {}
  const historyKey = accountHistoryKey(user);
  function historyList() {
    try { const list = JSON.parse(localStorage.getItem(historyKey)); return Array.isArray(list) ? list : []; }
    catch { return []; }
  }
  if (!state) {
    const last = historyList()[0];
    state = { id: last?.id || crypto.randomUUID(), messages: last?.messages || [], draft: "", open: false };
  }
  function saveConversation() {
    const entry = {id:state.id, title:state.messages.find(m => m.role === "user")?.text.slice(0,60) || "Ruby-bot",
      messages:state.messages.slice(-100)};
    try { localStorage.setItem(historyKey, JSON.stringify([entry, ...historyList().filter(c => c.id !== state.id)].slice(0,20))); } catch {}
  }
  const save = () => { try { sessionStorage.setItem(key, JSON.stringify(state)); } catch {} };
  const css = document.createElement("link");
  css.rel = "stylesheet";
  css.href = "/css/ruby-workspace.css?v=2";
  document.head.append(css);
  const panel = document.createElement("section");
  panel.id = "ruby-dock";
  panel.setAttribute("aria-label", "Trò chuyện với Ruby-bot");
  panel.innerHTML = `<header><strong>Ruby-bot</strong><div>
    <button type="button" data-zoom></button>
    <button type="button" data-hide title="Ẩn chat" aria-label="Ẩn chat">−</button></div></header>
    <div class="ruby-log" role="log" aria-label="Hội thoại"></div>
    <div class="ruby-status" role="status"></div>
    <form><textarea rows="2" maxlength="2000" aria-label="Tin nhắn" placeholder="Nhắn tin cho Ruby-bot…"></textarea>
    <button type="submit" aria-label="Gửi tin nhắn" title="Gửi tin nhắn">↑</button></form>
    <span class="ruby-grip" title="Kéo để đổi kích thước" aria-hidden="true">◤</span>`;
  document.body.append(panel);
  const find = sel => panel.querySelector(sel);
  const input = find("textarea"), log = find(".ruby-log"), zoom = find("[data-zoom]");
  const status = find(".ruby-status"), grip = find(".ruby-grip");
  input.value = state.draft;
  launcher.setAttribute("aria-controls", panel.id);
  function size() {
    const maxW = Math.max(1, innerWidth - 24), maxH = Math.max(1, innerHeight - 24);
    const clamp = (n,min,max) => Math.min(max,Math.max(min,n));
    panel.style.width = clamp(state.large ? 780 : state.w || 380, 260,maxW) + "px";
    const bottom = state.large ? 12 : Math.min(80,Math.max(12,innerHeight-280));
    panel.style.bottom = bottom + "px";
    panel.style.height = clamp(state.large ? 780 : state.h || 480, 220, innerHeight-bottom-12) + "px";
    zoom.textContent = state.large ? "⤡" : "⤢";
    zoom.title = state.large ? "Thu nhỏ" : "Phóng to";
    zoom.setAttribute("aria-label", zoom.title);
  }
  let drag;
  grip.onpointerdown = e => {
    if (e.button !== 0) return;
    const r = panel.getBoundingClientRect();
    drag = {x:e.clientX,y:e.clientY,w:r.width,h:r.height};
    grip.setPointerCapture(e.pointerId);
    e.preventDefault();
  };
  grip.onpointermove = e => {
    if (!drag) return;
    state.large = false;
    state.w = drag.w + drag.x - e.clientX;
    state.h = drag.h + drag.y - e.clientY;
    size();
  };
  grip.onlostpointercapture = () => { drag = null; save(); };
  zoom.onclick = () => { state.large = !state.large; size(); save(); };
  window.addEventListener("resize", size);
  function visible(open) {
    panel.hidden = !open;
    state.open = open;
    launcher.setAttribute("aria-expanded", String(open));
    size(); save();
  }
  const toggle = () => {
    visible(!state.open);
    if (state.open) { input.focus(); log.scrollTop = log.scrollHeight; }
    else launcher.focus();
  };
  find("[data-hide]").onclick = toggle;
  panel.addEventListener("keydown", e => { if(e.key === "Escape") toggle(); });
  function paint() {
    log.replaceChildren();
    for (const m of state.messages) {
      const p = document.createElement("p");
      p.className = m.role;
      p.textContent = m.text;
      log.append(p);
    }
    log.scrollTop = log.scrollHeight;
    status.textContent = state.pending ? "Ruby-bot đang trả lời…" : state.error || "";
    find("[type=submit]").disabled = Boolean(state.pending);
  }
  function finish(result) {
    if (!stillSignedIn(user)) return;
    state.pending = null;
    state.error = result.error || "";
    for (const text of result.messages || []) state.messages.push({role:"assistant",text});
    state.messages = state.messages.slice(-100);
    saveConversation(); save(); paint();
  }
  let polling = false;
  async function poll() {
    if (polling || !state.pending) return;
    polling = true;
    try {
      const cache = await caches.open("ruby-replies-v1");
      const path = "/ruby-replies/" + state.pending.id;
      const response = await cache.match(path);
      if (response) {
        finish(await response.json());
        await cache.delete(path);
      } else if (Date.now() - state.pending.time > 180000) {
        finish({error:"Chờ phản hồi quá lâu. Bạn có thể gửi lại câu hỏi."});
      }
    } catch { finish({error:"Không đọc được phản hồi đã lưu."}); }
    finally { polling = false; }
    if (state.pending) setTimeout(poll, 450);
  }
  let readyWorker;
  if ("serviceWorker" in navigator) {
    readyWorker = navigator.serviceWorker.register("/js/ruby-reply-worker.js").then(reg => {
      if (reg.active) return reg.active;
      const worker = reg.installing || reg.waiting;
      if (!worker) return null;
      return new Promise(resolve => worker.addEventListener("statechange", () => {
        if (worker.state === "activated") resolve(worker);
        if (worker.state === "redundant") resolve(null);
      }));
    }).catch(() => null);
  }
  input.oninput = () => {state.draft = input.value; save();};
  const form = find("form");
  form.onsubmit = async e => {
    e.preventDefault();
    const text = input.value.trim();
    if (!stillSignedIn(user)) { await verifyChatAccount(); return; }
    if (!text || state.pending) return;
    const id = crypto.randomUUID();
    state.pending = {id,time:Date.now()};
    state.messages.push({role:"user",text});
    state.draft = input.value = "";
    saveConversation(); save(); paint();
    const body = {conversationId:state.id,message:text};
    try {
      const worker = await readyWorker;
      if (worker && session.accessToken) {
        worker.postMessage({id,token:session.accessToken,body});
        poll();
      } else {
        const result = await api("/api/chatbot/messages",{method:"POST",body});
        const messages = result.messages?.map(m=>m.text).filter(Boolean);
        finish(messages?.length ? {messages} : {error:"Ruby-bot chưa có câu trả lời."});
      }
    } catch (error) { finish({error:error.message}); }
  };
  input.onkeydown = e => {
    if(e.key==="Enter" && !e.shiftKey && !e.isComposing) {e.preventDefault();form.requestSubmit();}
  };
  visible(Boolean(state.open)); paint();
  if (state.pending) poll();
  return toggle;
}
