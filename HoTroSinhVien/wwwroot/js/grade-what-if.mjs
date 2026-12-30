import { study } from "./study-coach.mjs";
import {buildRequest} from "./grade-optimization.mjs";

const key=c=>[c.courseId??"",c.simulationCourseId??""].join(":");
const fmt=(n,d=4)=>n==null?"–":n.toFixed(d);
const label=(name,text)=>Object.assign(document.createElement(name),{textContent:text});
export const delayMs=400;

export function originalRequest(items,options) {
  const request=buildRequest(items,options);
  const fixed=options.scenarioType==="FIXED_DISTRIBUTION";
  if(!fixed) delete request.gradeDistribution;
  return structuredClone({...request,adjustmentMode:fixed?"KEEP_DISTRIBUTION":"REBALANCE"});
}

export function whatIfRequest(original,locks,adjustmentMode) {
  const lockedGrades=[];
  for(const course of original.courses) {
    const letterGrade=locks.get(key(course));
    if(letterGrade!=null) lockedGrades.push({courseId:course.courseId,simulationCourseId:course.simulationCourseId,letterGrade});
  }
  if(lockedGrades.length!==locks.size) throw Error("Khóa ngoài phạm vi kế hoạch.");
  return {...original,adjustmentMode,lockedGrades};
}

