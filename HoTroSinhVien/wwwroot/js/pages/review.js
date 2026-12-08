import { api, requireLogin, session } from "../api.js";
import { initAppShell } from "../app-shell.js";
let scrollToAdminPanel;

const $ = (id) => document.getElementById(id);
const endpoint = "/api/review";
const role = document.querySelector("main.review").dataset.role;
const isAdmin = role === "ADMIN";
const resumeKey = `review.attempt.${session.user?.userId ?? ""}`;
let attempt;
let deadline;
let timer;
let saving = Promise.resolve();
let finishing = false;
let starting = false;
const unsaved = new Set();
const courses = [];
let editingId = null;
let loadingSet = false;

function element(tag, text, className) {
  const node = document.createElement(tag);
  node.textContent = text;
  if (className) node.className = className;
  return node;
}

function button(text, action, secondary = false) {
  const node = element("button", text, secondary ? "button button-secondary" : "button button-primary");
  node.type = "button";
  node.addEventListener("click", () => run(action));
  return node;
}

async function run(action) {
  const alert = $("review-alert");
  alert.textContent = "";
  try {
    await action();
  } catch (error) {
    const fieldError = Object.values(error.fieldErrors ?? {}).flat()[0];
    alert.textContent = fieldError || error.message;
  }
}

async function loadCourses() {
  for (let page = 1; ; page++) {
    const result = await api(`/api/courses?page=${page}&pageSize=100`);
    courses.push(...result.items);
    if (result.items.length < 100) break;
  }
  refreshCourseOptions("course", "course-search", "Chọn môn học");
  refreshCourseOptions("filter", "filter-search", "Tất cả môn");
}

function searchKey(value) {
  return value.toLowerCase().normalize("NFD").replace(/\p{M}/gu, "").replaceAll("đ", "d");
}

function refreshCourseOptions(selectId, searchId, placeholder) {
  const select = $(selectId);
  const selected = select.value;
  const terms = searchKey($(searchId).value).trim().split(/\s+/).filter(Boolean);
  select.replaceChildren(new Option(placeholder, ""));
  for (const course of courses) {
    const label = course.code ? `${course.name} (${course.code})` : course.name;
    if (String(course.id) === selected || terms.every(term => searchKey(label).includes(term))) {
      select.add(new Option(label, course.id));
    }
  }
  select.value = selected;
}

function selectCourse(courseId) {
  $("course-search").value = "";
  refreshCourseOptions("course", "course-search", "Chọn môn học");
  $("course").value = courseId == null ? "" : String(courseId);
}

function resetEditor() {
  editingId = null;
  $("create").reset();
  selectCourse(null);
  if (isAdmin) {
    $("review-form-title").textContent = "Tạo bộ đề dùng chung";
    $("review-save").textContent = "Đăng bộ đề";
    $("review-cancel").hidden = true;
  }
}

async function openSet(id) {
  if (loadingSet || $("review-save").disabled || $("import").disabled) return;
  if (($("template").value.trim() || $("title").value.trim()) &&
      !confirm("Mở đề này và bỏ nội dung đang nhập?")) return;

  loadingSet = true;
  $("review-save").disabled = true;
  try {
    const set = await api(`${endpoint}/sets/${id}`);
    resetEditor();
    editingId = set.id;
    $("review-form-title").textContent = "Xem và chỉnh sửa bộ đề";
    $("review-save").textContent = "Lưu chỉnh sửa";
    $("review-cancel").hidden = false;
    $("title").value = set.title;
    selectCourse(set.courseId);
    $("template").value = set.template;
    scrollToAdminPanel($("create").closest(".panel"), $("title"));
  } finally {
    loadingSet = false;
    $("review-save").disabled = false;
  }
}

