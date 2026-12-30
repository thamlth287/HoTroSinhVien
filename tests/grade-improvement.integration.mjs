// Isolated FR12 SQL fixture only. Start the test backend on loopback and set FR09_TEST_PASS.
import assert from "node:assert/strict";
import { writeFile } from "node:fs/promises";
import { collectCourses } from "../HoTroSinhVien/wwwroot/js/gpa-planner.mjs";

const base = "http://127.0.0.1:5297/api/";
const password = process.env.FR09_TEST_PASS;
assert.ok(password);
const path="grade-optimization/improvement-recommendations",preview="grade-optimization/improvement-preview";
let token;
async function call(route, body, expected=200) {
  const res = await fetch(base+route,{method:body?"POST":"GET",headers:{"Content-Type":"application/json",
    ...(token?{Authorization:"Bearer "+token}:{})},body:body?JSON.stringify(body):undefined});
  const data = await res.json();
  assert.equal(res.status,expected,route+" "+(data.detail??data.title??""));
  return data;
}
const reportPrefix=process.env.UC02_BENCH==="1"?"uc02-":"";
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
assert.equal((await fetch(base+path,{method:"POST"})).status,401);
const req=await session(15);
const before=await call("simulation/dashboard");
const lock=(c,letterGrade)=>({...c,letterGrade});
req.lockedGrades=req.courses.slice(2,6).map(c=>lock(c,"C"));
const result=await call(path,req);
console.log("Candidate count",result.needsVerificationCount,result.recommendations.map(r=>r.solverStatus));
assert.equal(result.missingWeightedPoints,10.1);
assert.ok(Math.abs(result.originalMaxAchievableGpa-309.5/94)<1e-10);
const candidates=result.candidateCourses;
const choose=end=>({studentCourseId:candidates.find(x=>x.courseCode.endsWith(end)).studentCourseId,letterGrade:"A"});
const a=choose("001"),b=choose("002");
const tryPlan=async selected=>(await call(preview,{...req,selected})).recommendations[0];
const both=await tryPlan([a,b]);
assert.equal(both.totalWeightedPointGain,11.4);
assert.equal(both.improvementCredits,7);
assert.ok(Math.abs(both.newMaxAchievableGpa-320.9/94)<1e-10);
assert.equal((await tryPlan([a])).remainingMissingPoints,2.9);
assert.equal((await tryPlan([b])).remainingMissingPoints,5.9);
for(const plan of [...result.recommendations,both]){
  assert.ok(plan.isFeasible,plan.solverStatus);
  const points=plan.remainingCoursePlan.reduce((s,c)=>s+c.credits*c.suggestedGradePoint,141.5+plan.totalWeightedPointGain);
  assert.ok(Math.abs(points/94-plan.predictedFinalGpa)<1e-10);
  assert.ok(points>=319.6-1e-9);
  for(const l of req.lockedGrades)assert.equal(plan.remainingCoursePlan.find(c=>c.courseId===l.courseId).suggestedLetterGrade,"C");
}
await writeFile(reportPrefix+"fr12-candidates.csv",csv(candidates.map(({options,warnings,suggested,...c})=>({...c,letters:options.map(o=>o.letterGrade).join(" ")}))));
await writeFile(reportPrefix+"fr12-recommendations.csv",csv([...result.recommendations,both].map(({improvementCourses,remainingCoursePlan,warnings,savePreview,...r})=>({...r,chosen:improvementCourses.map(c=>c.courseCode+" "+c.suggestedLetterGrade).join(" ")}))));
await writeFile(reportPrefix+"fr12-course-comparison.csv",csv(req.courses.map(({courseId},i)=>({code:both.remainingCoursePlan[i].courseCode,locked:req.lockedGrades.find(l=>l.courseId===courseId)?.letterGrade,
  ...Object.fromEntries([...result.recommendations,both].map(r=>[r.strategyType,r.remainingCoursePlan[i].suggestedLetterGrade]))}))));
await call(preview,{...req,selected:[a,a]},422);
await call(preview,{...req,selected:[a,b],maxCredits:6},422);
await call(preview,{...req,selected:[{...a,letterGrade:"C"}]},422);
await call(path,{...req,rowVersion:"stale"},422);
await call(path,{...req,adjustmentMode:"KEEP_DISTRIBUTION"},422);
const safe={...req,scenarioType:"SAFE",safetyMargin:.1,lockedGrades:[lock(req.courses[0],"C")]};
assert.equal((await call(path,safe)).missingWeightedPoints,3.5);
assert.equal((await call(path,{...safe,safetyMargin:.05,lockedGrades:req.courses.map(c=>lock(c,"A"))})).missingWeightedPoints,.4);
assert.ok((await call(path,{...req,lockedGrades:[]})).recommendations.every(r=>r.solverStatus==="NOT_NEEDED"));
const relief=await call(path,{...req,lockedGrades:[],reducePressure:true});
assert.ok(relief.recommendations[0].isFeasible);
assert.ok(relief.recommendations[0].remainingCoursePlan.reduce((v,c)=>v+c.credits*c.suggestedGradePoint,0)<=173.30001);
assert.deepEqual(await call("simulation/dashboard"),before);
const timings=[];
for(const n of [5,10,20,40]){
  const scope=await session(n);
  await call(preview,{...scope,selected:[a]},422);
  for(let trial=0;trial<6;trial++){
    const start=performance.now(),r=await call(path,scope),http=performance.now()-start;
    assert.equal(r.needsVerificationCount,n);
    const [m,c,e]=r.recommendations;
    timings.push({n,remaining:n*2,trial,http,server:r.totalMs,transcript:r.transcriptMs,candidates:r.candidateMs,cost:r.costMs,
      ...Object.fromEntries([m,c,e].flatMap(s=>["solverStatus","modelMs","solveMs","validationMs"].map(k=>[s.strategyType+"_"+k,s[k]])))});
  }
  await writeFile(reportPrefix+"fr12-performance.csv",csv(timings));
  console.log(n,timings.filter(r=>r.n===n).map(r=>Math.round(r.http)));
}
