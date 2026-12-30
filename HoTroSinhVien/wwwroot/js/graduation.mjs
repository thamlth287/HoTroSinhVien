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
  function expected(c) {
    const group=groups[c.name];
    const peers=recorded.filter(g=>g.studentCourseId!==c.studentCourseId && g.group===group && group!=="Chưa phân nhóm");
    return peers.length ? sum(peers,g=>g.grade4*g.credits)/sum(peers,tc) : null;
  }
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
      expected:expected({name:g.courseName,studentCourseId:g.studentCourseId}),improve:true,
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
    return {...c,choices,i:0};
  });
  // Prefer the smallest incremental effort per credit. Never round up to reach the goal.
  while(points<goal) {
    let best=null;
    for(const row of rows) {
      const next=row.choices[row.i+1]?.gradePoint;
      if(next==null) continue;
      const gain=(units(next)-units(row.choices[row.i].gradePoint))*row.credits;
      const priority=(next-(row.expected??2.7)) + .4/row.credits + Math.max(0,gain-(goal-points))/100000;
      if(!best || priority<best.priority) best={row,priority,gain};
    }
    check(best,"Không thể phân bổ đủ điểm theo thang điểm hiện tại.");
    best.row.i++; points+=best.gain;
  }
  for(const row of rows) row.grade=row.choices[row.i];
  rows.push(...future.filter(c=>!c.countsTowardGpa));
  rows.sort((a,b)=>(a.semester??0)-(b.semester??0));
  return {...result,feasible:points>=required,rows,projected:points/credits/10000,extra:chosen.charge,improvements:chosen.items.length};
}
