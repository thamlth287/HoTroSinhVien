import {buildRequest} from "./grade-optimization.mjs";

export function replayRequest(plan,rowVersion){
  const remaining=plan.details.filter(c=>!c.isImprovement);
  if(remaining.some(c=>c.simulationCourseId<0))
    throw Error("Kế hoạch có môn tạm. Hãy lưu môn vào bảng giả lập rồi chọn lại phạm vi.");
  const {targetGpa,scenarioType,track,minimumGrade,optimizationMode}=plan;
  const scope={targetGpa,track,minimumGrade,rowVersion,totalCredits:plan.totalGpaCredits,mode:plan.weightSource};
  if(scenarioType==="SAFE")scope.safetyMargin=Number((plan.effectiveTargetGpa-targetGpa).toFixed(6));
  const lockedGrades=remaining.filter(c=>c.isLocked).map(c=>({
    courseId:c.courseId,simulationCourseId:c.simulationCourseId,letterGrade:c.suggestedGradeLetter
  }));
  const selected=plan.details.filter(c=>c.isImprovement).map(c=>({
    studentCourseId:c.studentCourseId,letterGrade:c.suggestedGradeLetter
  }));
  const courses=remaining.map(c=>({courseId:c.courseId,simulationCourseId:c.simulationCourseId,
    replacement:c.replacedGrade!=null,minimumGrade:c.minimumGrade}));
  if(selected.length)return ["improvement-preview",{...scope,courses,scenarioType,lockedGrades,selected}];
  const fixed=scenarioType==="FIXED_DISTRIBUTION";
  if(!fixed&&!lockedGrades.length)return ["scenarios",{...scope,courses}];
  const body=buildRequest(remaining.map((c,i)=>({course:{...courses[i],credits:c.credits},
    grade:{letterGrade:c.originalGradeLetter||c.suggestedGradeLetter}})),scope);
  body.courses.forEach((c,i)=>c.minimumGrade=courses[i].minimumGrade);
  if(!fixed)delete body.gradeDistribution;
  if(!lockedGrades.length&&optimizationMode==="FIXED_DISTRIBUTION")return ["optimize",body];
  return ["what-if",{...body,scenarioType,lockedGrades,
    adjustmentMode:optimizationMode==="REBALANCE"?"REBALANCE":"KEEP_DISTRIBUTION"}];
}

const node=(tag,text="")=>Object.assign(document.createElement(tag),{textContent:text});
const fmt=x=>x==null?"—":x.toLocaleString("vi-VN",{maximumFractionDigits:6});
const strategy=p=>p.improvementStrategy??p.scenarioType;
const key=c=>JSON.stringify([c.isImprovement,c.courseId,c.courseId==null?c.simulationCourseId:null,
  c.courseId==null?c.courseNameSnapshot:null,c.credits]);