// A single generation covers pending timers, HTTP requests and switching to another plan.
export function latestOnly(){
  let version=0,timer;
  function clear(){version++;clearTimeout(timer);}
  function schedule(callback,delay) {
    clear();
    const ticket=version;
    timer=setTimeout(()=>callback(()=>ticket===version),delay);
  }
  return {clear,schedule};
}
const statuses={
  GPA_UNREACHABLE:"Không thể đạt GPA mục tiêu.",
  SAFETY_MARGIN_UNREACHABLE:"Cận trên cho phép đạt GPA gốc nhưng không đủ biên an toàn.",
  DISTRIBUTION_CONFLICT:"Xung đột phân bổ tín chỉ.",
  INVALID_LOCK:"Khóa không hợp lệ.",
  ALL_COURSES_LOCKED:"Đã khóa tất cả môn và đạt mục tiêu.",
  INFEASIBLE:"Không có tổ hợp điểm thỏa mãn.",
  ORIGINAL_PLAN:"Đang giữ kế hoạch gốc.",
  NO_IMPROVEMENT:"Chỉ có kế hoạch cơ sở sau khóa.",
  OK:"Đã cân đối kế hoạch."
};
export function setupWhatIf(api,id,retakes,plans){
  const toggle=id("what"),panel=id("what-panel"),live=id("live"),adjust=id("adjust");
  const status=id("what-status"),body=id("what-rows"),summary=id("what-summary"),compare=id("before-after");
  const locks=new Map(), queue=latestOnly();
  let original,items,scales,plan,controls=[],floor,scopeVersion=0;
  let originalPreview;
  function initial(){
    plans.select(originalPreview,original.adjustmentMode==="KEEP_DISTRIBUTION"?original:null);
  }
  function invalidate(){
    plans.select(null);
    retakes.clear();
    queue.clear();
    plan=null;
    if(toggle.checked) study(id("study"),[]);
    compare.hidden=id("differences").disabled=true;
    compare.replaceChildren();
    summary.replaceChildren();
    status.textContent="";
    for(const {after,delta,reason,row} of controls){
      after.textContent=delta.textContent="–";
      reason.textContent="";
      row.classList.remove("adjusted");
    }
  }
  function visibility(){
    panel.hidden=!toggle.checked;
    if(toggle.checked) id("compare").disabled=true;
    else id("compare").disabled=false;
    id("course-table-wrap").hidden=toggle.checked;
    id("analysis").closest(".affinity-tools").hidden=toggle.checked;
  }
  function clear(){
    scopeVersion++;
    invalidate();
    locks.clear();
    controls=[];
    body.replaceChildren();
    original=null;
    toggle.checked=false;
    id("what-switch").hidden=true;
    visibility();
  }
  function attach(list,options,grades){
    clear();
    items=list.filter(x=>x.grade);
    if(!items.length || items.length>80) return;
    const {savePreview,...scope}=options;
    originalPreview=savePreview;
    original=originalRequest(items,scope);
    if(savePreview)original.originalTicket=savePreview.ticket;
    initial();
    scales=grades.filter(g=>g.isPassed);
    floor=options.minimumGrade;
    adjust.value=original.adjustmentMode;
    adjust.disabled=options.scenarioType!=="FIXED_DISTRIBUTION";
    live.checked=true;
    id("what-switch").hidden=false;
    retakes.offer(original,items,true);
  }
  function paint(r){
    if(r.courses.length!==items.length || r.courses.some((c,i)=>key(c)!==key(items[i].course)))
      throw Error("Phạm vi đã thay đổi. Hãy tạo lại kế hoạch.");
    plan=r;
    if(r.isFeasible) study(id("study"),items.map((item,i)=>({...item,
      grade:scales.find(g=>g.letterGrade===r.courses[i].newLetterGrade)})));
    plans.select(r.savePreview);
    if(adjust.value==="REBALANCE" && (r.isFeasible ||
        ["GPA_UNREACHABLE","SAFETY_MARGIN_UNREACHABLE"].includes(r.businessStatus))){
      retakes.offer(whatIfRequest(original,locks,adjust.value),r.courses,r.isFeasible);
    }
    const info=[["GPA gốc",fmt(r.originalGpa,6)],["GPA sau",fmt(r.newGpa,6)],
      ["Mục tiêu",fmt(r.effectiveTargetGpa,2)],["GPA tối đa",fmt(r.maxAchievableGpa,6)],
      ["Đã khóa",r.lockedCourseCount+" môn · "+r.lockedCredits+" TC"],["Chưa khóa",r.unlockedCredits+" TC"],
      ["Trung bình cần đạt",fmt(r.requiredAverageUnlocked)],["Môn cần nâng",r.isFeasible?r.increasedCourseCount:"–"],
      ["Nỗ lực gốc",fmt(r.originalEstimatedEffort)],["Nỗ lực sau",fmt(r.newEstimatedEffort)],
      ["Chênh lệch nỗ lực",fmt(r.effortDifference)]];
    const messages=[(statuses[r.businessStatus]??r.businessStatus)+(r.solverStatus==="NOT_RUN"?"":" · "+r.solverStatus),...r.warnings,...r.suggestions];
    if(r.missingWeightedPoints>0) {
      info.push(["Thiếu GPA",fmt(r.missingWeightedPoints/r.bounds.totalCredits,6)],["Thiếu điểm trọng số",fmt(r.missingWeightedPoints)]);
      messages.push("Mức tăng GPA tối đa theo lý thuyết khi nâng từng môn khóa lên mức cao nhất",
        ...r.courses.filter(c=>c.potentialGpaGain>0).map(c=>c.courseName+" +"+fmt(c.potentialGpaGain,6)));
    }
    if(r.businessStatus==="INVALID_LOCK") info.splice(4);
    if(floor!=null) messages.push("Điểm sàn "+floor+". Các điểm dưới sàn không được phép khóa.");
    status.textContent=messages.join("\n");
    for(const [name,value] of info){
      const tile=label("div",name);
      tile.append(label("strong",value));
      summary.append(tile);
    }
    r.courses.forEach((c,i)=>{
      const {after,delta,reason,row}=controls[i];
      after.textContent=c.newLetterGrade??"–";
      delta.textContent=(c.isWhatIfLocked?"🔒 ":"")+(c.gradeDifference==null?"–":c.gradeDifference===0?"= 0":
        (c.gradeDifference>0?"↑ +":"↓ ")+fmt(c.gradeDifference,2));
      reason.textContent=c.changeReason;
      row.classList.toggle("adjusted",!!c.gradeDifference);
    });
    id("differences").disabled=!r.isFeasible;
  }
  function update(force=false,immediate=false){
    const start=performance.now();
    invalidate();
    id("recalc").hidden=live.checked;
    if(!force&&!live.checked){status.textContent="Chưa tính lại. Nhấn Tính lại kế hoạch để áp dụng khóa.";return;}
    status.textContent="Đang cân đối điểm…";
    queue.schedule(async current=>{
      try{
        const request=whatIfRequest(original,locks,adjust.value);
        const r=await api("/api/grade-optimization/what-if",{method:"POST",body:request});
        if(!current()) return;
        paint(r);
        requestAnimationFrame(()=>requestAnimationFrame(()=>{
          if(current()) status.append(label("small"," · Cập nhật sau "+Math.round(performance.now()-start)+" ms"));
        }));
      }catch(e){if(current()) status.textContent=e.message;}
    },immediate?0:delayMs);
  }
  function render(){
    body.replaceChildren();
    controls=items.map(({course:c,grade:g})=>{
      const row=body.insertRow(), k=key(c);
      row.insertCell().textContent=[c.code,c.name].filter(Boolean).join(" · ");
      row.insertCell().textContent=c.credits;
      row.insertCell().textContent=g.letterGrade;
      const select=document.createElement("select"),button=document.createElement("button");
      select.id="goal-lock-grade-"+row.rowIndex;
      select.setAttribute("aria-label","Điểm mong muốn "+c.name);
      for(const scale of scales){
        const below=scale.gradePoint<floor;
        const option=new Option(scale.letterGrade+(below?" (dưới sàn)":""),scale.letterGrade);
        option.disabled=below;
        select.add(option);
      }
      button.type="button";
      button.className="button button-secondary";
      function sync(){
        const active=locks.has(k);
        select.value=locks.get(k)??g.letterGrade;
        button.textContent=active?"🔒 Mở khóa":"Khóa";
        button.setAttribute("aria-pressed",String(active));
      }
      select.onchange=()=>{locks.set(k,select.value);sync();update();};
      button.onclick=()=>{if(locks.has(k)) locks.delete(k);else locks.set(k,select.value);sync();update();};
      sync();
      row.insertCell().append(select);
      row.insertCell().append(button);
      return {row,after:row.insertCell(),delta:row.insertCell(),reason:row.insertCell()};
    });
  }
  toggle.onchange=async()=>{
    const generation=++scopeVersion;
    visibility();
    invalidate();
    if(!toggle.checked) {
      study(id("study"),items);
      initial();
      locks.clear();
      adjust.value=original.adjustmentMode;
      body.replaceChildren();
      controls=[];
      if(original.adjustmentMode==="REBALANCE") retakes.offer(original,items,true);
      return;
    }
    status.textContent="Đang kiểm tra điểm sàn…";
    id("recalc").hidden=live.checked;
    try{
      const limit=floor??(await api("/api/grade-optimization/scenario-options")).gradeFloor;
      if(generation!==scopeVersion) return;
      floor=limit;
      render();
      update(true,true);
    }catch(e){if(generation===scopeVersion) status.textContent=e.message;}
  };
  adjust.onchange=live.onchange=()=>update();
  id("recalc").onclick=()=>update(true,true);
  id("unlock").onclick=()=>{locks.clear();render();update(true,true);};
  id("restore").onclick=()=>{adjust.value=original.adjustmentMode;id("unlock").click();};
  id("differences").onclick=()=>{
    if(!plan?.isFeasible) return;
    if(!compare.hidden){compare.hidden=true;return;}
    const table=document.createElement("table");
    table.className="table";
    const header=table.insertRow();
    for(const value of ["Môn","Gốc","Sau","Δ điểm trọng số","Nỗ lực gốc","Nỗ lực sau","Nguồn chi phí"])
      header.append(label("th",value));
    for(const c of plan.courses){
      const row=table.insertRow();
      for(const v of [c.courseName,c.originalLetterGrade,c.newLetterGrade,fmt(c.weightedPointDifference,2),
        fmt(c.originalEstimatedEffort),fmt(c.newEstimatedEffort),c.costSource??"–"]) row.insertCell().textContent=v;
    }
    compare.replaceChildren(table);
    compare.hidden=false;
    compare.scrollIntoView({block:"nearest"});
  };
  return {clear,attach};
}
