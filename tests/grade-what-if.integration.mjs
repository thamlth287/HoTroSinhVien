// Isolated FR09 SQL fixture only. Start the test backend on loopback and set FR09_TEST_PASS.
import assert from "node:assert/strict";
import { writeFile } from "node:fs/promises";
import { collectCourses } from "../HoTroSinhVien/wwwroot/js/gpa-planner.mjs";

const base = "http://127.0.0.1:5297/api/";
const password = process.env.FR09_TEST_PASS;
assert.ok(password);
const path = "grade-optimization/scenarios";
let token;
async function call(route, body, expected=200) {
  const res = await fetch(base+route,{method:body?"POST":"GET",headers:{"Content-Type":"application/json",
    ...(token?{Authorization:"Bearer "+token}:{})},body:body?JSON.stringify(body):undefined});
  const data = await res.json();
  assert.equal(res.status,expected,route+" "+(data.detail??data.title??""));
  return data;
}
async function session(size) {
  token = (await call("auth/login",{userId:size===80?"CT089995":"CT089994",password})).accessToken;
  const progress=await call("gpa/progress");
  assert.equal(progress.programName,"FR10 TEST "+size);

  const dashboard=await call("simulation/dashboard");
  const {goal,rowVersion}=dashboard;
  assert.equal(goal.knownCredits,46);
  assert.equal(goal.knownWeightedPoints,141.5);
  const model=collectCourses(goal,progress);
  assert.equal(model.courses.length,size);
  return {goal,rowVersion,model};
}
const options=(rowVersion,totalCredits,targetGpa)=>({rowVersion,totalCredits,targetGpa,mode:"INCLUDE_PROPOSED"});
const csv=(rows)=>"\uFEFF"+[Object.keys(rows[0]),...rows.map(Object.values)].map(r=>r.map(v=>JSON.stringify(v??"")).join(",")).join("\n");
const timings=[];
const scope=(data,n,targetGpa,safetyMargin=.05)=>({
  ...options(data.rowVersion,46+3*n,targetGpa),safetyMargin,
  courses:data.model.courses.slice(0,n).map(({courseId,simulationCourseId,replacement})=>({courseId,simulationCourseId,replacement:!!replacement}))
});
const endpoint="grade-optimization/what-if";
const lock=(c,letterGrade)=>({courseId:c.courseId,simulationCourseId:c.simulationCourseId,letterGrade});
function original(req,s) {
  assert.ok(s.isFeasible,[s.scenarioType,s.solverStatus,...s.warnings].join(" "));
  return {...req,scenarioType:s.scenarioType,lockedGrades:[],
    courses:req.courses.map((c,i)=>({...c,baselineLetter:s.courses[i].suggestedLetterGrade}))};
}
assert.equal((await fetch(base+endpoint,{method:"POST"})).status,401);
const data=await session(16);
const before=await call("simulation/dashboard");
const req=scope(data,16,3.4);
const scenarios=(await call(path,req)).scenarios;
const [min,safe,weak]=scenarios.map(s=>original(req,s));
const rows=[];
async function check(name,plan,lockedGrades,expected) {
  const r=await call(endpoint,{...plan,lockedGrades});
  assert.equal(r.businessStatus,expected,name+" "+r.businessStatus);
  if(r.isFeasible) {
    assert.ok(r.newGpa>=r.effectiveTargetGpa);
    const weighted=r.courses.reduce((a,c)=>a+c.credits*c.newGradePoint,141.5);
    assert.ok(Math.abs(weighted/94-r.newGpa)<1e-9);
    for(const l of lockedGrades) assert.equal(r.courses.find(c=>c.courseId===l.courseId).newLetterGrade,l.letterGrade);
  } else assert.equal(r.newGpa,null);
  rows.push({name,business:r.businessStatus,solver:r.solverStatus,locked:r.lockedCredits,gpa:r.newGpa,max:r.maxAchievableGpa,
    missing:r.missingWeightedPoints,before:r.originalEstimatedEffort,after:r.newEstimatedEffort,ms:r.totalTimeMs});
  return r;
}
const c=req.courses;
const none=await check("original",min,[],"ORIGINAL_PLAN");
assert.equal(none.originalGpa,none.newGpa);
const pair=[lock(c[2],"B+"),lock(c[3],"B")];
const two=await check("two",min,pair,"OK");
assert.equal(two.bounds.lockedWeightedPoints,19.5);
assert.equal(two.bounds.requiredRemainingPoints,158.6);
assert.equal(two.unlockedCredits,42);
assert.ok(Math.abs(two.requiredAverageUnlocked-158.6/42)<1e-10);
await writeFile("fr11-course-comparison.csv",csv(two.courses));
const low=await check("12C",min,c.slice(2,6).map(x=>lock(x,"C")),"GPA_UNREACHABLE");
assert.ok(Math.abs(low.maxAchievableGpa-309.5/94)<1e-10);
const four=[lock(c[0],"C")];
await check("4C",min,four,"OK");
await check("safe05",safe,four,"OK");
const safe10=original({...req,safetyMargin:.10},(await call(path,{...req,safetyMargin:.10})).scenarios[1]);
await check("safe10",safe10,four,"SAFETY_MARGIN_UNREACHABLE");
await check("all",min,c.map(x=>lock(x,"A")),"ALL_COURSES_LOCKED");
await check("rounded",safe,c.map(x=>lock(x,"A")),"SAFETY_MARGIN_UNREACHABLE");
const fixed={...min,scenarioType:"FIXED_DISTRIBUTION",courses:c.map((x,i)=>({...x,baselineLetter:i>=1&&i<=5?"B+":"A"})),
  gradeDistribution:[{letterGrade:"A",credits:34},{letterGrade:"B+",credits:14}]};
