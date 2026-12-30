// Isolated FR12 SQL fixture only. Start the test backend on loopback and set FR09_TEST_PASS.
import assert from "node:assert/strict";
import { writeFile } from "node:fs/promises";
import { collectCourses } from "../HoTroSinhVien/wwwroot/js/gpa-planner.mjs";
import { replayRequest } from "../HoTroSinhVien/wwwroot/js/optimization-plans.mjs";

const base = "http://127.0.0.1:5297/api/";
const password = process.env.FR09_TEST_PASS;
assert.ok(password);
const path="grade-optimization/improvement-recommendations",preview="grade-optimization/improvement-preview";
let token;
async function call(route, body, expected=200, method=body?"POST":"GET") {
  const res = await fetch(base+route,{method,headers:{"Content-Type":"application/json",
    ...(token?{Authorization:"Bearer "+token}:{})},body:body?JSON.stringify(body):undefined});
  const raw=await res.text(); if(res.status!==expected) throw Error(route+" "+res.status+" (expected "+expected+")"); const data=raw?JSON.parse(raw):{};
  assert.equal(res.status,expected,route+" "+(data.detail??data.title??""));
  return data;
}
const csv=(rows)=>"\uFEFF"+[Object.keys(rows[0]),...rows.map(Object.values)].map(r=>r.map(v=>JSON.stringify(v??"")).join(",")).join("\n");
async function session(n){
  token=(await call("auth/login",{userId:"CT0898"+String(n).padStart(2,"0"),password})).accessToken;
  const progress=await call("gpa/progress");
  assert.equal(progress.programName,"FR12 TEST "+n);
  await call("simulation/initialize",{});
  
  const {goal,rowVersion}=await call("simulation/dashboard");
  const courses=collectCourses(goal,progress).courses.map(({courseId})=>({courseId}));
  assert.equal(courses.length,n===15?16:n*2);
  if(n===15){assert.equal(goal.knownCredits,46);assert.equal(goal.knownWeightedPoints,141.5);}
  return {courses,rowVersion,targetGpa:n===15?3.4:3.75,totalCredits:n===15?94:n*9,mode:"INCLUDE_PROPOSED"};
}
const root="optimization-plans",opt="grade-optimization/";
const create=(p,name="UC02")=>({ticket:p.savePreview.ticket,name});
const version=p=>({rowVersion:p.rowVersion});
const save=async p=>call(root,create(p));
const item=p=>root+"/"+p.id;
const compare=plans=>call(root+"/compare",{ids:plans.map(x=>x.id)});
const locks=req=>req.courses.slice(2,6).map(x=>({...x,letterGrade:"C"}));
const baseline=req=>({...req,scenarioType:"FIXED_DISTRIBUTION",adjustmentMode:"KEEP_DISTRIBUTION",lockedGrades:[],
    courses:req.courses.map(x=>({...x,baselineLetter:"A+"})),gradeDistribution:[{letterGrade:"A+",credits:req.courses.length*3}]});
