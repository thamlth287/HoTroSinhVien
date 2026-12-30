import { study, outlook } from "../study-coach.mjs";
import { setupPlans } from "../optimization-plans.mjs";
import { setupImprovement } from "../grade-improvement.mjs";
import { setupWhatIf } from "../grade-what-if.mjs";
import { setupScenarios } from "../grade-scenarios.mjs";
import { collectCourses, allocate, simulationScope } from "../gpa-planner.mjs";
// Điểm và GPA: tab Bảng điểm (điểm thật) và tab Giả lập GPA (bản sao để thử điểm, GPA mục tiêu).
// Ghép giao diện bản GPA-Nhaphockma (grades.html) vào giao diện chung, dùng api.js (token tự gia hạn).
import { api, ApiError, requireLogin, session } from "../api.js";
import { initAppShell } from "../app-shell.js";
import { hideAlert, setBusy, showAlert } from "../ui.js";

const STATUS = {
  PASSED: ["Đạt", "badge-active"],
  FAILED: ["Trượt", "badge-locked"],
  DEBT: ["Nợ môn", "badge-locked"],
  PENDING: ["Chưa có điểm", "badge-pending"],
  UNMAPPED: ["Chưa quy đổi được", "badge-pending"],
};

if (["/gpa/", "/gpa", "/gpa/index.html"].includes(location.pathname) && location.hash === "#gia-lap") {
  location.replace("/gpa/simulation.html" + location.search);
} else if (requireLogin()) {
  if (session.user?.role !== "STUDENT") {
    window.location.replace("/home.html");   // bảng điểm chỉ dành cho sinh viên
  } else {
    initAppShell();
    start();
  }
}

// ===== Tiện ích =====

function el(tag, props = {}, ...children) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(props)) {
    if (value === undefined || value === null || value === false) continue;
    if (key === "class") node.className = value;
    else if (key === "text") node.textContent = value;
    else if (key in node && key !== "list") node[key] = value;
    else node.setAttribute(key, value === true ? "" : value);
  }
  node.append(...children.filter((c) => c !== null && c !== undefined));
  return node;
}

const fmt = (n, digits = 2) => n === null || n === undefined || n === ""
    ? "–"
    : Number(n).toLocaleString("vi-VN", { maximumFractionDigits: digits });
// Điểm hệ 10: luôn 1 chữ số thập phân (4,0); GPA: luôn 2 chữ số (3,20)
const score = (n) => (n === null || n === undefined ? "–" : Number(n).toLocaleString("vi-VN", { minimumFractionDigits: 1, maximumFractionDigits: 2 }));
const gpa = (n) => (n === null || n === undefined ? "–" : Number(n).toLocaleString("vi-VN", { minimumFractionDigits: 2, maximumFractionDigits: 2 }));

const termText = (term) => (Number(term) === 3 ? "Hè" : `HK${term}`);
const semesterText = (year, term) => `${termText(term)} ${year}`;

const numberOrNull = (value) => {
  const text = String(value ?? "").trim().replace(",", ".");
  if (text === "") return null;
  const number = Number(text);
  return Number.isFinite(number) ? number : NaN;
};

const nameKey = (name) => String(name ?? "").normalize("NFC").replace(/\s+/g, " ").trim().toLocaleLowerCase("vi-VN");

function statusBadge(status) {
  const [text, cls] = STATUS[status] ?? STATUS.PENDING;
  return el("span", { class: `badge ${cls}`, text });
}