export function compareRows(plans){
  const rows=new Map();
  plans.forEach((p,i)=>p.details.forEach(c=>{
    const k=key(c);
    if(!rows.has(k))rows.set(k,{course:c,grades:plans.map(()=>"—"),locks:plans.map(()=>false)});
    rows.get(k).grades[i]=c.suggestedGradeLetter;
    rows.get(k).locks[i]=!!c.isLocked;
  }));
  return [...rows.values()].map(row=>({...row,different:new Set(row.grades).size>1||new Set(row.locks).size>1}));
}
export function metrics(p,effort){
  const counts=new Map();
  for(const c of p.details) counts.set(c.suggestedGradeLetter,(counts.get(c.suggestedGradeLetter)??0)+1);
  return [fmt(p.targetGpa),fmt(p.effectiveTargetGpa),fmt(p.predictedGpa),p.totalGpaCredits,
    effort?fmt(p.estimatedEffort):"—",p.details.filter(c=>c.isLocked).length,
    p.details.filter(c=>c.isImprovement).length,p.improvementCredits,
    [...counts].map(([g,n])=>g+" × "+n).join(", ")];
}
function table(parent,headers){
  const wrap=node("div"),t=node("table");
  wrap.className="table-wrap";
  t.className="table";
  wrap.append(t);
  parent.append(wrap);
  const head=t.createTHead().insertRow();
  for(const h of headers)head.append(node("th",h));
  const body=t.createTBody();
  return (values,diff=false)=>{
    const row=body.insertRow();
    if(diff)row.className="plan-diff";
    for(const v of values)row.insertCell().textContent=v??"—";
  };
}
export function compareOfficial(details, courses) {
  return details.filter(d=>!d.isImprovement).map(d=>{
    const matches=courses.filter(c=>c.isOfficial && c.includeInGpa && c.grade4!=null &&
      d.courseId!=null && c.courseId===d.courseId && c.credits===d.credits);
    const actual=matches.length===1 && d.replacedGrade==null ? matches[0] : null;
    return {name:d.courseNameSnapshot,target:d.suggestedGradeLetter,
      grade:actual?.letterGrade,delta:actual?(actual.grade4-d.suggestedGrade4)*d.credits:null};
  });
}
function details(parent,p,api){
  const check=node("button","Đối chiếu với điểm chính thức");
  check.type="button";
  check.className="button button-secondary";
  const report=node("div","");
  parent.append(check,report);
  check.onclick=async()=>{
    check.disabled=true;
    report.textContent="Đang đọc bảng điểm…";
    try {
      const dashboard=await api("/api/gpa/dashboard");
      const rows=compareOfficial(p.details,dashboard.courses);
      const done=rows.filter(r=>r.delta!=null);
      const balance=done.reduce((sum,r)=>sum+r.delta,0);
      report.textContent="Đối chiếu được "+done.length+"/"+rows.length+" môn trong phần còn lại. "+
        (balance<0?"Thiếu "+fmt(-balance)+" điểm quy đổi. Hãy tính lại kế hoạch.":"Chênh lệch "+fmt(balance)+" điểm quy đổi.")+
        " Chỉ ghép môn có cùng mã định danh và số tín chỉ, một kết quả chính thức. Các môn học lại cần kiểm tra riêng.";
      const add=table(report,["Môn","Mục tiêu","Đã đạt","Chênh lệch × TC"]);
      for(const r of rows) add([r.name,r.target,r.grade??"Chưa xác định",fmt(r.delta)]);
    }catch(error){report.textContent=error.message;}
    finally{check.disabled=false;}
  };
  parent.append(node("h3",p.name),node("p",p.description),
    node("p",strategy(p)+" · "+p.solverStatus+" · "+p.weightSource+" · "+p.optimizationMode),
    node("p","GPA hiện tại khi lập "+fmt(p.currentGpa)+" · Mục tiêu "+fmt(p.targetGpa)+" · Đích áp dụng "+
      fmt(p.effectiveTargetGpa)+" · Dự kiến "+fmt(p.predictedGpa)+" · "+p.totalGpaCredits+" TC · Sàn "+fmt(p.minimumGrade)+
      " · Nỗ lực "+fmt(p.estimatedEffort)));
  for(const msg of JSON.parse(p.warningsJson))parent.append(node("p",msg));
  for(const improve of [false,true]){
    const list=p.details.filter(c=>c.isImprovement===improve);
    if(!list.length)continue;
    parent.append(node("h4",improve?"Học cải thiện · "+p.improvementCredits+" TC đăng ký thêm · Tăng "+fmt(p.improvementGain)+" điểm trọng số":"Môn còn lại · "+p.remainingCredits+" TC"));
    const add=table(parent,["Mã","Môn","TC","Điểm cũ","Đề xuất gốc","Mục tiêu","Hệ 4","Tương thích","Dự kiến","Nỗ lực","Chiến lược","Khóa","Điều kiện"]);
    for(const c of list)add([c.courseCodeSnapshot,c.courseNameSnapshot,c.credits,improve?c.originalGradeLetter:fmt(c.replacedGrade),
      improve?null:c.originalGradeLetter,c.suggestedGradeLetter,fmt(c.suggestedGrade4),fmt(c.affinityScore),
      fmt(c.expectedGrade),fmt(c.estimatedEffort),c.strategyTag,c.isLocked?"🔒 Đã khóa":"Mở",c.eligibilityStatus]);
  }
}
export function setupPlans(api,id,recalculate){
  const dialog=id("library-dialog"),body=id("library-body"),status=id("library-status"),title=id("library-title");
  const save=id("save-plan"),notice=id("save-state"),restored=id("restored");
  const url="/api/optimization-plans";
  const post=(path,body,method="POST")=>api(url+path,{method,body});
  let original,basic,upgrade,busy=false,revision=0,stream;
  dialog.addEventListener("close",()=>stream?.abort());
  function update(){
    revision++;
    id("report").disabled=save.disabled=!(upgrade||original||basic);
    notice.textContent=save.disabled?"Chọn một kế hoạch khả thi có đủ môn để lưu.":"";
  }
  async function run(action){
    if(busy)return;
    busy=true;
    body.inert=true;
    status.textContent="Đang xử lý…";
    if(!dialog.open)dialog.showModal();
    try{const msg=await action();status.textContent=msg??"";}
    catch(e){status.textContent=e.message;}
    finally{body.inert=false;busy=false;dialog.scrollTop=0;}
  }
  function button(parent,name,fn){
    const b=node("button",name);
    b.className="button button-secondary";
    b.type="button";
    b.onclick=()=>run(fn);
    parent.append(b);
    return b;
  }
  function page(text,back=true){
    title.textContent=text;
    body.replaceChildren();
    if(back)button(body,"← Danh sách",list);
  }
  async function report(request,preview){
    page("Giải thích kế hoạch GPA");
    const output=node("div");
    output.style.whiteSpace="pre-wrap";
    body.append(output);
    stream=new AbortController();
    const stop=node("button","Dừng");
    stop.type="button";
    stop.className="button button-secondary";
    stop.onclick=()=>stream.abort();
    status.after(stop);
    try{
      await api(url+"/report",{method:"POST",body:request,signal:stream.signal,
        onText:part=>output.append(part)});
    }catch(e){
      if(!stream.signal.aborted)throw e;
      return "Đã dừng báo cáo.";
    }finally{
      stop.remove();
      stream=null;
      if(preview)button(body,"Lưu thành kế hoạch mới",()=>form(null,preview));
    }
  }
  async function list(){
    const rows=await api(url);
    page("Kế hoạch đã lưu",false);
    if(!rows.length)return "Bạn chưa lưu kế hoạch nào.";
    const chosen=new Set();
    const compare=button(body,"So sánh mục đã chọn",async()=>{
      const r=await post("/compare",{ids:[...chosen]});
      page("So sánh kế hoạch");
      const names=r.plans.map(p=>p.name+" #"+p.id);
      const add=table(body,["Chỉ số",...names]);
      const values=r.plans.map(p=>metrics(p,r.compareEffort));
      ["GPA mục tiêu","Đích gồm biên an toàn","GPA dự kiến","TC tính GPA","Nỗ lực","Môn khóa","Môn cải thiện",
        "TC cải thiện","Số môn theo điểm"].forEach((text,i)=>add([text,...values.map(v=>v[i])]));
      const course=table(body,["Mã","Môn","TC",...names]);
      for(const {course:c,grades,locks,different} of compareRows(r.plans))
        course([c.courseCodeSnapshot,(different?"Δ ":"")+c.courseNameSnapshot+(c.isImprovement?" (cải thiện)":""),c.credits,
          ...grades.map((g,i)=>locks[i]?g+" (khóa)":g)],different);
      return [!r.sameScope&&"Khác phạm vi tín chỉ hoặc môn học.",!r.sameSource&&"Khác nguồn trọng số.",
        !r.compareEffort&&"Ẩn nỗ lực vì thiếu dữ liệu hoặc cơ sở tính khác nhau."].filter(Boolean).join(" ");
    });
    compare.disabled=true;
    for(const p of rows){
      const card=node("article"),label=node("label"),check=node("input"),actions=node("div");
      actions.className="plan-actions";
      check.type="checkbox";
      check.onchange=()=>{
        if(check.checked&&chosen.size===3){check.checked=false;status.textContent="Chỉ chọn tối đa ba kế hoạch.";return;}
        if(check.checked)chosen.add(p.id);else chosen.delete(p.id);
        compare.disabled=chosen.size<2;
        status.textContent="Đã chọn "+chosen.size+" kế hoạch.";
      };
      label.append(check,node("strong"," "+p.name+" #"+p.id));
      card.append(label,node("p",[p.isActive?"Đang thực hiện":p.isArchived?"Đã lưu trữ":"Đã lưu",
        new Date(p.createdAt).toLocaleDateString("vi-VN"),strategy(p),"Mục tiêu "+fmt(p.targetGpa),
        "Dự kiến "+fmt(p.predictedGpa),p.improvements+" môn cải thiện"].join(" · ")),actions);
      body.append(card);
      const path="/"+p.id;
      button(actions,"Chi tiết",async()=>{const plan=await api(url+path);page("Chi tiết kế hoạch");details(body,plan,api);});
      button(actions,"Giải thích kế hoạch",()=>report({planId:p.id}));
      button(actions,"Tiến độ",async()=>{
        const r=await api(url+path+"/progress");
        page("Tiến độ · "+p.name);
        body.append(node("p","Có kết quả "+r.completed+" môn · "+r.completedCredits+" TC · Đạt hoặc vượt "+r.achieved+
          " · Dưới mục tiêu "+r.below),node("p","GPA thực tế "+fmt(r.actualGpa)+" · Dự kiến cập nhật "+fmt(r.projected)+
          " · Chênh lệch "+fmt(r.difference)));
        const add=table(body,["Môn","TC","Mục tiêu","Thực tế","Tiến độ"]);
        const labels={NOT_STARTED:"Chưa có điểm",ACHIEVED:"Đạt",EXCEEDED:"Vượt",BELOW_TARGET:"Dưới mục tiêu",NEEDS_REVIEW:"Cần kiểm tra"};
        for(const x of r.items)add([x.courseNameSnapshot,x.credits,x.suggestedGrade4,fmt(x.actual),labels[x.status]]);
        return (r.sourceChanged?"Nguồn dữ liệu đã thay đổi. ":"")+(r.projected==null?"Chưa đủ dữ liệu đối chiếu để cập nhật GPA.":"");
      });
      button(actions,"Mở lại trong giả lập",async()=>{
        const {plan,sourceChanged}=await post(path+"/restore-preview",{});
        restored.replaceChildren(node("h3","Xem trước bản đã lưu"),node("p",sourceChanged?
          "Dữ liệu đã thay đổi. Đây là điểm và khóa tại thời điểm lưu.":"Bản xem trước giữ nguyên điểm và khóa. Bảng giả lập không thay đổi."));
        button(restored,"Tính lại và so sánh",async()=>{
          page("So sánh với dữ liệu hiện tại");
          const {rowVersion}=await api("/api/simulation/dashboard");
          const [route,request]=replayRequest(plan,rowVersion);
          const result=await api("/api/grade-optimization/"+route,{method:"POST",body:request});
          const next=result.scenarios?.find(s=>s.scenarioType===plan.scenarioType)??result.recommendations?.[0]??result;
          if(!next.savePreview)return [...(result.warnings??[]),next.explanation,
            "Chưa có phương án hợp lệ để lưu. Hãy kiểm tra lại phạm vi và các khóa."].filter(Boolean).join(" ");
          const current=await post("/preview",{ticket:next.savePreview.ticket});
          const rows=compareRows([plan,current]);
          body.append(node("p",plan.name+" · GPA dự kiến "+fmt(plan.predictedGpa)+" → "+fmt(current.predictedGpa)));
          const add=table(body,["Môn","TC","Đã lưu","Tính lại"]);
          for(const {course:c,grades,different} of rows)
            add([c.courseNameSnapshot+(c.isImprovement?" (cải thiện)":c.isLocked?" (khóa)":""),c.credits,...grades],different);
          current.name="Chi tiết bản tính lại";
          details(body,current,api);
          button(body,"Giải thích kế hoạch",()=>report({ticket:next.savePreview.ticket},next.savePreview));
          button(body,"Lưu thành kế hoạch mới",()=>form(null,next.savePreview));
          return "Bản gốc vẫn được giữ nguyên.";
        });
        button(restored,"Chọn lại phạm vi môn học",async()=>{
          await recalculate(plan);
          restored.hidden=true;
          dialog.close();
        });
        const close=node("button","Đóng bản xem trước");
        close.type="button";close.className="button button-secondary";
        close.onclick=()=>{restored.hidden=true;};
        restored.append(close);
        details(restored,plan,api);
        restored.hidden=false;
        dialog.close();
        restored.scrollIntoView({block:"start"});
      });
      button(actions,"Đổi tên và ghi chú",()=>form(p));
      for(const [op,label] of [["activate","Đặt làm kế hoạch đang thực hiện"],["duplicate","Sao chép"],["archive","Lưu trữ"]]){
        if(op==="activate"&&p.isActive||op==="archive"&&p.isArchived)continue;
        button(actions,label,async()=>{
          await post(path+"/"+op,{rowVersion:p.rowVersion});
          await list();
          return "Đã cập nhật danh sách.";
        });
      }
    }
    return "Chọn hai hoặc ba kế hoạch để so sánh.";
  }
  function form(edit,preview){
    const rev=revision;
    page(edit?"Đổi tên và ghi chú":"Lưu kế hoạch",false);
    if(preview)body.append(node("p",preview.strategy+" · GPA hiện tại "+fmt(preview.currentGpa)+" · Mục tiêu "+
      fmt(preview.targetGpa)+" · Dự kiến "+fmt(preview.predictedGpa)+" · "+preview.totalCredits+" TC · "+
      preview.courses+" môn còn lại · "+preview.locks+" khóa · "+preview.improvements+" môn cải thiện"));
    const field=(text,control)=>{
      const l=node("label",text);
      l.append(control);body.append(l);return control;
    };
    const name=field("Tên kế hoạch",node("input"));
    name.type="text";name.maxLength=120;name.value=edit?.name??"";
    const note=field("Ghi chú",node("textarea"));
    note.maxLength=2000;note.value=edit?.description??"";
    const active=node("input");
    active.type="checkbox";
    if(!edit)field("Đặt làm kế hoạch đang thực hiện ",active);
    button(body,"Lưu",async()=>{
      if(!name.value.trim())return "Hãy nhập tên kế hoạch.";
      if(!edit&&revision!==rev)return "Kế hoạch đã thay đổi. Hãy kiểm tra lại.";
      const changes={name:name.value.trim(),description:note.value};
      if(edit)await post("/"+edit.id,{...changes,rowVersion:edit.rowVersion},"PUT");
      else await post("",{...changes,ticket:preview.ticket,activate:active.checked});
      await list();
      return edit?"Đã cập nhật kế hoạch.":"Đã lưu kế hoạch "+changes.name+".";
    });
    button(body,"Hủy",()=>{dialog.close();});
  }
  id("library-close").onclick=()=>dialog.close();
  id("library").onclick=id("plan-compare").onclick=()=>run(list);
  async function selectedPreview(){
    const rev=revision;
    let preview=upgrade??original;
    if(!preview&&basic){
      const checked=await api("/api/grade-optimization/what-if",{method:"POST",body:{...basic,lockedGrades:[]}});
      if(rev!==revision)throw Error("Phạm vi đã thay đổi.");
      preview=checked.savePreview;
      original=preview;
    }
    if(!preview)throw Error("Không có kế hoạch hợp lệ để lưu.");
    return preview;
  }
  save.onclick=()=>run(async()=>form(null,await selectedPreview()));
  id("report").onclick=()=>run(async()=>report({ticket:(await selectedPreview()).ticket}));
  return {
    select(ticket,request){original=ticket;basic=request;upgrade=null;update();},
    improvement(ticket){upgrade=ticket;update();}
  };
}
