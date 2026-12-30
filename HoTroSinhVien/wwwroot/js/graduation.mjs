// Solve on the unrounded transcript. Replacements change points, never the denominator.
const sum=(xs,fn)=>xs.reduce((total,x)=>total+fn(x),0);
const check=(condition,message)=>{if(!condition) throw Error(message)};
const units=x=>Math.round(x*10000);
const tc=c=>c.credits;

function choose(options,need) {
  // One alternative per elective group, preferring the closest credit fit.
  const states=new Map([[0,[]]]);
  for(const c of options) for(const [n,list] of [...states]) {
    if(n>=need || !c.credits) continue;
    const next=n+c.credits;
    if(!states.has(next)) states.set(next,[...list,c]);
  }
  const size=[...states.keys()].filter(n=>n>=need).sort((a,b)=>a-b)[0];
  check(size!=null,"Thiếu lựa chọn tự chọn. Kiểm tra chương trình trước khi lập kế hoạch.");
  return states.get(size);
}

const topics=[
  /web|frontend|backend|front.end|back.end/i,
  /android|di động|mobile/i,
  /cơ sở dữ liệu|csdl|sql/i,
  /nhúng|iot|vi điều khiển/i,
  /mạng|truyền thông/i,
  /cấu trúc dữ liệu|giải thuật|thuật toán/i,
  /học máy|trí tuệ nhân tạo|học sâu/i,
  /thực tập|chuyên ngành bắt buộc|lập trình|phát triển phần mềm|phát triển ứng dụng/i,
  /kiểm thử|chất lượng phần mềm/i
];
function term(g){
  const year=Number(String(g.academicYear??"").match(/\d{4}/)?.[0]);
  return year && g.termNo ? year*10+Number(g.termNo) : 0;
}

export function compareCourses(c,group,recorded) {
  const same=recorded.filter(g=>group && group!=="Chưa phân nhóm" && g.group===group &&
    (c.studentCourseId==null || c.studentCourseId!==g.studentCourseId) &&
    (c.courseId==null || c.courseId!==g.courseId) &&
    c.name.trim().toLowerCase()!==g.courseName.trim().toLowerCase());
  const periods=[...new Set(same.map(term).filter(Boolean))].sort((a,b)=>b-a);
  const peers=same.map(g=>{
    const related=topics.some(re=>re.test(c.name) && re.test(g.courseName));
    const recent=periods.length>1 && term(g)===periods[0];
    return {...g,related,recent,weight:g.credits*(related?1.5:1)*(recent?1.2:1)};
  }).sort((a,b)=>b.weight-a.weight);
  if(!peers.length) return {group,peers,expected:null};
  const credits=sum(peers,tc);
  const average=sum(peers,g=>g.credits*g.grade4)/credits;
  const expected=sum(peers,g=>g.weight*g.grade4)/sum(peers,g=>g.weight);
  const variance=sum(peers,g=>g.weight*(g.grade4-expected)**2)/sum(peers,g=>g.weight);
  return {group,peers,credits,average,expected,spread:Math.sqrt(variance)};
}

