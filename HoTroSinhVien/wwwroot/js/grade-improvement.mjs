const node=(tag,text="")=>Object.assign(document.createElement(tag),{textContent:text});
const fmt=(n,d=4)=>n==null?"–":n.toFixed(d);
const labels=["Ít môn","Ít tín chỉ","Ít nỗ lực"];
const signature=p=>JSON.stringify([p.improvementCourses.map(c=>[c.studentCourseId,c.suggestedLetterGrade]),
  p.remainingCoursePlan.map(c=>[c.courseId,c.simulationCourseId,c.suggestedLetterGrade])]);
export function equivalent(a,b){
  return a.isFeasible && b.isFeasible && signature(a)===signature(b);
}
export function improvementRequest(input,mode,safe,count,credits,selected){
  return {...input,mode,adjustmentMode:"REBALANCE",scenarioType:safe?"SAFE":"MIN_EFFORT",
    safetyMargin:safe?input.safetyMargin:undefined,
    courses:input.courses.map(({courseId,simulationCourseId,replacement,minimumGrade})=>
      ({courseId,simulationCourseId,replacement:!!replacement,minimumGrade})),
    maxCourses:count,maxCredits:credits,selected};
}
export function setupImprovement(api,id,plans){
  const get=k=>id("retake-"+k),section=id("retakes"),target=get("target"),source=get("mode");
  const status=get("status"),detail=get("detail"),result=get("result"),cards=get("cards");
  const submit=id("recommend"),preview=get("preview"),apply=get("apply"),table=get("plan");
  let context,previous,version=0,selection=[],current,applied=false;
  let scanTimer;
  function restore(){
    if(applied) {
      id("course-detail").hidden=false;
      if(!previous) id("course-detail").hidden=true;
      applied=false;
      plans.improvement(null);
    }
  }
  function invalidate(){
    clearTimeout(scanTimer);
    version++;
    restore();
    current=null;
    result.textContent="";
    table.replaceChildren();
    submit.disabled=preview.disabled=false;
    apply.disabled=true;
  }
  function reset(){
    invalidate();
    detail.hidden=true;
    status.textContent="";
    cards.replaceChildren();
    selection=[];
  }
  function clear(){
    reset();
    section.hidden=true;
    context=null;
    previous=null;
  }
  function offer(input,baseline,relief){
    clear();
    context=structuredClone({...input,reducePressure:relief});
    previous=baseline;
    source.value=input.mode;
    source.disabled=!!baseline;
    section.hidden=false;
    target.replaceChildren(new Option("GPA gốc "+fmt(input.targetGpa,2),"base"));
    if(input.scenarioType==="SAFE"){
      target.add(new Option("An toàn "+fmt(input.targetGpa+input.safetyMargin,2),"safe"));
      target.value="safe";
    }
    target.disabled=target.options.length===1;
    submit.textContent=relief?"Đề xuất học cải thiện để giảm áp lực":"Đề xuất học cải thiện";
    status.textContent=relief?"Tùy chọn giảm yêu cầu điểm trung bình cho môn chưa khóa.":"Chỉ tính khi bạn yêu cầu.";
    if(input.adjustmentMode==="KEEP_DISTRIBUTION"){
      submit.textContent="Cân đối tự do và đề xuất học cải thiện";
      status.textContent="Khi chọn nút này, phần đề xuất sẽ tìm lại phân bổ điểm tự do.";
    }
    const ticket=version;
    scanTimer=setTimeout(async()=>{
      try{
        const scan=await api("/api/grade-optimization/improvement-scan",{method:"POST",body:request()});
        if(ticket!==version)return;
        if(!scan.highPressure&&!scan.missingWeightedPoints){
          if(!baseline)section.hidden=true;
          return;
        }
        status.textContent=(scan.missingWeightedPoints?"Thiếu "+fmt(scan.missingWeightedPoints,2)+" điểm trọng số. ":"Áp lực học tập cao theo ngưỡng tham khảo. ")+
          scan.needsVerificationCount+" môn cần xác minh. "+scan.priority.map(c=>c.courseName+" ("+c.currentLetterGrade+", "+c.credits+" TC)").join(" · ");
      }catch{if(ticket===version)status.textContent="Chưa quét được môn. Bạn có thể yêu cầu đề xuất lại.";}
    },650);
  }
  for(const field of [target,source,get("count"),get("credits")]) field.oninput=reset;
  function request(selected){
    function limit(k){
      const field=get(k);
      if(!field.checkValidity()) throw Error("Kiểm tra giới hạn số môn và tín chỉ.");
      return field.value===""?undefined:field.valueAsNumber;
    }
    return improvementRequest(context,source.value,target.value==="safe",limit("count"),limit("credits"),selected);
  }
  function display(plan){
    current=plan;
    apply.disabled=!plan.isFeasible || !plan.improvementCourseCount;
    table.replaceChildren();
    result.textContent=[plan.explanation,...plan.warnings,plan.solverStatus,
      plan.remainingMissingPoints>0?"Còn thiếu "+fmt(plan.remainingMissingPoints,2)+" điểm trọng số.":"",
      plan.newMaxAchievableGpa==null?"":"GPA tối đa mới "+fmt(plan.newMaxAchievableGpa,6),
      plan.isFeasible?plan.improvementCourseCount+" môn · Đăng ký thêm "+plan.improvementCredits+" TC · GPA sau thay điểm "+
        fmt(plan.projectedCurrentGpa,6)+" · GPA cuối "+fmt(plan.predictedFinalGpa,6)+" · Nỗ lực "+fmt(plan.totalEstimatedEffort):""
    ].filter(Boolean).join(" ");
    if(!plan.isFeasible) return;
    const t=node("table");
    t.className="table";
    const head=t.insertRow();
    for(const h of ["Môn còn lại","TC","Trước","Sau","Hệ 4","Hệ 10 từ","Thay đổi"])head.append(node("th",h));
    plan.remainingCoursePlan.forEach((c,i)=>{
      const old=previous?.[i];
      const locked=context.lockedGrades?.find(x=>x.courseId==c.courseId&&x.simulationCourseId==c.simulationCourseId);
      const letter=old?.newLetterGrade??old?.grade?.letterGrade??old?.originalLetterGrade;
      const grade=old?.newGradePoint??old?.grade?.gradePoint??old?.originalGradePoint;
      const row=t.insertRow();
      for(const v of [c.courseName,c.credits,letter??"–",c.suggestedLetterGrade,c.suggestedGradePoint,c.minimumScore10,
        locked?"🔒 Giữ khóa":grade==null?"–":grade>c.suggestedGradePoint?"↓ Giảm mục tiêu":grade<c.suggestedGradePoint?"↑ Tăng mục tiêu":"Giữ nguyên"])
        row.insertCell().textContent=v;
    });
    table.append(t);
  }
  function choose(plan,data,card){
    invalidate();
    selection=[];
    detail.hidden=false;
    for(const item of cards.children){
      item.classList.toggle("active",item===card);
      item.querySelector("button")?.setAttribute("aria-pressed",String(item===card));
    }
    const list=get("list"),excluded=get("excluded");
    list.replaceChildren();
    excluded.replaceChildren();
    for(const c of data.candidateCourses){
      if(!c.options.length){excluded.append(node("li",c.courseName+" · "+c.eligibilityReason));continue;}
      const row=list.insertRow(),box=node("input"),grade=node("select");
      const picked=plan?.improvementCourses.find(x=>x.studentCourseId===c.studentCourseId);
      box.type="checkbox";
      box.id="improve-"+c.studentCourseId;
      box.setAttribute("aria-label","Chọn "+c.courseName);
      box.checked=!!picked;
      row.insertCell().textContent=list.rows.length;
      row.insertCell().append(box);
      for(const v of [c.courseCode??"–",c.courseName,c.credits,c.currentLetterGrade]) row.insertCell().textContent=v;
      grade.id="upgrade-"+c.studentCourseId;
      grade.setAttribute("aria-label","Điểm cải thiện "+c.courseName);
      for(const g of c.options)grade.add(new Option(g.letterGrade,g.letterGrade));
      grade.value=picked?.suggestedLetterGrade??c.options.at(-1).letterGrade;
      row.insertCell().append(grade);
      const min=row.insertCell(),gain=row.insertCell();
      row.insertCell().textContent=c.skillFitScore==null?"–":fmt(c.skillFitScore*100,1)+"%";
      const effort=row.insertCell();
      row.insertCell().textContent=c.eligibilityReason+" "+c.warnings.join(" ");
      function sync(){
        const g=c.options[grade.selectedIndex];
        min.textContent=g.minimumScore10;
        gain.textContent="+"+fmt(g.gpaGain,6);
        effort.textContent=fmt(g.estimatedEffort);
      }
      function changed(){
        invalidate();
        result.textContent="Lựa chọn đã thay đổi. Nhấn Xem trước để tính lại.";
        sync();
      }
      grade.onchange=()=>{box.checked=true;changed();};
      box.onchange=changed;
      sync();
      selection.push(()=>box.checked?{studentCourseId:c.studentCourseId,letterGrade:grade.value}:null);
    }
    if(plan)display(plan);
  }
  async function load(custom){
    if(custom)invalidate();else reset();
    const ticket=version,where=custom?result:status;
    where.textContent="Đang tính phương án…";
    submit.disabled=preview.disabled=true;
    try{
      const data=await api("/api/grade-optimization/improvement-"+(custom?"preview":"recommendations"),{
        method:"POST",body:request(custom?selection.map(read=>read()).filter(Boolean):undefined)});
      if(ticket!==version)return;
      if(custom){display(data.recommendations[0]);return;}
      status.textContent=["GPA mục tiêu "+fmt(data.effectiveTargetGpa,2)+" · Tối đa trước cải thiện "+fmt(data.originalMaxAchievableGpa,6)+
        " · Thiếu "+fmt(data.missingGpa,6)+" GPA ("+fmt(data.missingWeightedPoints,2)+" điểm trọng số)",
        data.needsVerificationCount+" môn cần xác minh · "+data.eligibleCourseCount+" môn được xác nhận",
        data.highPressure?"Áp lực học tập cao theo ngưỡng thử nghiệm. Trung bình cần đạt "+fmt(data.requiredAverage)+
          " · Bao phủ năng lực "+(data.coverage==null?"–":fmt(data.coverage*100,1)+"%"):"",...data.warnings].filter(Boolean).join("\n");
      data.recommendations.forEach((plan,i)=>{
        const card=node("article");
        cards.append(card);
        card.append(node("strong",labels[i]+(plan.isOptimal?" nhất":"")),node("small",plan.solverStatus));
        if(!plan.isFeasible){card.append(node("span",plan.explanation));return;}
        const same=data.recommendations.slice(0,i).findIndex(p=>equivalent(p,plan));
        if(same>=0) card.append(node("small","Trùng phương án "+labels[same]));
        card.append(node("span",plan.improvementCourseCount+" môn · Thêm "+plan.improvementCredits+" TC"),
          node("span","GPA dự kiến "+fmt(plan.predictedFinalGpa,6)),node("span","Tối đa "+fmt(plan.newMaxAchievableGpa,6)),
          node("span","Nỗ lực "+fmt(plan.totalEstimatedEffort)));
        const button=node("button","Xem chi tiết");
        button.className="button button-secondary";
        button.type="button";
        button.onclick=()=>choose(plan,data,card);
        card.append(button);
      });
      const first=cards.querySelector("button");
      if(first)first.click();else choose(null,data,null);
    }catch(e){if(ticket===version)where.textContent=e.message;}
    finally{if(ticket===version)submit.disabled=preview.disabled=false;}
  }
  submit.onclick=()=>load(false);
  preview.onclick=()=>load(true);
  apply.onclick=()=>{
    if(!current?.isFeasible)return;
    applied=true;
    plans.improvement(current.savePreview);
    id("course-detail").hidden=true;
    result.prepend(node("strong","Đã áp dụng trong phiên này. "));
    apply.disabled=true;
    result.scrollIntoView({block:"nearest"});
  };
  get("cancel").onclick=()=>{
    reset();
    status.textContent="Đã hủy mô phỏng cải thiện và giữ nguyên các khóa trước đó.";
    if(previous)id("course-detail").scrollIntoView({block:"nearest"});
  };
  return {offer,clear};
}