async function loadSets() {
  const course = $("filter").value;
  const sets = await api(`${endpoint}/sets${course ? `?courseId=${course}` : ""}`);
  if (course !== $("filter").value) return;
  const container = $("sets");
  container.replaceChildren();
  const groups = isAdmin ? [["Đề đã đăng", sets]] : [
    ["Bộ đề có sẵn", sets.filter(set => !set.isPrivate)],
    ["Đề riêng của tôi", sets.filter(set => set.isPrivate)]
  ];
  for (const [heading, items] of groups) {
    container.append(element("h3", heading));
    if (items.length === 0) container.append(element("p", "Chưa có đề cho lựa chọn hiện tại."));
    for (const set of items) {
      const row = element("article", "", "review-set");
      row.append(element("strong", set.title), element("p", `${set.courseName} · ${set.questionCount} câu`));
      const actions = element("div", "", "review-actions");
      if (!isAdmin) {
        actions.append(button("Ôn từng câu", () => start(set.id, false)),
          button("Thi thử", () => start(set.id, true), true));
      }
      if (isAdmin) actions.append(button("Xem / sửa", () => openSet(set.id)));
      if (isAdmin || set.isPrivate) {
        actions.append(button("Xóa đề", async () => {
          if (loadingSet || (isAdmin && $("review-save").disabled)) return;
          if (!confirm(`Xóa đề “${set.title}”?`)) return;
          await api(`${endpoint}/sets/${set.id}`, { method: "DELETE" });
          if (editingId === set.id) resetEditor();
          await loadSets();
        }, true));
      }
      row.append(actions);
      container.append(row);
    }
  }
}

async function start(id, isExam) {
  if (starting) return;
  if (isExam && !$("minutes").reportValidity()) return;
  starting = true;
  try {
    unsaved.clear();
    const data = await api(`${endpoint}/sets/${id}/attempts`, {
      method: "POST",
      body: { isExam, shuffle: $("shuffle").checked, minutes: isExam ? Number($("minutes").value) : 30 }
    });
    sessionStorage.setItem(resumeKey, data.id);
    showAttempt(data);
  } finally {
    starting = false;
  }
}

function showAttempt(data) {
  $("review-effects").replaceChildren();
  $("feedback").removeAttribute("data-result");
  $("review-progress").textContent = !data.finished && !data.isExam ? `Câu ${data.questions[0].index + 1} / ${data.total}` : "";
  attempt = data;
  clearInterval(timer);
  $("catalog").hidden = true;
  $("attempt-panel").hidden = false;
  $("attempt-title").textContent = data.finished ? "Kết quả" : data.isExam ? "Thi thử" : "Ôn từng câu";
  $("questions").replaceChildren();
  $("feedback").textContent = data.finished ? `Đúng ${data.score}/${data.total} câu.`
    : data.canAdvance ? "Đúng! Bạn có thể chuyển câu." : "";
  $("timer").textContent = "";
  $("finish").hidden = data.finished || !data.isExam;
  $("next").hidden = data.finished || data.isExam || !data.canAdvance;
  $("next").textContent = data.questions[0]?.index === data.total - 1 ? "Hoàn thành" : "Câu tiếp theo";
  if (data.finished) {
    sessionStorage.removeItem(resumeKey);
    return;
  }

  $("questions").append(...data.questions.map(question => renderQuestion(question, data)));
  if (!data.isExam) {
    const hint = data.questions[0].options.length ? "1–4 chọn A–D · " : "";
    $("review-progress").textContent += "  ·  " + hint + "Enter kiểm tra / chuyển câu";
    (data.canAdvance ? $("next") : $("questions").querySelector("input"))?.focus();
  }
  if (!data.deadline) return;
  deadline = performance.now() + Math.max(0, Date.parse(data.deadline) - Date.parse(data.serverTime));
  timer = setInterval(tick, 250);
  tick();
}

