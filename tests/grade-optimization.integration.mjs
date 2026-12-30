// Isolated FR09 SQL fixture only. Start the test backend on loopback and set FR09_TEST_PASS.
import assert from "node:assert/strict";
import { writeFile } from "node:fs/promises";
import { allocate, collectCourses } from "../HoTroSinhVien/wwwroot/js/gpa-planner.mjs";
import { buildRequest } from "../HoTroSinhVien/wwwroot/js/grade-optimization.mjs";
const base = "http://127.0.0.1:5297/api/";
const password = process.env.FR09_TEST_PASS;
assert.ok(password);
const path = "grade-optimization/optimize";
let token;
async function call(route, body, expected=200) {
  const res = await fetch(base+route,{method:body?"POST":"GET",headers:{"Content-Type":"application/json",
    ...(token?{Authorization:"Bearer "+token}:{})},body:body?JSON.stringify(body):undefined});
  const data = await res.json();
  assert.equal(res.status,expected,route+" "+(data.detail??data.title??""));
  return data;
}
async function session(size) {
  token = (await call("auth/login",{userId:size===80?"CT089993":"CT089992",password})).accessToken;
  const progress=await call("gpa/progress");
  assert.equal(progress.programName,"FR09 TEST "+size);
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
const measurements=[];
const bench=await session(80);
for (const n of [10,20,40,60,80]) {
  const courses=bench.model.courses.slice(0,n);
  const model={...bench.model,courses,listed:3*n};
  const total=46+3*n;
  const target=Math.floor((141.5+3*n*3.65)*100/total)/100;
  const plan=allocate(model,bench.goal.gradeScales,target,total).plans.find(p=>p.label.includes(" và "));
  const body=buildRequest(plan.items,options(bench.rowVersion,total,target));
  for(let run=0;run<=20;run++){
    const start=performance.now();
    const r=await call(path,body);
    const ms=performance.now()-start;
    measurements.push({n,run,prep:r.preparationMs,model:r.modelMs,solve:r.solveTimeMs,validate:r.validationMs,
      http:ms,status:r.solverStatus,personal:r.isPersonalized});
    assert.ok(r.isFeasible && r.predictedGpa>=target && r.courses.length===n);
    assert.ok(r.totalEstimatedEffort<=r.baselineEstimatedEffort);
  }
  const sample=measurements.filter(x=>x.n===n);
  const warm=sample.slice(1);
  const stats=["prep","model","solve","validate","http"].map(key=>{
    const a=warm.map(r=>r[key]).sort((a,b)=>a-b);
    return ((a[9]+a[10])/2).toFixed(2)+"/"+a[18].toFixed(2);
  });
  console.log(n,sample[0].http.toFixed(2),...stats,sample.filter(x=>x.http>2000).length,warm.filter(x=>x.status==="OPTIMAL").length);
}
await writeFile("fr09-performance.csv",csv(measurements));
const test=await session(16);
const plans=allocate(test.model,test.goal.gradeScales,3.4,94).plans;
const report=[];
for (const plan of plans) {
  const body=buildRequest(plan.items,options(test.rowVersion,94,3.4));
  const result=await call(path,body);
  assert.ok(result.isOptimal && Math.abs(result.predictedGpa-plan.predicted)<1e-10,JSON.stringify(result.warnings));
  for(const d of body.gradeDistribution)
    assert.equal(result.courses.filter(r=>r.suggestedLetterGrade===d.letterGrade).reduce((n,r)=>n+r.credits,0),d.credits);
  for(const [i,r] of result.courses.entries()){
    assert.equal(r.courseId,body.courses[i].courseId);
    report.push({plan:plan.label,gpa:result.predictedGpa,before:result.baselineEstimatedEffort,
      after:result.totalEstimatedEffort,reduction:result.effortReductionPercent,code:r.courseCode,course:r.courseName,
      credits:r.credits,baseline:body.courses[i].baselineLetter,optimized:r.suggestedLetterGrade,
      source:r.costSource,expected:r.expectedGrade,tag:r.strategyTag});
  }
  console.log(plan.label,result.predictedGpa,result.baselineEstimatedEffort,result.totalEstimatedEffort,result.effortReductionPercent);
}
assert.equal(plans.length,5);
await writeFile("fr09-plans.csv",csv(report));
const request=buildRequest(plans[1].items,options(test.rowVersion,94,3.4));
const verified=await call(path,{...request,mode:"VERIFIED_ONLY"});
assert.equal(verified.solverStatus,"BASIC");
assert.equal(verified.isPersonalized,false);
const injected=await call(path,{...request,studentId:"CT089993",cost:0,expectedGrade:4});
assert.equal(injected.courses.length,16);
const bad=structuredClone(request);
bad.courses[0].courseId=bench.model.courses[0].courseId;
const rejected=await fetch(base+path,{method:"POST",headers:{Authorization:"Bearer "+token,
  "Content-Type":"application/json"},body:JSON.stringify(bad)});
assert.ok([400,403,404,422].includes(rejected.status));
const preview=structuredClone(request);
preview.draft={rowVersion:test.rowVersion,changes:[{id:-1,course:{courseName:"FR09 Draft",credits:4,
  semesterId:(await call("gpa/semesters"))[0].semesterId,includeInGpa:true}}]};
const first=preview.courses.find((c,i)=>plans[1].items[i].course.credits===4);
delete first.courseId;
first.simulationCourseId=-1;
const draftResult=await call(path,preview);
assert.ok(draftResult.courses.some(c=>c.simulationCourseId===-1 && c.costSource==="MEDIAN"));
assert.equal((await call("simulation/dashboard")).rowVersion,test.rowVersion);
token=null;
await call(path,request,401);
console.log("JWT, scope, preview, verified fallback OK");