function start() {
  const alertBox = document.getElementById("alert");
  const yearSelect = document.getElementById("f-year");
  const termSelect = document.getElementById("f-term");
  const isSimulation = Boolean(document.getElementById("sim-view"));

  let semesters = [];


  const filters = () => {
    const params = new URLSearchParams();
    if (yearSelect.value) params.set("academicYear", yearSelect.value);
    if (termSelect.value) params.set("termNo", termSelect.value);
    return params;
  };

  function showSummary(summary) {
    document.getElementById("s-gpa").textContent = gpa(summary.gpa4);
    document.getElementById("s-gpa-sub").textContent = summary.gpaCredits ? `Tính trên ${summary.gpaCredits} tín chỉ` : "Chưa có môn tính được GPA";
    document.getElementById("s-earned").textContent = summary.earnedCredits ?? 0;
    document.getElementById("s-registered").textContent = `Đã học ${summary.registeredCredits ?? 0} tín chỉ`;
    document.getElementById("s-debt").textContent = summary.debtCredits ?? 0;
    document.getElementById("s-courses").textContent = summary.totalCourses ?? 0;
    document.getElementById("s-missing").textContent = summary.missingCreditCourses
        ? `${summary.missingCreditCourses} môn chưa rõ số tín chỉ` : "";
  }

  const reload = () => (isSimulation ? sim : official).load();
  yearSelect.addEventListener("change", reload);
  termSelect.addEventListener("change", reload);
  document.getElementById("filter-form").addEventListener("submit", (e) => e.preventDefault());
  window.addEventListener("beforeunload", (e) => {
    if (sim?.dirty()) e.preventDefault();
  });

  // ===================== TAB BẢNG ĐIỂM =====================

  const official = isSimulation ? null : (() => {
    const table = document.getElementById("grade-table");
    const rowsBody = document.getElementById("grade-rows");
    const empty = document.getElementById("grades-empty");
    const search = document.getElementById("g-search");
    const statusFilter = document.getElementById("g-status");
    let courses = [];
    let request = 0;

    async function load() {
      const no = ++request;
      try {
        const data = await api(`/api/gpa/dashboard?${filters()}`);
        if (no !== request) return;   // đổi bộ lọc liên tiếp: bỏ kết quả cũ
        courses = data.courses ?? [];
        showSummary(data.summary ?? {});
        render();
      } catch (error) {
        showAlert(alertBox, "error", error.message);
      }
    }

    function render() {
      const key = nameKey(search.value);
      const status = statusFilter.value;
      const shown = courses.filter((c) => nameKey(c.courseName).includes(key) && (!status || c.status === status));
      table.hidden = shown.length === 0;
      empty.hidden = shown.length > 0;
      empty.textContent = courses.length === 0
        ? "Chưa có môn nào. Điểm sẽ hiện ở đây khi quản trị viên nhập."
        : "Không có môn nào khớp bộ lọc.";
      rowsBody.replaceChildren(...shown.map(row));
    }

    // Bảng điểm chỉ để xem: sinh viên không thêm / sửa / xoá môn (quản trị viên nhập điểm)
    function row(c) {
      const name = el("td", { class: "wrap" }, el("span", { text: c.courseName }));
      const tags = [];
      if (c.isOfficial) tags.push(el("span", { class: "badge badge-qldt", text: "Khảo thí" }));
      if (c.isRetakeResult) tags.push(el("span", { class: "badge badge-role", text: "Thi lại" }));
      if (c.attempts > 1) tags.push(el("span", { class: "badge badge-pending", text: `Học ${c.attempts} lần, tính lần mới nhất` }));
      if (tags.length) name.append(el("span", { class: "cell-sub grade-tags" }, ...tags));

      const failed = c.status === "FAILED" || c.status === "DEBT";
      return el("tr", { class: failed ? "is-error" : "" },
        el("td", { text: semesterText(c.academicYear, c.termNo) }),
        name,
        el("td", { class: "num", text: fmt(c.credits) }),
        el("td", { class: "num", text: score(c.tP1) }),
        el("td", { class: "num", text: score(c.tP2) }),
        el("td", { class: "num", text: c.specialGradeCode ?? score(c.finalExam) }),
        el("td", { class: "num", text: score(c.courseScore) }),
        el("td", { text: c.letterGrade ?? "–" }),
        el("td", { class: "num", text: fmt(c.grade4, 1) }),
        el("td", {}, statusBadge(c.status)));
    }

    search.addEventListener("input", render);
    statusFilter.addEventListener("change", render);
    document.getElementById("grade-tools").addEventListener("submit", (e) => e.preventDefault());

    return { load, all: () => courses };
  })();

  // ===================== TAB GIẢ LẬP =====================

  const sim = !isSimulation ? null : (() => {
    const emptyPanel = document.getElementById("sim-empty");
    const main = document.getElementById("sim-main");
    const body = document.getElementById("sim-rows");
    const none = document.getElementById("sim-none");
    const saveButton = document.getElementById("sim-save");
    const discardButton = document.getElementById("sim-discard");
    const goalForm = document.getElementById("goal-form");
    const goalInput = document.getElementById("goal-target");
    const verdict = document.getElementById("goal-verdict");
    const detail = document.getElementById("goal-detail");

    let data = null;              // dashboard gần nhất (đã lưu hoặc xem trước)
    let drafts = new Map();       // id -> dữ liệu môn đang sửa (id âm = môn mới)
    let deleted = new Set();
    let nextNewId = -1;
    let request = 0;
    let previewTimer = null;

    const dirty = () => drafts.size > 0 || deleted.size > 0;

    // Danh sách thay đổi gửi API; ready = bỏ qua môn mới chưa nhập tên / tín chỉ (đang gõ dở)
    function changes(ready = false) {
      const list = [];
      for (const id of deleted) list.push({ id, delete: true });
      for (const [id, course] of drafts) {
        if (ready && id < 0 && !(course.courseName?.trim() && course.credits)) continue;
        list.push({ id, course });
      }
      return list;
    }

    function updateButtons() {
      const n = drafts.size + deleted.size;
      saveButton.disabled = n === 0;
      discardButton.disabled = n === 0;
      saveButton.textContent = n ? `Lưu thay đổi (${n})` : "Lưu thay đổi";
    }

    async function load() {
      const no = ++request;
      try {
        const result = dirty() && data
          ? await api(`/api/simulation/preview?${filters()}`, { method: "POST", body: { rowVersion: data.rowVersion, changes: changes(true) } })
          : await api(`/api/simulation/dashboard?${filters()}`);
        if (no !== request) return;
        show(result, true);
      } catch (error) {
        if (no !== request) return;
        if (error instanceof ApiError && error.status === 404) {
          data = null;
          emptyPanel.hidden = false;
          main.hidden = true;
          showSummary({});
          return;
        }
        showAlert(alertBox, "error", error.message);
      }
    }

    // render = true: vẽ lại cả bảng; false: chỉ cập nhật các ô tính toán (không làm mất con trỏ đang gõ)
    let openAdvisor=location.hash==="#advisor";
    function show(result, render) {
      data = result;
      emptyPanel.hidden = true;
      main.hidden = false;
      showSummary(result.summary);
      showGoal(result.goal);
      if(openAdvisor && result.goal) {
        openAdvisor=false;
        document.getElementById("goal-open").click();
        byId("source").value="INCLUDE_PROPOSED";
        byId("auto").click();
        goalInput.focus();
      }
      document.getElementById("sim-copied").textContent = result.copiedAt
        ? `Chép từ bảng điểm lúc ${new Date(result.copiedAt).toLocaleString("vi-VN", { dateStyle: "short", timeStyle: "short" })}` : "";
      if (render) {
        renderTable(result.courses);
      } else {
        for (const c of result.courses) updateComputed(c);
      }
      updateButtons();
    }

    const dialog = document.getElementById("goal-dialog");
    const total = document.getElementById("goal-credits");
    const message = document.getElementById("goal-message");
    document.getElementById("goal-close").addEventListener("click", () => dialog.close());
    document.getElementById("goal-open").addEventListener("click", () => {
      dialog.showModal();
      showGoal(data.goal);
      loadChart();
    });
    goalForm.addEventListener("input", () => {
      message.textContent = "";
      renderPlans(data.goal);
    });

    async function loadChart() {
      const chart = document.getElementById("grade-chart");
      chart.textContent = "Đang tải điểm…";
      try {
        const { courses } = await api("/api/gpa/dashboard");
        const counts = new Map();
        for (const c of courses) {
          if (!c.letterGrade || c.grade4 == null) continue;
          counts.set(c.letterGrade, (counts.get(c.letterGrade) ?? 0) + 1);
        }
        chart.replaceChildren();
        if (!counts.size) chart.textContent = "Chưa có môn đã quy đổi điểm.";
        for (const [letter, n] of [...counts].sort(([a],[b]) => a.localeCompare(b))) {
          chart.append(el("div", { class: "grade-bar" }, el("strong", { text: letter }),
            el("progress", { max: Math.max(...counts.values()), value: n, "aria-label": letter }),
            el("span", { text: n + " môn" })));
        }
      } catch (error) { chart.textContent = error.message; }
    }

    const byId = id => document.getElementById("goal-" + id);
    const track = byId("track");
    const selected = new Set();
    const scoped = new Set();
    let progress, model, progressRequest = 0;
    track.addEventListener("change", () => {
      selected.clear();
      loadProgress(track.value);
    });

    async function loadProgress(value) {
      resetOptimization();
      byId("forecast").replaceChildren();
      const no = ++progressRequest;
      const status = byId("progress");
      progress = null;
      model = null;
      byId("plans").hidden = byId("course-detail").hidden = byId("options").hidden = true;
      status.textContent = "Đang đối chiếu chương trình…";
      try {
        const result = await api("/api/gpa/progress" + (value ? "?track=" + value : ""));
        if (no !== progressRequest) return;
        progress = result;
        byId("track-field").hidden = !result.hasTracks;
        track.value = result.track ?? "";
        if (result.programId) {
          const t = result.totals;
          status.textContent = result.programName + " · Đã đối chiếu " + t.earnedCredits + "/" +
            t.requiredCredits + " TC đào tạo · " + result.outsideProgram.length + " môn ngoài chương trình hoặc chưa khớp.";
        } else {
          status.replaceChildren("Chưa chọn chương trình. ", el("a", {href:"/gpa/progress.html", text:"Chọn chương trình đào tạo"}));
        }
      } catch (error) {
        if (no !== progressRequest) return;
        status.textContent = "Không tải được tiến độ. " + error.message;
      }
      refreshCourses();
    }

    function refreshCourses() {
      const goal = data.goal;
      if (!goal.courses || progress?.semesters.some(s => s.required.some(c => c.countsTowardGpa == null))) {
        verdict.textContent = "Máy chủ đang dùng phiên bản cũ. Hãy khởi động lại ứng dụng sau khi build.";
        return;
      }
      model = collectCourses(goal, progress, selected);
      const review = progress?.outsideProgram ?? [];
      byId("review").hidden = !review.length;
      byId("review-list").replaceChildren(...review.map(c => el("li", {
        text: [c.code, c.name, "(" + c.credits + " TC)", c.suggestions?.length ?
          " · Cần xác minh với " + c.suggestions.join(", ") : " · Chưa có đối chiếu"].join(" ")
      })));
      const range = byId("range-list");
      range.replaceChildren();
      for (const c of model.courses.filter(c => !c.replacement)) {
        const id = c.courseId != null ? "course-" + c.courseId : "sim-" + c.simulationCourseId;
        const box = el("input", {id:"goal-range-"+id,type:"checkbox", checked:scoped.has(id)});
        box.addEventListener("change", () => {
          if (box.checked) scoped.add(id);
          else scoped.delete(id);
          renderPlans(goal);
        });
        range.append(el("label", {}, box, c.name + " (" + c.credits + " TC)"));
      }
      const choices = byId("choices");
      choices.replaceChildren();
      function option(section, c, id) {
        const box = el("input", { name:"goal-choice-"+id,type:"checkbox", checked:selected.has(id) });
        box.addEventListener("change", () => {
          if (box.checked) selected.add(id);
          else selected.delete(id);
          const scroll = choices.scrollTop;
          refreshCourses();
          choices.scrollTop = scroll;
        });
        section.append(el("label", {}, box, c.name + " (" + c.credits + " TC)"));
      }
      for (const group of model.groups) {
        const section = el("section", {}, el("strong", {text:group.title + " · " +
          (group.missing < 0 ? "vượt " : "thiếu ") + Math.abs(group.missing) + " TC"}));
        for (const c of group.options) option(section, c, c.courseId);
        choices.append(section);
      }
      if (model.improvements.length) {
        const section = el("section", {}, el("strong", {text:"Cải thiện điểm đã có"}));
        for (const c of model.improvements) option(section, c, "retry-" + c.simulationCourseId);
        choices.append(section);
      }
      byId("options").hidden = !choices.children.length;
      renderPlans(goal);
    }

    function showGoal(goal) {
      if (!dialog.open) return;
      if (!goalInput.value) goalInput.value = goal.targetGpa;
      detail.textContent = "GPA hiện tại " + gpa(goal.currentGpa) + " trên " + goal.knownCredits + " TC tính GPA.";
      loadProgress(progress?.track);
    }

    let optimizationVersion = 0;
    let pendingOptimization = null;
    const personal = byId("personal"), sourceMode = byId("mode");
    function drawPlan(list,items,version,scenario=false) {
      byId("what").checked=false;
      study(byId("study"),list);
      byId("course-rows").replaceChildren(...list.map(({course:c,grade:g,detail},i) => {
        const row = el("tr", {}, ...[i+1,c.code,c.name,c.semester,c.credits,c.type,g?.letterGrade ?? "Ngoài ước tính",gpa(g?.gradePoint),score(g?.minScore)]
          .map(value => el("td", {text:String(value ?? "–")})));
        if (detail) {
          row.cells[2].append(el("small",{text:detail.strategyTag+" · "+detail.explanation,title:detail.explanation}));
          row.classList.toggle("changed-grade",scenario ? detail.improved : items[i].grade.letterGrade !== g.letterGrade);
        }
        return row;
      }));
      import("../affinity.js").then(m => {
        if (version === optimizationVersion) return m.extendPlan(list,progress?.track,scenario);
      }).catch(() => {
        byId("analysis-status").textContent = "Không tải được phân tích năng lực.";
      });
    }
    const plans = setupPlans(api,byId,async p=>{
      goalInput.value=p.targetGpa;
      total.value=p.totalGpaCredits;
      selected.clear();
      scoped.clear();
      for(const c of p.details.filter(c=>!c.isImprovement)){
        if(c.courseId!=null) selected.add(c.courseId);
        if(c.replacedGrade!=null) selected.add("retry-"+c.simulationCourseId);
        else scoped.add(c.courseId!=null?"course-"+c.courseId:"sim-"+c.simulationCourseId);
      }
      byId("source").value=sourceMode.value=p.weightSource;
      await loadProgress(p.track);
      byId("range").open=true;
      byId("range").scrollIntoView({block:"nearest"});
    });
    const retakes = setupImprovement(api,byId,plans);
    const whatIf = setupWhatIf(api,byId,retakes,plans);
    byId("generate").addEventListener("click",()=>whatIf.clear());
    const strategies = setupScenarios(api,byId,()=>renderPlans(data.goal),
      (list,options)=>{
        drawPlan(list,[],++optimizationVersion,true);
        whatIf.attach(list,options,data.goal.gradeScales);
      });
    function resetOptimization() {
      study(byId("study"),[]);
      whatIf.clear();
      strategies.clear();
      optimizationVersion++;
      pendingOptimization = null;
      byId("opt-cards").replaceChildren();
      byId("opt-message").textContent = "";
      byId("compare").hidden = true;
    }
    function rerun() {
      sourceMode.hidden = !personal.checked && !byId("analysis").checked;
      byId("rows").querySelector('[aria-pressed="true"]')?.click();
    }
    for (const input of [personal,byId("basic"),sourceMode]) input.addEventListener("change",rerun);
    dialog.addEventListener("close",resetOptimization);

    function renderPlans(goal) {
      byId("forecast").replaceChildren();
      resetOptimization();
      if (!model) return;
      const {courses, listed, known, missing, issues} = model;
      const manual = total.value !== "";
      const credits = manual ? total.valueAsNumber : known + listed + model.missingGpa;
      total.placeholder = String(known + listed + model.missingGpa);
      const remaining = credits - known;
      const picked = new Set(model.courses.filter(c => scoped.has(c.courseId != null ?
        "course-" + c.courseId : "sim-" + c.simulationCourseId)));
      const active = manual ? simulationScope(model, credits, picked) : model;
      byId("range").hidden = !active.outside;
      const delta = remaining - active.listed;
      const incomplete = manual || !progress?.programId || progress.outsideProgram.length || issues.length ||
        missing || model.groups.some(g => g.missing < 0) || delta || !goal.reliable;
      const scope = [courses.length + " môn đã xác định · " + listed + " TC · Còn thiếu " + missing + " TC tự chọn.",
        (manual || incomplete ? "Ước tính " : "Tổng ") + credits + " TC tính GPA · Cần phân bổ " + remaining + " TC (kể cả học lại)."];
      if (!manual && progress?.outsideProgram.length) {
        scope.push("Tổng trên giả định các môn chưa khớp đều nằm ngoài chương trình. Chưa xác định được tổng GPA chính thức.");
      }
      if (active.outside) scope.push("Mô phỏng riêng · Danh sách toàn bộ vượt " + (listed - remaining) +
        " TC. Đã chọn " + active.listed + "/" + remaining + " TC. Mở Chọn phạm vi mô phỏng để điều chỉnh.");
      if (delta) scope.push("Danh sách đã chọn " + (delta > 0 ? "thiếu " : "vượt ") + Math.abs(delta) +
        " TC. Chọn môn ở trên hoặc đóng hộp thoại để thêm môn dự kiến.");
      if (!goal.reliable) scope.push("Bảng giả lập còn môn thiếu tín chỉ hoặc chưa quy đổi được điểm.");
      if (!manual && !incomplete) scope.push("Đã đối chiếu đủ danh sách môn.");
      if (incomplete) scope.push("Kế hoạch tạm tính. Hãy đối chiếu các môn và số tín chỉ trước khi sử dụng.");
      byId("scope").textContent = [...scope, ...issues].join("\n");
      const rows = byId("rows"), section = byId("course-detail");
      rows.replaceChildren();
      byId("plans").hidden = section.hidden = true;
      if (!goalForm.checkValidity() || !Number.isSafeInteger(credits) || remaining < 0) {
        verdict.textContent = "Kiểm tra GPA và tổng tín chỉ (ít nhất " + known + " TC).";
        return;
      }
      const target = goalInput.valueAsNumber;
      const maxGrade=Math.max(...goal.gradeScales.filter(g=>g.isPassed).map(g=>g.gradePoint));
      const view=outlook(active.points,credits,remaining,target,maxGrade);
      if(view && active.listed<=remaining) {
        const hint=!view.possible?"Vượt mức tối đa. Xem học cải thiện hoặc giảm mục tiêu.":
          view.needed>=maxGrade-0.3?"Ít dư địa. Hãy thử phương án dự phòng.":"Trong giới hạn lý thuyết. Kiểm tra phương án từng môn.";
        byId("forecast").replaceChildren(
          el("strong",{text:(incomplete?"Ước tính · ":"")+remaining+" TC còn lại · TB cần đạt "+(Math.ceil(view.needed*1000-1e-8)/1000).toFixed(3)+"/4"}),
          el("span",{text:"GPA tối đa "+view.max.toFixed(4)+" · "+hint}));
      }
      const offer = (relief=false) => retakes.offer({targetGpa:target,totalCredits:credits,mode:byId("ai").hidden?sourceMode.value:byId("source").value,
        track:progress?.track,rowVersion:data.rowVersion,draft:dirty()?{rowVersion:data.rowVersion,changes:changes(true)}:null,
        courses:active.courses,scenarioType:"MIN_EFFORT"},null,relief);
      if(!delta && remaining>0) offer(active.points+active.listed*maxGrade>=target*credits);
      if (!remaining) {
        verdict.textContent = "Chưa có tín chỉ cần phân bổ. Chọn môn cải thiện hoặc bổ sung môn dự kiến.";
        return;
      }
      if (active.listed > remaining) {
        verdict.textContent = "Số tín chỉ đã chọn vượt phạm vi. Hãy bỏ bớt môn hoặc tăng tổng tín chỉ.";
        return;
      }
      if (!byId("ai").hidden) {
        verdict.textContent = delta ? "Chọn đủ tín chỉ trong phạm vi mô phỏng trước khi tạo kế hoạch." : "";
        if (!delta) strategies.prepare(active,goal.gradeScales,{targetGpa:target,totalCredits:credits,
          track:progress?.track,rowVersion:data.rowVersion,
          draft:dirty() ? {rowVersion:data.rowVersion,changes:changes(true)} : null});
        return;
      }
      const {plans, needed} = allocate(active, goal.gradeScales, target, credits);
      verdict.textContent = plans.length ? "Trung bình cần đạt " + gpa(Math.ceil(Math.max(0, needed)*100-1e-9)/100) + "/4."
        : "Mục tiêu vượt mức điểm có thể đạt với số tín chỉ này.";
      byId("plans").hidden = !plans.length;
      for (const plan of plans) {
        const button = el("button", {type:"button", class:"button button-secondary", text:plan.label,
          "aria-controls":"goal-course-detail", "aria-pressed":"false"});
        button.addEventListener("click", () => {
          for (const b of rows.querySelectorAll("button")) b.setAttribute("aria-pressed", String(b === button));
          section.hidden = false;
          byId("course-summary").textContent = (incomplete ? "Phân bổ tham khảo · " : "") + plan.label +
            " · " + plan.covered + "/" + remaining + " TC được phân bổ" +
            (delta ? ". GPA ước tính theo tổng đã chọn. Môn vượt phạm vi được đánh dấu riêng." : "");
          const items = [...plan.items, ...(active.outside ?? []).map(course => ({course}))];
          if (pendingOptimization === button && personal.checked && button.dataset.mode === sourceMode.value) return;
          resetOptimization();
          const version = optimizationVersion;
          const originalOptions = {targetGpa:target,totalCredits:credits,mode:sourceMode.value,track:progress?.track,
            rowVersion:data.rowVersion,draft:dirty()?{rowVersion:data.rowVersion,changes:changes(true)}:null,
            scenarioType:"FIXED_DISTRIBUTION"};
          const draw = list => drawPlan(list,items,version);
          const enableLocks = (list,savePreview) => {
            if(plan.covered===remaining && !delta) whatIf.attach(list,{...originalOptions,savePreview},goal.gradeScales);
          };
          draw(items);
          if(!personal.checked) enableLocks(items);
          if (personal.checked) {
            const status = byId("opt-message");
            if (plan.covered !== remaining) {
              status.textContent = "Cần chọn đủ " + remaining + " TC trước khi tối ưu. Giữ bảng cơ bản.";
            } else {
              pendingOptimization = button;
              button.dataset.mode = sourceMode.value;
              status.textContent = "Đang tối ưu phân bổ…";
              const options = {targetGpa:target,totalCredits:credits,mode:sourceMode.value,track:progress?.track,
                rowVersion:data.rowVersion,draft:dirty() ? {rowVersion:data.rowVersion,changes:changes(true)} : null};
              import("../grade-optimization.mjs").then(async m => {
                if (version !== optimizationVersion) return;
                const result = await api("/api/grade-optimization/optimize",{method:"POST",body:m.buildRequest(items,options)});
                if (version !== optimizationVersion) return;
                const list = result.isPersonalized ? m.applyResult(items,result) : items;
                m.summarize(result,items,list);
                if (result.isPersonalized) draw(list);
                enableLocks(list,result.isPersonalized?result.savePreview:null);
              }).catch(error => {
                if (version !== optimizationVersion) return;
                pendingOptimization = null;
                enableLocks(items);
                status.textContent = "Giữ phân bổ cơ bản. " + error.message;
              });
            }
          }
          section.scrollIntoView({block:"nearest"});
        });
        rows.append(el("tr", {}, el("td", {}, button), el("td", {text:gpa(plan.predicted)})));
      }
    }

    const value = (c, field) => (drafts.get(c.simulationCourseId) ?? requestOf(c))[field];

    // Dữ liệu gửi lên API từ một môn đã lưu
    function requestOf(c) {
      return {
        courseName: c.courseName,
        courseCode: c.courseCode,
        credits: c.credits,
        semesterId: c.semesterId,
        componentScore1: c.tP1,
        componentScore2: c.tP2,
        finalExamScore: c.finalExam,
        resultCode: c.resultCode,
        includeInGpa: c.includeInGpa,
      };
    }

    function renderTable(list) {
      const rows = list.filter((c) => !deleted.has(c.simulationCourseId));
      body.replaceChildren(...rows.map(row));
      none.hidden = rows.length > 0;
    }

    function input(c, field, attrs) {
      const node = el("input", {
        ...attrs,
        value: value(c, field) ?? "",
        "aria-label": `${attrs["aria-label"]} ${value(c, "courseName") || "môn mới"}`,
      });
      node.addEventListener("input", () => edit(c, field, node));
      return node;
    }

    function row(c) {
      const id = c.simulationCourseId;
      const isNew = id < 0;
      // Không có cột Học kỳ: môn dự kiến tự gán học kỳ (defaultSemester), GPA mục tiêu tính trên toàn khoá

      // Môn chép từ bảng điểm thật: điểm thật không sửa / xoá được (máy chủ cũng chặn).
      // Đã có kết quả -> khoá cả dòng; đang học -> chỉ thử được điểm còn trống.
      const real = Boolean(c.fromTranscript);
      const lockedAll = Boolean(c.locked);
      const nameCell = el("td", { class: "wrap" });
      if (isNew) {
        nameCell.append(input(c, "courseName", { type: "text", maxLength: 200, placeholder: "Tên môn", "aria-label": "Tên" }));
      } else {
        nameCell.append(el("span", { text: c.courseName }));
        if (lockedAll) nameCell.append(el("span", { class: "cell-sub", text: "Điểm thật, không sửa được" }));
        else if (real) nameCell.append(el("span", { class: "cell-sub", text: "Đang học: thử được điểm còn trống" }));
        else nameCell.append(el("span", { class: "cell-sub", text: "Môn dự kiến" }));
        if (c.attempts > 1) nameCell.append(el("span", { class: "cell-sub", text: `Học ${c.attempts} lần, tính lần mới nhất` }));
      }

      const fixed = (text) => el("span", { class: "cell-fixed", text });
      const scoreInput = (field, label, locked) => el("td", { class: "num" }, locked
        ? fixed(score(value(c, field)))
        : input(c, field, { type: "number", min: 0, max: 10, step: 0.1, inputMode: "decimal", class: "input-score", "aria-label": label }));

      const tr = el("tr", { "data-id": id, class: [isNew ? "is-new" : "", drafts.has(id) ? "is-dirty" : "", lockedAll ? "is-locked" : ""].join(" ").trim() },
        nameCell,
        el("td", { class: "num" }, real
          ? fixed(fmt(c.credits))
          : input(c, "credits", { type: "number", min: 1, max: 15, step: 1, inputMode: "numeric", class: "input-score", "aria-label": "Số tín chỉ" })),
        scoreInput("componentScore1", "TP1", lockedAll || c.lockedTP1),
        scoreInput("componentScore2", "TP2", lockedAll || c.lockedTP2),
        scoreInput("finalExamScore", "Điểm thi", lockedAll),
        el("td", {}, lockedAll
          ? fixed(c.resultCode ?? "")
          : input(c, "resultCode", { type: "text", maxLength: 10, class: "input-code", placeholder: "", spellcheck: false, "aria-label": "Mã kết quả" })),
        el("td", { class: "num", "data-cell": "score" }),
        el("td", { "data-cell": "letter" }),
        el("td", { "data-cell": "status" }),
        el("td", { class: "row-actions" }, real
          ? null
          : el("button", { class: "button button-link danger", type: "button", text: "Xoá", "aria-label": `Xoá ${c.courseName || "môn mới"} khỏi bảng giả lập`, onclick: () => removeRow(c) })));
      fillComputed(tr, c);
      return tr;
    }

    function fillComputed(tr, c) {
      tr.querySelector('[data-cell="score"]').textContent = score(c.courseScore);
      tr.querySelector('[data-cell="letter"]').textContent = c.letterGrade ?? "–";
      tr.querySelector('[data-cell="status"]').replaceChildren(statusBadge(c.status));
      tr.classList.toggle("is-error", c.status === "FAILED" || c.status === "DEBT");
    }

    function updateComputed(c) {
      const tr = body.querySelector(`tr[data-id="${c.simulationCourseId}"]`);
      if (tr) fillComputed(tr, c);
    }

    function edit(c, field, node) {
      const id = c.simulationCourseId;
      const draft = drafts.get(id) ?? requestOf(c);
      let v = node.value;
      if (field === "semesterId") v = Number(v);
      else if (field === "credits" || field.endsWith("Score") || field === "componentScore1" || field === "componentScore2") v = numberOrNull(v);
      else if (field === "resultCode") v = v.trim().toUpperCase() || null;
      draft[field] = Number.isNaN(v) ? null : v;
      drafts.set(id, draft);
      node.closest("tr").classList.add("is-dirty");
      updateButtons();
      schedulePreview();
    }

    function removeRow(c) {
      const id = c.simulationCourseId;
      if (id < 0) drafts.delete(id);
      else {
        drafts.delete(id);
        deleted.add(id);
      }
      body.querySelector(`tr[data-id="${id}"]`)?.remove();
      updateButtons();
      schedulePreview();
    }

    // Học kỳ mặc định của môn dự kiến: học kỳ đang lọc, không thì học kỳ ngay sau học kỳ muộn nhất trong bảng
    function defaultSemester() {
      const order = [...semesters].sort((a, b) => a.academicYear.localeCompare(b.academicYear) || a.termNo - b.termNo);
      if (yearSelect.value && termSelect.value) {
        const picked = order.find((s) => s.academicYear === yearSelect.value && s.termNo === Number(termSelect.value));
        if (picked) return picked.semesterId;
      }
      const used = new Set((data?.courses ?? []).map((c) => c.semesterId));
      const last = order.findLastIndex((s) => used.has(s.semesterId));
      return (order[last + 1] ?? order[last] ?? order.at(-1))?.semesterId;
    }

    function addRow() {
      const id = nextNewId--;
      const course = {
        simulationCourseId: id, courseName: "", courseCode: null, credits: 3,
        semesterId: defaultSemester(),
        tP1: null, tP2: null, finalExam: null, resultCode: null, includeInGpa: true,
        status: "PENDING", attempts: 1,
      };
      drafts.set(id, requestOf(course));
      const tr = row(course);
      body.prepend(tr);
      none.hidden = true;
      tr.querySelector("input")?.focus();
      updateButtons();
    }

    // Xem trước: gửi các thay đổi, máy chủ tính lại (không lưu)
    function schedulePreview() {
      clearTimeout(previewTimer);
      previewTimer = setTimeout(preview, 400);
    }

    async function preview() {
      if (!data) return;
      const ready = changes(true);
      const no = ++request;
      try {
        const result = ready.length === 0
          ? await api(`/api/simulation/dashboard?${filters()}`)
          : await api(`/api/simulation/preview?${filters()}`, { method: "POST", body: { rowVersion: data.rowVersion, changes: ready } });
        if (no !== request) return;
        hideAlert(alertBox);
        show(result, false);
      } catch (error) {
        if (no !== request) return;
        showAlert(alertBox, "error", error.message);
      }
    }

    async function save() {
      clearTimeout(previewTimer);
      hideAlert(alertBox);
      setBusy(saveButton, true, "Đang lưu…");
      try {
        const result = await api("/api/simulation/save", { method: "POST", body: { rowVersion: data.rowVersion, changes: changes() } });
        drafts = new Map();
        deleted = new Set();
        data = result;
        await load();   // tải lại theo bộ lọc đang chọn
        showAlert(alertBox, "success", "Đã lưu bảng giả lập.");
      } catch (error) {
        showAlert(alertBox, "error", error.message);
      } finally {
        setBusy(saveButton, false);
        updateButtons();
      }
    }

    function discard() {
      if (!window.confirm("Bỏ mọi thay đổi chưa lưu?")) return;
      drafts = new Map();
      deleted = new Set();
      hideAlert(alertBox);
      load();
    }

    async function reset() {
      if (!window.confirm("Xoá mọi chỉnh sửa và môn dự kiến, chép lại bảng giả lập từ bảng điểm thật hiện tại? GPA mục tiêu được giữ.")) return;
      try {
        await api("/api/simulation/reset-original", { method: "POST", body: { rowVersion: data.rowVersion, confirmReset: true } });
        drafts = new Map();
        deleted = new Set();
        await load();
        showAlert(alertBox, "success", "Đã chép lại bảng giả lập từ bảng điểm.");
      } catch (error) {
        showAlert(alertBox, "error", error.message);
      }
    }

    async function init() {
      const button = document.getElementById("sim-init");
      setBusy(button, true, "Đang tạo…");
      try {
        const result = await api("/api/simulation/initialize", { method: "POST" });
        await load();
        showAlert(alertBox, "success", result.message);
      } catch (error) {
        showAlert(alertBox, "error", error.message);
      } finally {
        setBusy(button, false);
      }
    }

    goalForm.addEventListener("submit", async (e) => {
      e.preventDefault();
      message.textContent = "";
      if (model && total.valueAsNumber < model.known) { renderPlans(data.goal); return; }
      const target = numberOrNull(goalInput.value);
      if (target === null || Number.isNaN(target) || target < 0 || target > 4) {
        showAlert(alertBox, "error", "GPA mục tiêu phải từ 0 đến 4.");
        return;
      }
      if (dirty()) {
        message.textContent = "Lưu hoặc bỏ các thay đổi trong bảng trước khi đổi mục tiêu.";
        return;
      }
      const button = document.getElementById("goal-save");
      setBusy(button, true, "Đang lưu…");
      try {
        const result = await api("/api/simulation/target", { method: "PUT", body: { targetGpa: target, rowVersion: data.rowVersion } });
        await load();
        message.textContent = result.message || "Đã lưu GPA mục tiêu.";
      } catch (error) {
        message.textContent = error.message;
      } finally {
        setBusy(button, false);
      }
    });

    document.getElementById("sim-init").addEventListener("click", init);
    document.getElementById("sim-add").addEventListener("click", addRow);
    saveButton.addEventListener("click", save);
    discardButton.addEventListener("click", discard);
    document.getElementById("sim-reset").addEventListener("click", reset);

    return { load, dirty };
  })();

  // ===== Khởi động =====

  (async () => {
    try {
      semesters = await api("/api/gpa/semesters");
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
    const years = [...new Set(semesters.map((s) => s.academicYear))].sort().reverse();
    yearSelect.append(...years.map((y) => el("option", { value: y, text: y })));
    await reload();
  })();
}

