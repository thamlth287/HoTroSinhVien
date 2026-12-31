import { api } from "./api.js";
import { effortFor, category, visibleCourses } from "./affinity-model.mjs";

const id = key => document.getElementById(key);
const number = x => x == null ? "–" : x.toLocaleString("vi-VN",{maximumFractionDigits:3});
const percent = x => x == null ? "–" : number(100*x) + "%";
const labels = { NO_MAPPING:"Chưa ánh xạ", NO_DATA:"Chưa có dữ liệu", INSUFFICIENT_DATA:"Chưa đủ dữ liệu",
  LIMITED:"Hạn chế", SUFFICIENT:"Đủ dữ liệu" };
const confidence = c => labels[c.confidenceLevel] + (c.isVerified === false ? " · tham khảo" : "");
const cache = new Map();
function load(mode, track, skillsOnly = false) {
  const key = (skillsOnly ? "/skills?" : "?") + new URLSearchParams({mode,track}).toString();
  if (!cache.has(key)) cache.set(key,api("/api/academic-intelligence/affinities" + key)
    .catch(error => { cache.delete(key); throw error; }));
  return cache.get(key);
}
function node(tag, text, cls) {
  const e = document.createElement(tag);
  if (text != null) e.textContent = text;
  if (cls) e.className = cls;
  return e;
}
function cells(tr, values, tag="td") {
  for (const value of values) {
    const cell = node(tag);
    cell.append(value ?? "–");
    tr.append(cell);
  }
  return tr;
}
function table(headers, rows) {
  const wrap = node("div",null,"table-wrap");
  const t = node("table",null,"table");
  cells(t.createTHead().insertRow(),headers,"th");
  const body = t.createTBody();
  for (const values of rows) cells(body.insertRow(),values);
  wrap.append(t);
  return wrap;
}
function reason(c) {
  const b = node("button","Chi tiết","button button-secondary");
  b.type = "button";
  b.onclick = () => {
    const dialog = node("dialog",null,"affinity-dialog");
    dialog.setAttribute("aria-label",c.courseName);
    const close = node("button","Đóng","button button-secondary");
    close.onclick = () => dialog.close();
    dialog.onclose = () => dialog.remove();
    dialog.append(close,node("h2",[c.courseCode,c.courseName].filter(Boolean).join(" · ")),
      node("p",confidence(c) + " · Bao phủ " + percent(c.skillCoverage) + " · " + c.evidenceCount + " môn · " + c.evidenceCredits + " TC"),
      ...c.warnings.map(w => node("p",w,"affinity-warning")),
      node("p",c.affinityScore==null && c.expectedGrade!=null ? "Ước lượng tham khảo từ điểm các môn cùng nhóm, tính theo tín chỉ." : "Độ tương thích " + percent(c.affinityScore) + " đo hướng của hai vector kỹ năng, không phải xác suất đạt điểm cao. Điểm dự kiến bằng 4 lần trung bình năng lực theo trọng số đã có dữ liệu. Đây là ước lượng theo công thức, chưa qua huấn luyện."),
      table(["Kỹ năng","Trọng số","Năng lực","Đóng góp hệ 4","Nguồn"],c.skillContributions.map(x =>
        [x.skill.skillName,percent(x.weight),percent(x.skill.score),number(x.gradeContribution),x.isVerified?"Đã xác minh":"Đề xuất"])),
      node("h3","Môn dẫn chứng"),table(["Mã","Môn","Học kỳ","TC","Hệ 4"],c.evidenceCourses.map(e =>
        [e.code,e.name,e.semester,e.credits,number(e.grade4)])),
      node("h3","Nỗ lực theo điểm mục tiêu"),
      node("p","Điểm dự kiến " + number(c.expectedGrade) + ". Nỗ lực bằng phần điểm cần tăng nhân với hệ số " + number(c.effortCost) + ". Chỉ số này không đo số giờ học."),
      table(["Điểm chữ","Hệ 4","Tối thiểu hệ 10","Cần tăng","Nỗ lực"],c.gradeEffortOptions.map(g =>
        [g.letterGrade,number(g.gradePoint),number(g.minimumScore10),number(g.requiredImprovement),number(g.estimatedEffort)])));
    document.body.append(dialog);
    dialog.showModal();
  };
  return b;
}

