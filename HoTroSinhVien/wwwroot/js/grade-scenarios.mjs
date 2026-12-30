import {applyResult} from "./grade-optimization.mjs";

const fmt=(n,d=3)=>n==null?"–":n.toFixed(d);
const tag=(name,text="")=>Object.assign(document.createElement(name),{textContent:text});
export function selections(courses) {
  return courses.map(({courseId,simulationCourseId,replacement})=>({courseId,simulationCourseId,replacement:!!replacement}));
}
export function samePlan(a,b) {
  return a.isFeasible && b.isFeasible && a.courses.length===b.courses.length &&
    a.courses.every((c,i)=>c.suggestedLetterGrade===b.courses[i].suggestedLetterGrade);
}
function comparison(plans) {
  // Lists have already been aligned to the requested identities.
  const table=tag("table");
  table.className="table";
  const row=(values,header=false)=>{
    const tr=table.insertRow();
    for(const v of values) tr.append(tag(header?"th":"td",v??"–"));
    return tr;
  };
  row(["Mã","Tên môn","TC",...plans.map(s=>s.displayName),"Lý do thay đổi"],true);
  const available=plans.find(s=>s.isFeasible);
  available.courses.forEach((c,i)=>{
    const cells=plans.map(s=>s.courses[i]);
    const changes=cells.filter(x=>x && x.suggestedLetterGrade!==c.suggestedLetterGrade);
    const tr=row([c.courseCode,c.courseName,c.credits,...cells.map(x=>x?.suggestedLetterGrade),
      [...new Set(changes.map(x=>x.explanation))].join(" ")]);
    tr.classList.toggle("changed-grade",!!changes.length);
  });
  const summary=(title,fn)=>row(["",title,"",...plans.map(s=>s.isFeasible?fn(s):null),""]);
  summary("GPA dự kiến",s=>fmt(s.predictedGpa,6));
  summary("Dự phòng",s=>fmt(s.gpaBuffer,6));
  summary("Tổng nỗ lực",s=>fmt(s.totalEstimatedEffort));
  for(const g of available.gradeDistribution)
    summary("Số môn "+g.letterGrade,s=>s.gradeDistribution.find(x=>x.letterGrade===g.letterGrade).courseCount);
  summary("Môn tăng so với tối ưu sức lực",s=>plans[0].isFeasible?
    s.courses.filter((c,i)=>c.suggestedGradePoint>plans[0].courses[i].suggestedGradePoint).length:null);
  summary("Môn cần tăng so với dự kiến",s=>s.courses.filter(c=>c.requiredImprovement>0).length);
  summary("Môn chưa đủ dữ liệu",s=>s.courses.filter(c=>c.confidenceLevel!=="SUFFICIENT").length);
  return table;
}