function tick() {
  const seconds = Math.max(0, Math.ceil((deadline - performance.now()) / 1000));
  $("timer").textContent = `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
  if (seconds > 0) return;
  clearInterval(timer);
  $("feedback").textContent = "Đã hết giờ. Đang lấy kết quả…";
  void run(finish);
}

let feedbackAudio;
function prepareChime() {
  try {
    feedbackAudio ??= new AudioContext();
    if (feedbackAudio.state === "suspended") void feedbackAudio.resume().catch(() => {});
  } catch { /* Âm thanh là tùy chọn của trình duyệt. */ }
}

function celebrate() {
  if (feedbackAudio?.state === "running") {
    const now = feedbackAudio.currentTime;
    const tone = feedbackAudio.createOscillator();
    const volume = feedbackAudio.createGain();
    tone.type = "triangle";
    tone.frequency.setValueAtTime(1175, now);
    tone.frequency.exponentialRampToValueAtTime(1760, now + .065);
    volume.gain.setValueAtTime(.001, now);
    volume.gain.exponentialRampToValueAtTime(.09, now + .015);
    volume.gain.exponentialRampToValueAtTime(.001, now + .36);
    tone.connect(volume).connect(feedbackAudio.destination);
    tone.start(now);
    tone.stop(now + .37);
  }
  const layer = $("review-effects");
  layer.replaceChildren();
  if (matchMedia("(prefers-reduced-motion: reduce)").matches) return;
  for (const [x, y, delay] of [[50, 34, 0], [24, 45, 100], [76, 42, 170]]) {
    const burst = element("div", "", "vortex-burst");
    burst.style.left = x + "%";
    burst.style.top = y + "%";
    burst.style.setProperty("--delay", delay + "ms");
    for (let i = 0; i < 24; i++) {
      const streak = element("i", "", "vortex-streak");
      streak.style.setProperty("--angle", (i * 15) + "deg");
      streak.style.setProperty("--radius", (i % 2 ? 80 : 122) + "px");
      streak.style.color = ["#fff3ad", "#62ecff", "#d69aff"][i % 3];
      burst.append(streak);
    }
    layer.append(burst);
    setTimeout(() => burst.remove(), 1350 + delay);
  }
}

function showSadMoment() {
  const veil = element("div", "", "review-veil");
  veil.innerHTML = '<svg width="64" height="64" viewBox="0 0 64 64" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round"><circle cx="32" cy="32" r="27"/><path d="M18 24l8 3m12 0 8-3M23 44q9-10 18 0"/><circle cx="23" cy="31" r="1"/><circle cx="41" cy="31" r="1"/></svg>';
  $("review-effects").replaceChildren(veil);
  setTimeout(() => veil.remove(), 1000);
}

function practiceShortcut(event) {
  if (!attempt || attempt.isExam || attempt.finished || $("attempt-panel").hidden ||
      event.defaultPrevented || event.isComposing || event.ctrlKey || event.altKey ||
      event.metaKey || event.shiftKey) return;
  const target = event.target;
  if (target.closest("dialog, textarea, select, [contenteditable=true], a, button:not(#next):not(.review-question button)")) return;
  const fieldset = $("questions").querySelector("fieldset");
  if (!fieldset || (target.matches("input") && !fieldset.contains(target))) return;
  if (event.key === "Enter") {
    event.preventDefault();
    if (event.repeat) return;
    if (!$("next").hidden) {
      if (!$("next").disabled) $("next").click();
    } else if (!fieldset.disabled) fieldset.querySelector("button").click();
    return;
  }
  if (fieldset.disabled || !/^[1-4]$/.test(event.key)) return;
  const key = "ABCD"[Number(event.key) - 1];
  const input = fieldset.querySelector('.review-option input[value="' + key + '"]');
  if (!input) return;
  event.preventDefault();
  if (!event.repeat) {
    input.focus();
    input.click();
  }
}

function renderQuestion(question, data) {
  const fieldset = element("fieldset", "", "review-question");
  fieldset.append(element("legend", `Câu ${question.index + 1}. ${question.text}`));
  const selected = question.values ?? [];
  const inputs = question.options.map(option => {
    const label = element("label", "", "review-option");
    const input = document.createElement("input");
    input.type = question.allowsMultiple ? "checkbox" : "radio";
    input.name = `review-question-${data.id}-${question.index}`;
    input.value = option.key;
    input.checked = selected.includes(option.key);
    label.append(input, element("span", `${option.key}. ${option.text}`));
    fieldset.append(label);
    return input;
  });
  if (inputs.length === 0) {
    const label = element("label", "Câu trả lời");
    const input = document.createElement("input");
    input.maxLength = 2000;
    input.value = selected[0] ?? "";
    label.append(input);
    fieldset.append(label);
    inputs.push(input);
  }
  const values = () => question.options.length
    ? inputs.filter(input => input.checked).map(input => input.value)
    : [inputs[0].value.trim()];
  const url = `${endpoint}/attempts/${data.id}/answers/${question.index}`;
  const send = (answers) => api(url, { method: "PUT", body: { values: answers } });
  if (data.isExam) {
    const saveChange = () => {
      if (finishing) return;
      const answer = values();
      saving = saving.then(() => run(async () => {
        const feedback = $("feedback");
        feedback.textContent = "Đang lưu đáp án…";
        try {
          await send(answer);
          unsaved.delete(question.index);
          if (!finishing) feedback.textContent = "Đã lưu đáp án.";
        } catch (error) {
          if (error.status === 409 && performance.now() >= deadline) return;
          unsaved.add(question.index);
          feedback.textContent = "Đáp án chưa lưu. Hãy thao tác lại hoặc tải lại bài.";
          throw error;
        }
      }));
    };
    for (const input of inputs) input.addEventListener("change", saveChange);
    if (!question.options.length) fieldset.append(button("Lưu câu trả lời", saveChange, true));
  } else {
    let wrongAttempts = 0;
    fieldset.disabled = data.canAdvance;
    fieldset.append(button("Kiểm tra đáp án", async () => {
      const answer = values();
      if (!answer.length || !answer[0]) {
        $("feedback").textContent = "Hãy nhập hoặc chọn đáp án.";
        return;
      }
      prepareChime();
      fieldset.disabled = true;
      try {
        const result = await send(answer);
        if (!fieldset.isConnected || $("attempt-panel").hidden) return;
        $("feedback").textContent = result.correct ? "Đúng! Bạn có thể chuyển câu." : "Sai. Hãy thử lại.";
        $("feedback").dataset.result = result.correct ? "correct" : "wrong";
        $("next").hidden = !result.correct;
        if (result.correct) {
          $("next").focus();
          celebrate();
          return;
        }
        if (++wrongAttempts >= 3) {
          const feedback = $("feedback");
          feedback.textContent = "Chưa đúng. Bạn thử đọc lại câu hỏi nhé.";
          showSadMoment();
        }
      } catch (error) {
        fieldset.disabled = false;
        throw error;
      }
      fieldset.disabled = false;
    }));
  }
  return fieldset;
}

async function finish() {
  if (!attempt || attempt.finished || finishing) return;
  finishing = true;
  $("finish").disabled = true;
  $("back").disabled = true;
  const questions = [...$("questions").querySelectorAll("fieldset")];
  for (const fieldset of questions) fieldset.disabled = true;
  try {
    await saving;
    if (unsaved.size && performance.now() < deadline)
      throw new Error("Còn câu trả lời chưa lưu. Hãy lưu lại các câu đó trước khi nộp.");
    showAttempt(await api(`${endpoint}/attempts/${attempt.id}/finish`, { method: "POST" }));
  } finally {
    finishing = false;
    $("finish").disabled = false;
    $("back").disabled = false;
    for (const fieldset of questions) fieldset.disabled = false;
  }
}

async function init() {
  if (!requireLogin()) return;
  if (session.user?.role !== role) {
    window.location.replace("/home.html");
    return;
  }
  if (isAdmin) {
    const admin = await import("../admin-shell.js");
    scrollToAdminPanel = admin.scrollToAdminPanel;
    admin.initAdminShell();
  } else {
    await run(initAppShell);
  }
  const coursesReady = run(loadCourses);
  $("course-search").addEventListener("input", () =>
    refreshCourseOptions("course", "course-search", "Chọn môn học"));
  $("filter-search").addEventListener("input", () =>
    refreshCourseOptions("filter", "filter-search", "Tất cả môn"));
  $("filter").addEventListener("change", () => run(loadSets));
  $("review-cancel")?.addEventListener("click", () => {
    if (!loadingSet && !$("review-save").disabled && !$("import").disabled &&
        confirm("Bỏ phần đang chỉnh sửa và trở về form tạo đề?")) resetEditor();
  });
  $("import").addEventListener("click", () => run(async () => {
    if (loadingSet || $("review-save")?.disabled) return;
    const file = $("file").files[0];
    if (!file) throw new Error("Hãy chọn file.");
    if (($("template").value.trim() || $("title").value.trim()) &&
        !confirm("Điền thông tin bộ đề từ file vào form hiện tại?")) return;
    const body = new FormData();
    body.append("file", file);
    $("import").disabled = true;
    try {
      const result = await api(`${endpoint}/import`, { method: "POST", body });
      $("template").value = result.template;
      if (result.title) $("title").value = result.title;
      if (result.courseHint) selectCourse(result.courseId);
      const message = result.courseHint && !$("course").value
        ? `Chưa xác định được môn “${result.courseHint}”. Hãy tìm và chọn môn trước khi lưu.`
        : "Đã điền dữ liệu từ file. Kiểm tra các trường rồi lưu đề.";
      $("review-alert").textContent = message;
    } finally {
      $("import").disabled = false;
    }
  }));
  $("create").addEventListener("submit", (event) => {
    event.preventDefault();
    void run(async () => {
      const submit = event.submitter;
      if (submit?.disabled || loadingSet || $("import").disabled) return;
      if (submit) submit.disabled = true;
      try {
        const body = { courseId: Number($("course").value), title: $("title").value, template: $("template").value };
        const result = editingId
          ? await api(`${endpoint}/sets/${editingId}`, { method: "PUT", body })
          : await api(`${endpoint}/sets`, { method: "POST", body });
        resetEditor();
        if (!isAdmin) {
          $("review-library-tab").checked = true;
          $("filter").value = "";
          $("review-library-tab").focus();
        }
        $("review-alert").textContent = `Đã lưu đề gồm ${result.questionCount} câu.`;
        await loadSets();
      } finally {
        if (submit) submit.disabled = false;
      }
    });
  });

  if (!isAdmin) {
    document.addEventListener("keydown", practiceShortcut);
    $("finish").addEventListener("click", () => {
      if (confirm("Nộp bài thi thử ngay?")) void run(finish);
    });
    $("next").addEventListener("click", () => run(async () => {
      $("next").disabled = true;
      try {
        showAttempt(await api(`${endpoint}/attempts/${attempt.id}/next`, {
          method: "POST", body: { index: attempt.questions[0].index }
        }));
      } finally {
        $("next").disabled = false;
      }
    }));
    $("back").addEventListener("click", () => run(async () => {
      if (!attempt.finished && !confirm("Rời bài đang làm?")) return;
      clearInterval(timer);
      await saving;
      sessionStorage.removeItem(resumeKey);
      $("review-effects").replaceChildren();
      $("attempt-panel").hidden = true;
      $("catalog").hidden = false;
    }));
    const id = sessionStorage.getItem(resumeKey);
    if (id) {
      await run(async () => {
        try {
          showAttempt(await api(`${endpoint}/attempts/${id}`));
        } catch (error) {
          if (error.status === 404) sessionStorage.removeItem(resumeKey);
          throw error;
        }
      });
    }
  }

  await Promise.all([coursesReady, loadSets()]);
}

void run(init);