assert.equal((await fetch(base+root)).status,401);
const req=await session(15);
const sim=await call("simulation/dashboard"), transcript=await call("gpa/dashboard");
const original=await call(opt+"what-if",baseline(req));
const scope={...req,lockedGrades:locks(req),originalTicket:original.savePreview.ticket};
const scan=await call(opt+"improvement-scan",scope);
assert.equal(scan.missingWeightedPoints,10.1);
assert.equal(scan.priority[0].currentLetterGrade,"C");
const result=await call(path,scope);
console.log("FR12",result.recommendations.map(r=>[r.solverStatus,r.savePreview?.strategy]));
const r=result.recommendations[0];
assert.equal(r.totalWeightedPointGain,12.8);
assert.ok(Math.abs(r.newMaxAchievableGpa-322.3/94)<1e-10);
const request={...create(r,"UC02 <b>kiểm thử</b>"),activate:true};
await call(root,{...request,predictedGpa:4},400);
const [a,b]=await Promise.all([call(root,request),call(root,request)]);
assert.equal(a.id,b.id);
const restored=(await call(item(a)+"/restore-preview",{})).plan;
if(process.argv.includes("--fr14")){
  const conversationId=crypto.randomUUID();
  const ask=async (message,id=conversationId)=>(await call("chatbot/messages",{conversationId:id,message})).messages[0].text;
  assert.match(await ask("Xin chào"),/Ruby-bot/);
  assert.match(await ask("GPA hiện tại của em là bao nhiêu?"),/3[,.]08.+46 tín chỉ/);
  assert.match(await ask("Thế mạnh và điểm yếu của tôi là gì?"),/Thế mạnh|Cần cải thiện|chưa đủ|Chưa đủ/);
  assert.match(await ask("Kế hoạch GPA của tôi"),/94 tín chỉ/);
  assert.match(await ask("Em nên học môn tự chọn nào?"),/Chưa đủ dữ liệu/);
  assert.match(await ask("Nếu môn R15M018 được C thì em còn đạt GPA 3,4 không?"),/GPA dự kiến.*2 môn cải thiện/);
  assert.match(await ask("Còn B+ thì sao?",crypto.randomUUID()),/chưa xác định/);
  assert.match(await ask("Môn đó cần đạt điểm gì?"),/018.*mục tiêu C .*đã khóa/);
  assert.match(await ask("Còn nếu môn đó được B thì sao?"),/018 đạt B,.*GPA dự kiến/);
  assert.deepEqual((await call(item(a))).details,a.details);
  const fixed=await call(opt+"what-if",baseline(req));
  const plain=await call(root,{...create(fixed),activate:true});
  try{
    assert.match(await ask("Nếu được B thì sao?"),/Kế hoạch đang thực hiện đã thay đổi/);
    assert.match(await ask("Nếu môn R15M018 được B thì sao?"),/GPA dự kiến.*đạt mục tiêu/);
    await session(15);
    assert.match(await ask("Môn đó cần đạt điểm gì?"),/chưa xác định/);
  }finally{
    const previous=await call(item(a));
    await call(item(a)+"/activate",version(previous));
  }
  assert.deepEqual((await call(item(plain))).details,plain.details);
  assert.deepEqual(await call("simulation/dashboard"),sim);
  assert.deepEqual(await call("gpa/dashboard"),transcript);
  await session(5);
  assert.match(await ask("Môn đó cần đạt điểm gì?"),/chưa xác định/);
  assert.match(await ask("GPA hiện tại của em?"),/15 tín chỉ/);
  assert.doesNotMatch(await ask("Kế hoạch GPA của tôi"),/94 tín chỉ/);
  console.log("FR14: GPA, skills, electives, plan, What-if, retakes and account isolation OK");
  process.exit(0);
}
const reportPath=root+"/report";
async function readReport(body){
  const res=await fetch(base+reportPath,{method:"POST",headers:{"Content-Type":"application/json",
    Authorization:"Bearer "+token},body:JSON.stringify(body)});
  assert.equal(res.status,200);
  assert.match(res.headers.get("content-type"),/^text\/plain/);
  const text=await res.text();
  assert.match(text,/GPA dự kiến .*94 TC/);
  assert.equal(text.match(/\(đã khóa\)/g)?.length,4);
  assert.doesNotMatch(text,/CT089815|<b>/);
  if(process.env.FR13_TEST_MODEL){
    assert.match(text,/Gợi ý từ AI/);
    assert.doesNotMatch(text,/Không nhận được đầy đủ/);
  }
  return text;
}
await readReport({ticket:request.ticket});
await readReport({planId:a.id});
await call(reportPath,{ticket:request.ticket,planId:a.id},422);
await call(reportPath,{planId:a.id,predictedGpa:4},400);
if(process.argv.includes("--fr13")){
  assert.deepEqual(await call("simulation/dashboard"),sim);
  assert.deepEqual(await call("gpa/dashboard"),transcript);
  await session(5);
  await call(reportPath,{planId:a.id},404);
  await call(reportPath,{ticket:request.ticket},409);
  console.log("FR13 SQL/JWT: preview, saved plan, unchanged inputs, ownership OK");
  process.exit(0);
}
async function replay(plan){
  const [route,body]=replayRequest(plan,req.rowVersion);
  const result=await call(opt+route,body);
  const next=result.scenarios?.find(s=>s.scenarioType===plan.scenarioType)??result.recommendations?.[0]??result;
  assert.ok(next.savePreview,route);
  const snapshot=await call(root+"/preview",{ticket:next.savePreview.ticket});
  const constraints=p=>p.details.filter(c=>c.isLocked||c.isImprovement)
    .map(c=>[c.courseId,c.simulationCourseId,c.isLocked,c.isImprovement,c.suggestedGradeLetter]);
  assert.deepEqual(constraints(snapshot),constraints(plan));
  assert.equal(snapshot.effectiveTargetGpa,plan.effectiveTargetGpa);
  assert.equal(snapshot.predictedGpa,next.savePreview.predictedGpa);
  assert.deepEqual((await call(item(plan))).details,plan.details);
}
await replay(restored);
assert.deepEqual(restored.details,a.details);
assert.equal(restored.predictedGpa,r.predictedFinalGpa);
assert.equal(restored.totalGpaCredits,94);
assert.equal(restored.details.filter(x=>x.isLocked).length,4);
assert.equal(restored.improvementGain,12.8);
assert.equal(restored.details.length,18);
assert.ok(restored.details.slice(0,16).every(c=>c.originalGradeLetter==="A+"));
assert.ok(restored.details.slice(-2).every(c=>c.eligibilityStatus==="NEEDS_VERIFICATION"));
assert.deepEqual(restored.details.map(c=>[c.courseId,c.suggestedGradeLetter]),[...r.remainingCoursePlan,...r.improvementCourses].map(c=>[c.courseId,c.suggestedLetterGrade]));
const report=await call(item(a)+"/progress");
assert.ok(report.items.slice(-2).every(x=>x.status==="NOT_STARTED"));
assert.equal(report.projected,a.predictedGpa);
const copy=await call(item(a)+"/duplicate",version(a));
assert.equal(copy.details.length,18);
const edited=await call(item(copy),{...version(copy),name:"UC02 edit",description:"abc"},200,"PUT");
await call(item(copy)+"/archive",version(copy),409);
const other=await save(result.recommendations[1]);
await save(result.recommendations[2]);
const custom=(await call(preview,{...scope,selected:r.improvementCourses.map(c=>({studentCourseId:c.studentCourseId,letterGrade:"A"}))})).recommendations[0];
assert.equal((await save(custom)).improvementGain,11.4);
await Promise.all([edited,other].map(p=>call(item(p)+"/activate",version(p))));
const mine=await call(root);
assert.equal(mine.filter(x=>x.isActive).length,1);
assert.equal((await compare([a,edited])).plans.length,2);
assert.equal((await compare([a,edited,other])).plans.length,3);
await call(item(a)+"/archive",version(mine.find(x=>x.id===a.id)));
const basic=baseline(req);
await call(opt+"what-if",{...basic,rowVersion:"old"},422);
await call(opt+"what-if",{...basic,courses:[{courseId:-55,baselineLetter:"A+"}]},422);
const manual={...basic,courses:[...basic.courses.slice(0,-1),{simulationCourseId:-7,baselineLetter:"A+"}],
  draft:{rowVersion:req.rowVersion,changes:[{id:-7,course:{semesterId:sim.courses[0].semesterId,
    courseName:"UC02 môn nhập tay",credits:3,includeInGpa:true}}]}};
