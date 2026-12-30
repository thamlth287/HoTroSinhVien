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
  await call("simulation/initialize",{});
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
function check(result,request){
  assert.equal(result.scenarios.length,3);
  for(const s of result.scenarios){
    if(!s.isFeasible){assert.equal(s.predictedGpa,null);continue;}
    assert.deepEqual(s.courses.map(c=>c.courseId).sort(),request.courses.map(c=>c.courseId).sort());
    const points=s.courses.reduce((total,c)=>total+c.credits*c.suggestedGradePoint,141.5);
    assert.ok(points+1e-8>=s.effectiveTargetGpa*request.totalCredits);
    assert.ok(Math.abs(points/request.totalCredits-s.predictedGpa)<1e-9);
    if(s.maxEffort!=null)assert.ok(s.totalEstimatedEffort<=s.maxEffort+1e-9);
  }
}
assert.equal((await fetch(base+path,{method:"POST"})).status,401);
const big=await session(80);
for(const n of [10,20,40,60,80]){
  const req=scope(big,n,Math.floor((141.5+3*n*3.65)*100/(46+3*n))/100);
  for(let run=0;run<=20;run++){
    const start=performance.now();
    const result=await call(path,req);
    const http=performance.now()-start;
    check(result,req);
    const [m,s,w]=result.scenarios;
    timings.push({n,run,http,server:result.totalTimeMs,prep:result.preparationMs,min:m.solveTimeMs,safe:s.solveTimeMs,weak:w.solveTimeMs,
      validation:m.validationMs+s.validationMs+w.validationMs,M:m.solverStatus,S:s.solverStatus,W:w.solverStatus});
  }
  await writeFile("fr10-performance.csv",csv(timings));
  const warm=timings.filter(t=>t.n===n&&t.run).map(t=>t.http).sort((a,b)=>a-b);
  console.log(n,(warm[9]+warm[10])/2,warm[18],warm.filter(x=>x>2000).length);
}
const data=await session(16);
const req=scope(data,16,3.4);
const result=await call(path,req);
check(result,req);
assert.ok(Math.abs(result.maxAchievableGpa-333.5/94)<1e-10);
const other=await call(path,{...req,safetyMargin:.10});
check(other,req);
const [m,s,w]=result.scenarios;
const all=[m,s,w,other.scenarios[1]];
await writeFile("fr10-scenarios.csv",csv(all.map(({scenarioType,solverStatus,effectiveTargetGpa,predictedGpa,totalEstimatedEffort,improvedCourseCount,gradeDistribution})=>({
  scenarioType,solverStatus,effectiveTargetGpa,predictedGpa,totalEstimatedEffort,improvedCourseCount,credits:gradeDistribution.map(g=>g.letterGrade+"="+g.credits).join(" ")
}))));
await writeFile("fr10-course-comparison.csv",csv(m.courses.map((c,i)=>({id:c.courseId,code:c.courseCode,name:c.courseName,credits:c.credits,
  min:c.suggestedLetterGrade,safe:s.courses[i]?.suggestedLetterGrade,weak:w.courses[i]?.suggestedLetterGrade}))));
assert.ok(all.every(s=>s.isFeasible),all.map(s=>s.solverStatus).join());
assert.deepEqual(all.map(s=>Math.round((94*s.effectiveTargetGpa-141.5)*10)),[1781,1828,1781,1875]);
assert.equal((await call(path,{...req,mode:"VERIFIED_ONLY"})).scenarios[0].solverStatus,"INSUFFICIENT_DATA");
assert.equal((await call("simulation/dashboard")).rowVersion,data.rowVersion);