export function setupScenarios(api,id,refresh,draw) {
  const panel=id("ai"), cards=id("strategies"), generate=id("generate"), message=id("feedback");
  const margin=id("margin"), mode=id("source"), compare=id("three"), matrix=id("matrix");
  let version=0, settings, context;
  function clear(){
    version++;
    context=null;
    cards.replaceChildren();
    matrix.replaceChildren();
    compare.hidden=matrix.hidden=generate.disabled=true;
    message.textContent=id("limits").textContent="";
    if(!panel.hidden) id("course-detail").hidden=true;
  }
  for(const name of ["manual","auto"]) id(name).onclick=async()=>{
    if(id(name).getAttribute("aria-pressed")==="true" && (settings||name==="manual")) return;
    panel.hidden=name==="manual";
    for(const k of ["manual","auto"]) id(k).setAttribute("aria-pressed",String(k===name));
    refresh();
    if(panel.hidden||settings) return;
    try {
      settings=await api("/api/grade-optimization/scenario-options");
      margin.replaceChildren(...[settings.defaultMargin,settings.alternateMargin].map(v=>new Option("+"+fmt(v,2),v)));
      if(!panel.hidden) refresh();
    } catch(e){message.textContent="Chưa tải được cấu hình. Chọn lại tab để thử lại. "+e.message;}
  };
  mode.onchange=margin.onchange=refresh;
  compare.onclick=()=>{matrix.hidden=!matrix.hidden;};
  function prepare(active,scales,options){
    if(!settings) return;
    context={active,options};
    const max=Math.max(...scales.filter(g=>g.isPassed).map(g=>g.gradePoint));
    id("limits").textContent="Điểm sàn "+settings.gradeFloor+" · GPA tối đa "+
      fmt((active.points+active.listed*max)/options.totalCredits,6)+" · Nỗ lực là chỉ số ước tính, không tính bằng giờ.";
    generate.disabled=false;
  }
  generate.onclick=async()=>{
    if(!context||generate.disabled) return;
    cards.replaceChildren();
    id("study").hidden=true;
    compare.hidden=matrix.hidden=id("course-detail").hidden=true;
    generate.disabled=true;
    const current=version,{active,options}=context;
    message.textContent="Đang tính ba kế hoạch…";
    try {
      const result=await api("/api/grade-optimization/scenarios",{method:"POST",body:{
        ...options,courses:selections(active.courses),mode:mode.value,safetyMargin:Number(margin.value)}});
      if(current!==version) return;
      const notes=[...result.warnings];
      if(mode.value==="INCLUDE_PROPOSED" && !notes.some(note=>note.includes("trọng số đề xuất"))) notes.push("Kết quả tham khảo có thể dùng trọng số chưa xác minh.");
      const plans=result.scenarios.map(s=>{
        if(!s.isFeasible) return s;
        const list=applyResult(active.courses.map(course=>({course,grade:{}})),s);
        return {...s,list,courses:list.map(x=>x.detail)};
      });
      for(const [i,s] of plans.entries()) {
        const card=tag("article");
        cards.append(card);
        card.append(tag("strong",s.displayName),tag("small",s.solverStatus+" · Mục tiêu "+fmt(s.effectiveTargetGpa,2)));
        if(s.prioritySkills.length) card.append(tag("span",s.prioritySkills.map(k=>k.skillName).join(", ")));
        for(const warning of s.warnings) card.append(tag("small",warning));
        if(!s.isFeasible) continue;
        const duplicate=plans.slice(0,i).find(p=>samePlan(p,s));
        if(duplicate) card.append(tag("small","Trùng kế hoạch "+duplicate.displayName));
        card.append(tag("strong","GPA "+fmt(s.predictedGpa,6)+" · Dự phòng "+fmt(s.gpaBuffer,5)),
          tag("span","Nỗ lực "+fmt(s.totalEstimatedEffort)),
          tag("span",s.gradeDistribution.map(g=>g.letterGrade+" "+g.credits+" TC").join(" · ")),
          tag("small",s.personalizedCourseCount+" môn cá nhân hóa · "+s.fallbackCourseCount+" môn dùng chi phí dự phòng"));
        if(i && s.effortDifference!=null) card.append(tag("small","Chênh lệch nỗ lực "+fmt(s.effortDifference)+
          (s.effortDifferencePercent==null?"":" ("+fmt(s.effortDifferencePercent,2)+"%)")));
        if(i===2) card.append(tag("span",s.improvedCourseCount+" môn ưu tiên được nâng mục tiêu"));
        const button=tag("button","Xem kế hoạch");
        button.type="button";
        button.className="button button-secondary";
        button.onclick=()=>{
          for(const other of cards.children) {
            other.classList.toggle("active",other===card);
            other.querySelector("button")?.setAttribute("aria-pressed",String(other===card));
          }
          id("course-detail").hidden=false;
          id("course-summary").textContent=s.displayName+" · "+s.courses.length+" môn · "+result.remainingCredits+" TC";
          draw(s.list,{...options,scenarioType:s.scenarioType,safetyMargin:s.safetyMargin,
            savePreview:s.savePreview,mode:mode.value,minimumGrade:result.minimumGrade});
        };
        card.append(button);
      }
      message.textContent=notes.join(" ");
      if(plans.some(s=>s.isFeasible)) {
        matrix.replaceChildren(comparison(plans));
        compare.hidden=false;
        const recommended=cards.querySelector("button");
        recommended.textContent="Gợi ý đầu tiên · Xem kế hoạch";
        recommended.click();
      }
      generate.disabled=plans.every(s=>s.isOptimal);
    } catch(e) {
      if(current===version) {
        message.textContent=e.message;
        generate.disabled=false;
      }
    }
  };
  return {clear,prepare};
}