const manualPlan=await save(await call(opt+"what-if",manual));
assert.equal(manualPlan.details.at(-1).courseId,null);
assert.equal(manualPlan.details.at(-1).simulationCourseId,-7);
assert.equal((await call(item(manualPlan)+"/progress")).items.at(-1).status,"NEEDS_REVIEW");
const basePlan=await save(await call(opt+"what-if",basic));
assert.equal(basePlan.predictedGpa,333.5/94);
const fixed=await call(opt+"optimize",basic);
assert.ok(fixed.savePreview); await replay(await save(fixed));
const adjusted=await call(opt+"what-if",{...basic,adjustmentMode:"REBALANCE",lockedGrades:[{...req.courses[0],letterGrade:"A"}]});
const balanced=await save(adjusted);
assert.equal(balanced.details.filter(c=>c.isLocked).length,1);
await replay(balanced);
const keep=await save(await call(opt+"what-if",{...basic,lockedGrades:[{...req.courses[0],letterGrade:"A+"}]}));
assert.equal(keep.optimizationMode,"KEEP_DISTRIBUTION");
assert.equal(keep.details[0].isLocked,true);
assert.ok(keep.details.every(c=>["Gánh điểm","Phòng thủ","Ổn định","Chưa đủ dữ liệu"].includes(c.strategyTag)));
await replay(keep);
const scenarios=await call(opt+"scenarios",{...req,safetyMargin:.05});
for(const s of scenarios.scenarios){
  console.log(s.scenarioType,s.solverStatus);
  if(s.isFeasible){
    const saved=await save(s);
    assert.equal(saved.predictedGpa,s.predictedGpa);
    await replay(saved);
  }
}
assert.deepEqual(await call("simulation/dashboard"),sim);
assert.deepEqual(await call("gpa/dashboard"),transcript);
await session(5);
await call(reportPath,{planId:a.id},404);
await call(reportPath,{ticket:request.ticket},409);
await call(root+"/preview",{ticket:request.ticket},409);
await call(item(a),undefined,404);
await call(item(a)+"/duplicate",version(a),404);
await call(item(a)+"/activate",version(a),404);
await call(root,request,409);
await session(15);
assert.deepEqual((await call(item(a))).details,a.details);
console.log("SQL/JWT, exact snapshot, ownership, concurrent writes, relogin OK",a.id);
const times=[];
for(const n of [5,10,20,40]){
 const input=baseline({...await session(n),targetGpa:3});
 let prev=await save(await call(opt+"what-if",input));
 for(let trial=0;trial<6;trial++){
  const start=performance.now();
  const optimized=await call(opt+"optimize",input);
  assert.ok(optimized.isFeasible);
  const mid=performance.now();
  const response=await call(opt+"what-if",{...input,adjustmentMode:"REBALANCE",
    lockedGrades:[{courseId:input.courses[0].courseId,letterGrade:"B"}]});
  const end=performance.now();
  if(!response.savePreview){
    assert.equal(response.solverStatus,"UNKNOWN",response.businessStatus);
    console.log("Bench UNKNOWN",n*2,trial,Math.round(end-mid));
  }
  // Benchmark persistence separately on a validated baseline if solving timed out.
  const validated=response.savePreview?response:await call(opt+"what-if",input);
  const t=performance.now(),plan=await save(validated),s=performance.now();
  await call(item(plan));
  const d=performance.now();
  await compare([prev,plan]);
  const c=performance.now();
  await call(item(plan)+"/progress");
  times.push({courses:n*2,trial,optimize:mid-start,whatIf:end-mid,solver:response.solverStatus,
    save:s-t,detail:d-s,compare:c-d,progress:performance.now()-c});
  prev=plan;
 }
 console.log("Bench",n*2);
 await writeFile("uc02-performance.csv",csv(times));
}
