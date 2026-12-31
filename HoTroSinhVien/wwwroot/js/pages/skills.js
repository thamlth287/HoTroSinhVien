import { api, requireLogin, session } from "../api.js";
import { initAppShell } from "../app-shell.js";
import { hideAlert, showAlert } from "../ui.js";
import { radarChart } from "../charts.js";

const byId = id => document.getElementById(id);
const number = value => value == null ? "–" : value.toLocaleString("vi-VN", {maximumFractionDigits:2});
const directions = { IMPROVING:"Tăng", DECLINING:"Giảm", STABLE:"Ổn định", INSUFFICIENT_DATA:"Chưa đủ kỳ" };

function element(tag, text, className) {
  const node = document.createElement(tag);
  if (text != null) node.textContent = text;
  if (className) node.className = className;
  return node;
}

function row(values) {
  const tr = element("tr");
  for (const value of values) {
    const td = element("td");
    td.append(value ?? "–");
    tr.append(td);
  }
  return tr;
}

function details(skill) {
  byId("evidence-title").textContent = skill.skillName;
  byId("terms").textContent = skill.trend.terms.map(t => t.semester + " · " + number(t.score100) + "/100").join("   →   ");
  byId("volume").textContent = number(skill.weightedCredits) + " TC có trọng số · Trung bình hệ 4 " + number(skill.averageGrade4);
  byId("courses").replaceChildren(...skill.evidence.map(c => row([
    c.code, c.name, c.semester, c.credits, number(c.grade4), number(c.weight*100) + "%",
    number(c.contribution / skill.weightedCredits), c.isVerified ? "Đã xác minh" : "Đề xuất"
  ])));
  byId("evidence").showModal();
}

function ranking(id, list, message) {
  const box = byId(id);
  box.replaceChildren();
  if (!list.length) box.textContent = message;
  for (const skill of list) {
    const line = element("div", null, "skill-rank");
    const name = element("div", skill.skillName);
    name.append(element("small", skill.courseCount + " môn · " + directions[skill.direction], "hint"));
    line.append(name, element("strong",number(skill.score100)));
    box.append(line);
  }
}

function survey(profile) {
  const box = byId("interest-survey");
  box.hidden = !profile.survey?.recommended || !profile.skills.length;
  const output = byId("interest-result");
  output.replaceChildren();
  byId("interest-questions").replaceChildren();
  if (box.hidden) return;
  const form = byId("interest-form");
  const questions = [
    "Bạn thích tự tìm hiểu lĩnh vực nào nhất?",
    "Bạn muốn luyện kỹ năng nào trong học kỳ tới?",
    "Khi làm việc nhóm, bạn muốn phụ trách lĩnh vực nào?",
    "Bạn muốn chọn chủ đề nào cho đồ án cá nhân?",
    "Bạn muốn dùng kỹ năng nào trong công việc sau này?"
  ];
  const answers = questions.map((question,i) => {
    const select = element("select");
    select.required = true;
    select.append(new Option("Chọn nhóm kỹ năng",""));
    for (const s of profile.skills) select.append(new Option(s.skillName,s.skillId));
    const label = element("label", (i+1)+". "+question, "field");
    label.append(select);
    byId("interest-questions").append(label);
    return select;
  });
  form.onreset = form.onchange = () => output.replaceChildren();
  form.onsubmit = event => {
    event.preventDefault();
    const interests = profile.skills.map(s => ({
      ...s, weight: answers.filter(a => Number(a.value) === s.skillId).length / answers.length
    })).filter(s => s.weight).sort((a,b) => b.weight - a.weight);
    output.replaceChildren(element("h3","Nhóm kỹ năng bạn quan tâm"));
    for (const s of interests) {
      const line = element("div",null,"skill-rank");
      const name = element("div",s.skillName);
      name.append(element("small",s.courseCount ? "Đã có dẫn chứng từ "+s.courseCount+" môn" :
        "Chưa có điểm học tập để đối chiếu","hint"));
      line.append(name,element("strong",number(s.weight*100)+"%"));
      output.append(line);
    }
  };
}

