const byId = id => document.getElementById(id);

export function showEditor(open) {
  byId("review-library").hidden = open;
  byId("review-editor").hidden = !open;
  for (const [id, active] of [
    ["review-library-tab", !open],
    ["review-create-tab", open]
  ]) {
    const tab = byId(id);
    tab.setAttribute("aria-pressed", String(active));
    tab.classList.toggle("button-primary", active);
    tab.classList.toggle("button-secondary", !active);
  }
}

export function initReviewWorkspace() {
  byId("review-library-tab").addEventListener("click", () => showEditor(false));
  byId("review-create-tab").addEventListener("click", () => showEditor(true));
}

export function askExamSettings(title) {
  const dialog = byId("review-exam-dialog");
  if (dialog.open) return Promise.resolve(false);
  byId("review-exam-set").textContent = title;
  dialog.returnValue = "";
  return new Promise(resolve => {
    dialog.addEventListener("close", () => resolve(dialog.returnValue === "start"), { once: true });
    dialog.showModal();
  });
}

export function renderQuestionMap(attempt) {
  const map = byId("review-map");
  const panel = byId("review-map-panel");
  map.replaceChildren();
  panel.hidden = attempt.finished || !attempt.isExam;
  byId("review-progress").textContent = attempt.finished ? "" : attempt.isExam
    ? `${attempt.total} câu hỏi`
    : `Câu ${(attempt.questions[0]?.index ?? 0) + 1} / ${attempt.total}`;

  if (panel.hidden) return;

  for (const question of attempt.questions) {
    const jump = document.createElement("a");
    jump.className = "review-jump";
    jump.href = `#review-question-${question.index}`;
    jump.dataset.index = question.index;
    jump.textContent = question.index + 1;
    map.append(jump);
    updateJump(jump, question.values);
  }
  updateQuestionCount();
}

export function markQuestionSaved(index, values) {
  const jump = byId("review-map")?.querySelector(`[data-index="${index}"]`);
  if (!jump) return;
  updateJump(jump, values);
  updateQuestionCount();
}

function updateJump(jump, values) {
  const answered = (values ?? []).some(value => value.trim() !== "");
  jump.classList.toggle("is-answered", answered);
  jump.setAttribute("aria-label", `Câu ${jump.textContent}, ${answered ? "đã lưu" : "chưa trả lời"}`);
}

function updateQuestionCount() {
  const map = byId("review-map");
  byId("review-map-status").textContent =
    `Đã lưu ${map.querySelectorAll(".is-answered").length} / ${map.children.length} câu`;
}