export function initAffinity() {
  const status = id("fit-status"), body = id("fit-body");
  let courses = [], request = 0;
  function render() {
    const list = visibleCourses(courses,id("fit-filter").value,id("fit-sort").value);
    body.replaceChildren(...list.map((c,i) => cells(node("tr"),[i+1,c.courseCode,c.courseName,c.semesterOrder,
      c.credits,percent(c.affinityScore),percent(c.skillFitScore),number(c.expectedGrade),c.expectedLetterGrade,
      number(c.effortCost),confidence(c),reason(c)])));
    status.textContent = courses.length ? "Đã đánh giá " + courses.length + " môn · " +
      ["SUFFICIENT","MISSING","NO_MAPPING"].map((key,i) => ["Đủ dữ liệu","Thiếu dữ liệu","Chưa ánh xạ"][i] +
        " " + courses.filter(c => category(c) === key).length).join(" · ") + " · Đang xem " + list.length :
      "Không có môn phù hợp. Kiểm tra chương trình ở trang Tiến độ học tập.";
  }
  async function refresh() {
    const current = ++request;
    courses = [];
    body.replaceChildren();
    status.textContent = "Đang đánh giá…";
    try {
      const data = await load(id("fit-mode").value,id("fit-track").value,true);
      if (current !== request) return;
      courses = data;
      render();
    } catch {
      if (current === request) status.textContent = "Không tải được phân tích. Hãy thử lại.";
    }
  }
  id("fit-sort").onchange = id("fit-filter").onchange = render;
  id("fit-mode").onchange = id("fit-track").onchange = refresh;
  refresh();
}

let version = 0;
export async function extendPlan(items, track, scenario=false) {
  const current = ++version;
  const toggle = id("goal-analysis"), mode = id("goal-mode"), status = id("goal-analysis-status");
  toggle.onchange = () => extendPlan(items,track,scenario);
  const body = id("goal-course-rows"), head = body.closest("table").tHead.rows[0];
  for (const row of [head,...body.rows]) while (row.cells.length > 9) row.deleteCell(-1);
  mode.hidden = !toggle.checked && !id("goal-personal").checked;
  status.textContent = "";
  if (!toggle.checked) return;
  if (scenario) {
    cells(head,["Phù hợp","Dự kiến","Cần tăng","Nỗ lực","Độ tin cậy","Lý do"],"th");
    items.forEach(({detail:c},i) => cells(body.rows[i],[percent(c.skillFitScore),number(c.expectedGrade),
      number(c.requiredImprovement),number(c.estimatedEffort),c.confidenceLevel,c.explanation]));
    status.textContent = "Nỗ lực ước tính theo kỹ năng, không quy đổi thành giờ.";
    return;
  }
  status.textContent = "Đang đánh giá…";
  try {
    const data = await load(mode.value,track || "");
    if (current !== version) return;
    const map = new Map(data.map(c => [c.courseId,c]));
    cells(head,["Phù hợp","Dự kiến","Cần tăng","Nỗ lực","Độ tin cậy","Lý do"],"th");
    items.forEach(({course,grade},i) => {
      const c = map.get(course.courseId);
      const {gap,effort} = effortFor(c,grade?.gradePoint);
      cells(body.rows[i], [percent(c?.skillFitScore),number(c?.expectedGrade),number(gap),number(effort),
        c ? confidence(c) : "Ngoài phạm vi đánh giá",c ? reason(c) : "–"]);
    });
    status.textContent = "Ước lượng theo kỹ năng. Nỗ lực không tính bằng giờ. Phương án điểm giữ nguyên.";
  } catch {
    if (current === version) status.textContent = "Không tải được phân tích. Kế hoạch điểm vẫn dùng được.";
  }
}