function render(profile, reference) {
  survey(profile);
  byId("mode-title").textContent = reference ? "Kết quả tham khảo" : "Kết quả từ trọng số đã xác minh";
  byId("warnings").textContent = profile.warnings.join(" ");
  byId("summary").replaceChildren(...[
    ["GPA hiện tại",number(profile.currentGpa)],
    ["Môn đã phân tích",profile.analyzedCourseCount],
    ["Tín chỉ đã phân tích",profile.analyzedCredits,profile.specializedCredits + " TC chuyên ngành"],
    ["Độ bao phủ",profile.coverageRate == null ? "–" : number(profile.coverageRate)+"%",
      profile.mappedCourseCount + "/" + (profile.mappedCourseCount+profile.unmappedCourseCount) + " môn đủ điều kiện"]
  ].map(([label,value,sub]) => {
    const card = element("div",null,"stat-card");
    card.append(element("p",label,"stat-label"),element("p",value,"stat-value"));
    if (sub) card.append(element("p",sub,"stat-sub"));
    return card;
  }));
  radarChart(byId("radar"),profile.skills);
  ranking("strengths",profile.topStrengths,"Chưa đủ dẫn chứng để xếp hạng.");
  ranking("improve",profile.improvementAreas,profile.isColdStart ?
    "Cần thêm dữ liệu chuyên ngành để nhận xét." : "Chưa có thêm nhóm đủ dẫn chứng ngoài các thế mạnh.");
  byId("skills").replaceChildren(...profile.skills.map((s,i) => {
    const button = element("button","Chi tiết","button button-secondary");
    button.disabled = !s.courseCount;
    button.addEventListener("click",()=>details(s));
    const change = s.trend.change;
    const trend = directions[s.trend.direction] + (change == null ? "" :
      " (" + (change>0 ? "+" : "") + number(change) + " điểm %)");
    const confidence = !s.courseCount ? "Chưa có dữ liệu" : !s.isVerified ? "Tham khảo" :
      profile.isColdStart || s.status === "LIMITED" ? "Hạn chế" : "Đủ dẫn chứng";
    return row([i+1,s.skillName,number(s.score100),s.courseCount,s.credits,trend,confidence,button]);
  }));
  byId("unmapped").replaceChildren(...profile.unmappedCourses.map(c =>
    element("li",[c.code,c.name,c.credits+" TC"].filter(Boolean).join(" · "))));
  if (!profile.unmappedCourses.length) byId("unmapped").append(element("li","Không có môn chờ ánh xạ."));
}

async function start() {
  try {
    const profile = await api("/api/academic-intelligence/skills/profile");
    const mode = byId("mode");
    byId("mode-label").hidden = !profile.reference;
    mode.value = profile.reference && !profile.mappedCourseCount ? "reference" : "verified";
    function refresh() {
      const reference = mode.value === "reference";
      render(reference ? profile.reference : profile, reference);
    }
    mode.addEventListener("change",refresh);
    refresh();
    hideAlert(byId("alert"));
    byId("analysis").hidden = false;
    import("../affinity.js").then(m => m.initAffinity()).catch(() => {
      byId("fit-status").textContent = "Không tải được phân tích môn học.";
    });
  } catch (error) {
    showAlert(byId("alert"),"error",error.message);
  }
}

if (requireLogin()) {
  if (session.user?.role !== "STUDENT") location.replace("/home.html");
  else {
    initAppShell();
    const planner = byId("gpa-plan");
    planner.addEventListener("toggle", async () => {
      if (!planner.open || planner.dataset.loaded) return;
      planner.dataset.loaded = "true";
      try {
        const module = await import("./skills-plan.js");
        await module.initPlan();
      } catch (error) {
        delete planner.dataset.loaded;
        byId("current").textContent = error.message + " Đóng và mở lại để thử lại.";
      }
    });
    if (location.hash === "#gpa-plan") planner.open = true;
    start();
  }
}