await check("notInQuota",fixed,four,"DISTRIBUTION_CONFLICT");
await check("overQuota",fixed,c.slice(2,7).map(x=>lock(x,"B+")),"DISTRIBUTION_CONFLICT");
await check("keep",fixed,[lock(c[2],"A")],"OK");
await check("weak",weak,pair,"OK");
await check("duplicate",min,[pair[0],pair[0]],"INVALID_LOCK");
await check("foreign",min,[{simulationCourseId:9999999,letterGrade:"A"}],"INVALID_LOCK");
await call(endpoint,{...min,rowVersion:"expired"},422);
await call(endpoint,{...min,courses:[{...min.courses[0],simulationCourseId:9999999},...min.courses.slice(1)]},422);
assert.deepEqual(await call("simulation/dashboard"),before);
await writeFile("fr11-what-if.csv",csv(rows));
console.log("Checked",rows.length);
const big=await session(80);
for(const n of [10,20,40,60,80]){
  const q=scope(big,n,Math.floor((141.5+3*n*3.65)*100/(46+3*n))/100);
  const plan=original(q,(await call(path,q)).scenarios[0]);
  for(const percent of [0,10,25,50,100]){
    const count=Math.round(n*percent/100);
    const locks=plan.courses.slice(0,count).map(x=>lock(x,x.baselineLetter));
    if(count>0 && count<n) locks[0].letterGrade="A+";
    for(let trial=0;trial<5;trial++){
      const start=performance.now();
      const r=await call(endpoint,{...plan,lockedGrades:locks});
      const http=performance.now()-start;
      assert.equal(r.lockedCourseCount,count);
      timings.push({n,percent,count,trial,prep:r.preparationMs,model:r.modelMs,solver:r.solveTimeMs,
        validator:r.validationMs,server:r.totalTimeMs,http,status:r.solverStatus,business:r.businessStatus});
    }
    await writeFile("fr11-performance.csv",csv(timings));
  }
  console.log("bench",n);
}

const summary=[];
for(const n of [10,20,40,60,80]) for(const percent of [0,10,25,50,100]) {
  const sample=timings.filter(t=>t.n===n&&t.percent===percent);
  const row={n,percent,count:sample[0].count,above2s:sample.filter(t=>t.http>2000).length};
  for(const state of ["NOT_RUN","OPTIMAL","FEASIBLE","UNKNOWN"])
    row[state]=sample.filter(t=>t.status===state).length;
  for(const k of ["prep","model","solver","validator","server","http"]){
    const sorted=sample.map(t=>t[k]).sort((a,b)=>a-b);
    row[k+"Median"]=sorted[Math.floor(sorted.length/2)];
    row[k+"P95"]=sorted[Math.ceil(sorted.length*.95)-1];
  }
  summary.push(row);
}
await writeFile("fr11-performance-summary.csv",csv(summary));
