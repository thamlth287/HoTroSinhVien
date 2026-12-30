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

function render(profile, reference) {
  byId("mode-title").textContent = reference ? "Kết quả tham khảo" : "Kết quả từ trọng số đã xác minh";
  byId("warnings").textContent = profile.warnings.join(" ");
  const c=profile.coverage;
  const ratio=(n,total)=>total ? number(Math.floor(n*1000/total)/10)+"%" : "–";
  byId("summary").replaceChildren(...[
    ["GPA hiện tại",number(profile.currentGpa)],
    ...(c?.hasProgram ? [
      ["Môn có kết quả",ratio(c.gradedCourses,c.totalCourses),
        c.gradedCourses+"/"+c.totalCourses+" môn"+(c.estimatedCourseCount?" (ước tính)":"")],
      ["Tín chỉ có kết quả",ratio(c.gradedCredits,c.totalCredits),
        c.gradedCredits+"/"+c.totalCredits+" TC toàn ngành"]
    ] : []),

  ].map(([label,value,sub]) => {
    const card = element("div",null,"stat-card");
    card.append(element("p",label,"stat-label"),element("p",value,"stat-value"));
    if (sub) card.append(element("p",sub,"stat-sub"));
    return card;
  }));
  const insight=byId("coach-insight");
  const status=c?.ready ? "Đánh giá tổng quan · Đã đạt mốc 30%" : "Nhận xét sơ bộ";
  insight.replaceChildren(element("strong",status));
  if(c?.hasProgram) {
    insight.append(element("span",c.overview));
    if(!c.ready) {
      const remaining=[];
      if(c.totalCourses) remaining.push((Math.ceil(c.totalCourses*3/10)-c.gradedCourses)+" môn");
      if(c.totalCredits) remaining.push((Math.ceil(c.totalCredits*3/10)-c.gradedCredits)+" tín chỉ");
      insight.append(element("span"," Cần thêm kết quả của "+remaining.join(" hoặc ")+" để đạt mốc 30%."));
    }
  } else {
    const link=element("a","Chọn chương trình đào tạo để tính tiến độ toàn ngành.");
    link.href="/gpa/progress.html";
    insight.append(link);
  }
  radarChart(byId("radar"),profile.skills);
  ranking("strengths",profile.topStrengths,"Chưa đủ dẫn chứng để xếp hạng.");
  ranking("improve",profile.improvementAreas,profile.isColdStart ?
    "Cần thêm kết quả học tập để so sánh các nhóm." : "Chưa có thêm nhóm đủ dẫn chứng ngoài các thế mạnh.");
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

function renderCurriculum(data) {
  const groups=data?.groups??[], courses=data?.remaining??[];
  const filter=byId("subject-filter"), term=byId("term-filter"), search=byId("subject-query");
  byId("group-summary").textContent=groups.length?data.summary:"Chọn chương trình đào tạo để xem phân tích theo môn.";
  filter.replaceChildren(new Option("Tất cả nhóm",""),...groups.map(g=>new Option(g.name,g.name)));
  term.replaceChildren(new Option("Tất cả kỳ",""),...[...new Set(courses.map(c=>c.semester))]
    .sort((a,b)=>a-b).map(n=>new Option("Kỳ "+n,n)));
  function update(){
    const list=courses.filter(c=>(!filter.value||c.group===filter.value) &&
      (!term.value||String(c.semester)===term.value) && c.name.toLowerCase().includes(search.value.trim().toLowerCase()));
    byId("remaining-count").textContent=list.length ?
      list.length+" / "+courses.length+" học phần và lựa chọn · Ưu tiên môn đang học hoặc trượt, sau đó theo kỳ." :
      courses.length?"Không có môn khớp bộ lọc.":"Không có môn còn lại trong phạm vi đã chọn.";
    byId("subject-list").replaceChildren(...list.map(c=>{
      const line=element("article",null,"subject-line"), left=element("div"), right=element("div");
      line.dataset.urgent=String(c.priority>=50);
      left.append(element("h3",c.name),element("p","Kỳ "+c.semester+" · "+(c.credits??"–")+" TC · "+c.group),
        element("small",c.kind),element("p","Nền tảng "+(c.estimate==null?"chưa rõ":number(c.estimate)+"/4")+
          " · Mục tiêu "+(c.goal??"chưa xác định")));
      right.append(element("strong",c.action),element("p",c.reason),element("p",c.method));
      line.append(left,right);
      return line;
    }));
  }
  function choose(group){
    filter.value=group; term.value=search.value=""; update();
  }
  byId("group-cards").replaceChildren(...groups.map(g=>{
    const card=element("article"), n=g.evidence.length;
    card.append(element("h3",g.name),element("strong",g.average==null?"Chưa xếp mức":number(g.average)+"/4"));
    if(g.average!=null) card.append(Object.assign(element("progress"),{max:4,value:g.average}));
    const label=g.average==null?"Chưa đủ căn cứ":n<2?"Tham khảo từ một môn":
      g.average>=3.2?"Thế mạnh":g.average>=2.5?"Có nền tảng":"Cần củng cố";
    card.append(element("span",label+" · "+g.credits+" TC"));
    if(n){
      const d=element("details");
      d.append(element("summary","Xem "+n+" môn đã có điểm"));
      for(const e of g.evidence) d.append(element("p",e.name+" · "+e.credits+" TC · "+number(e.grade4)+"/4"));
      card.append(d);
    }
    const count=courses.filter(c=>c.group===g.name).length;
    const button=element("button",count?"Xem "+count+" môn còn lại":"Đã hết môn trong nhóm","button button-secondary");
    button.disabled=!count;
    button.onclick=()=>{choose(g.name);byId("remaining-title").scrollIntoView({block:"center"})};
    card.append(button);
    return card;
  }));
  filter.onchange=term.onchange=search.oninput=update;
  byId("clear-filter").onclick=()=>choose("");
  update();
}

async function start() {
  try {
    const profile = await api("/api/academic-intelligence/profile");
    renderCurriculum(profile.curriculum);
    const mode = byId("mode");
    byId("mode-label").hidden = !profile.reference;
    mode.value = profile.reference && !profile.mappedCourseCount ? "reference" : "verified";
    function refresh() {
      const reference = mode.value === "reference";
      render(reference ? profile.reference : profile, reference);
    }
    mode.addEventListener("change",refresh);
    refresh();
    byId("technical").addEventListener("toggle",()=>{
      if(byId("technical").open) refresh();
    });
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
    start();
  }
}