export function plan(data,target) {
  const {program,grades,groups,scale}=data;
  const total=program?.totals?.requiredCredits;
  check(total>0,"Chọn chương trình đào tạo để xác định tổng số tín chỉ toàn ngành.");
  check(Number.isFinite(target)&&target>0&&target<=4,"Nhập GPA lớn hơn 0 và không quá 4.");
  const levels=scale.filter(g=>g.gradePoint>=2).sort((a,b)=>a.gradePoint-b.gradePoint);
  check(levels.length,"Chưa có thang điểm đạt từ 2/4.");
  const top=levels.at(-1).gradePoint;
  const recorded=grades.filter(g=>g.includeInGpa && g.grade4!=null);
  const history=grades.filter(g=>g.hasRepeatHistory||["FAILED","DEBT"].includes(g.status));
  check([...recorded,...history].every(g=>g.credits>0),"Thiếu tín chỉ môn đã có điểm. Kiểm tra bảng điểm trước khi tính.");
  check(!grades.some(g=>g.includeInGpa && g.status==="UNMAPPED"),"Có điểm chưa quy đổi được. Vui lòng kiểm tra bảng điểm.");
  const used=sum(history,tc), limit=Math.floor(total/20), high=target>=3.2;
  const allowance=high?Math.max(0,limit-used):total;
  const byId=new Map(grades.map(g=>[g.studentCourseId,g]));
  const members=new Set(), future=[], seen=new Set();
  function compare(c) {return compareCourses(c,groups[c.name]??c.group,recorded)}
  function expected(c) {return compare(c).expected}
  function add(c,semester,elective=false) {
    if(c.status==="PASSED") return;
    const old=byId.get(c.studentCourseId);
    const key=c.courseId??c.name;
    if(seen.has(key)) return;
    seen.add(key);
    check(c.credits>0 && c.matchStatus!=="NEEDS_REVIEW" && (!old||old.credits===c.credits),
      "Kiểm tra mã môn và số tín chỉ của "+c.name+" trong Tiến độ.");
    check(c.status!=="FAILED" || old, "Thiếu kết quả gốc của "+c.name+". Kiểm tra bảng điểm.");
    const replace=old?.includeInGpa && old.grade4!=null;
    future.push({...c,semester,elective,expected:expected(c),old:replace?old.grade4:null,
      kind:c.status==="FAILED"?"Học lại":c.status==="IN_PROGRESS"?"Đang học":elective?"Tự chọn đề xuất":"Học mới"});
  }
  for(const s of program.semesters) {
    for(const c of s.required) {members.add(c.studentCourseId);add(c,s.semesterNo)}
    for(const group of s.groups) {
      for(const c of group.options) members.add(c.studentCourseId);
      const active=group.options.filter(c=>c.status==="IN_PROGRESS");
      active.forEach(c=>add(c,s.semesterNo,true));
      const need=group.creditsRequired-group.creditsEarned-sum(active,tc);
      if(need<=0) continue;
      const options=group.options.filter(c=>["NOT_TAKEN","FAILED"].includes(c.status) && !seen.has(c.courseId??c.name))
        .sort((a,b)=>(b.status==="FAILED")-(a.status==="FAILED") || (expected(b)??2.5)-(expected(a)??2.5));
      choose(options,need).forEach(c=>add(c,s.semesterNo,true));
    }
  }
  const main=future.filter(c=>c.countsTowardGpa);
  const credits=sum(recorded,tc)+sum(main.filter(c=>c.old==null),tc);
  check(credits>0,"Chưa có tín chỉ tính GPA.");
  const fixed=sum(recorded,g=>units(g.grade4)*g.credits)-sum(main,c=>units(c.old??0)*c.credits);
  const required=units(target)*credits;
  const baseMax=fixed+sum(main,c=>units(top)*c.credits);
  const cap=levels.filter(g=>g.gradePoint<=data.cap).at(-1)?.gradePoint;
  const candidates=recorded.filter(g=>members.has(g.studentCourseId) && g.isOfficial &&
    g.status==="PASSED" && g.letterGrade?.trim().toUpperCase()==="D" && !g.waitingForExam &&
    !data.excluded.includes(g.courseId) && cap>g.grade4)
    .map(g=>({name:g.courseName,credits:g.credits,old:g.grade4,kind:"Cải thiện D",
      studentCourseId:g.studentCourseId,courseId:g.courseId,group:g.group,expected:expected({...g,name:g.courseName}),improve:true,
      charge:g.hasRepeatHistory?0:g.credits,gain:(units(cap)-units(g.grade4))*g.credits}))
    .sort((a,b)=>(b.expected??2.5)-(a.expected??2.5));
  // Minimize additional registered credits, subject to the distinct repeat-credit limit.
  let states=new Map([["0/0",{gain:0,charge:0,cost:0,items:[]}]]);
  if(!(high && used>limit)) for(const c of candidates) for(const state of [...states.values()]) {
    const charge=state.charge+c.charge,cost=state.cost+c.credits;
    if(charge>allowance) continue;
    const key=charge+"/"+cost, gain=state.gain+c.gain;
    if((states.get(key)?.gain??-1)<gain) states.set(key,{gain,charge,cost,items:[...state.items,c]});
  }
  const all=[...states.values()].sort((a,b)=>a.cost-b.cost||a.charge-b.charge||b.gain-a.gain);
  const max=baseMax+all.reduce((n,x)=>Math.max(n,x.gain),0);
  const goal=Math.min(max,required);
  const chosen=all.find(s=>baseMax+s.gain>=goal);
  const result={total,used,limit,high,credits,max:max/credits/10000,baseMax:baseMax/credits/10000,
    outside:program.outsideProgram?.length??0,eligible:candidates.length,blocked:high&&used>limit,
    withoutLimit:(baseMax+sum(candidates,c=>c.gain))/credits/10000};

  const tasks=[...main,...chosen.items];
  let points=fixed-sum(chosen.items,c=>units(c.old)*c.credits);
  const rows=tasks.map(c=>{
    const choices=levels.filter(g=>!c.improve || (g.gradePoint>c.old && g.gradePoint<=cap));
    points+=units(choices[0].gradePoint)*c.credits;
    const stats=compare(c);
    return {...c,stats,choices,i:0};
  });
  // Prefer the smallest incremental effort per credit. Never round up to reach the goal.
  while(points<goal) {
    let best=null;
    for(const row of rows) {
      const next=row.choices[row.i+1]?.gradePoint;
      if(next==null) continue;
      const gain=(units(next)-units(row.choices[row.i].gradePoint))*row.credits;
      const {peers,spread}=row.stats;
      const support=peers.filter(g=>g.grade4>=next).length;
      const risk=peers.length ? .35*(1-support/peers.length)+.12*spread+(peers.length===1 ? .18:0) : .3;
      const priority=risk+(next-(row.expected??2.7)) + .4/row.credits + Math.max(0,gain-(goal-points))/100000;
      if(!best || priority<best.priority) best={row,priority,gain};
    }
    check(best,"Không thể phân bổ đủ điểm theo thang điểm hiện tại.");
    best.row.i++; points+=best.gain;
  }
  const plannedPoints=sum(rows,c=>units(c.choices[c.i].gradePoint)*c.credits);
  for(const row of rows) {
    row.grade=row.choices[row.i];
    const stats=row.stats, n=stats.peers.length;
    stats.hits=stats.peers.filter(g=>g.grade4>=row.grade.gradePoint).length;
    stats.label=!n?"Chưa có môn đối chiếu":n===1?"Chỉ có 1 môn đối chiếu":
      stats.hits===0?"Cao hơn mọi điểm cùng nhóm":
      stats.hits*2>=n?"Đã đạt ở ít nhất nửa số môn":"Cần nỗ lực thêm";
    const lower=scale.filter(g=>g.gradePoint<row.grade.gradePoint && (!row.improve || g.gradePoint>=row.old))
      .sort((a,b)=>b.gradePoint-a.gradePoint)[0];
    if(lower) {
      const reduced=points-(units(row.grade.gradePoint)-units(lower.gradePoint))*row.credits;
      stats.lower={letter:lower.letterGrade,gpa:reduced/credits/10000,meets:reduced>=required};
    }
  }
  rows.push(...future.filter(c=>!c.countsTowardGpa));
  rows.sort((a,b)=>(a.semester??0)-(b.semester??0));
  return {...result,fixedPoints:(points-plannedPoints)/10000,plannedPoints:plannedPoints/10000,feasible:points>=required,rows,projected:points/credits/10000,extra:chosen.charge,improvements:chosen.items.length};
}
