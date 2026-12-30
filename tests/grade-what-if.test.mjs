import test from "node:test";
import assert from "node:assert/strict";
import {originalRequest,whatIfRequest,latestOnly,delayMs} from "../HoTroSinhVien/wwwroot/js/grade-what-if.mjs";

const items=[{course:{courseId:1,credits:3},grade:{letterGrade:"A"}},
  {course:{simulationCourseId:-1,credits:2,replacement:true},grade:{letterGrade:"B+"}}];
test("fixed plan keeps credit quotas and identifies manual drafts separately",()=>{
  const base=originalRequest(items,{scenarioType:"FIXED_DISTRIBUTION"});
  assert.equal(base.adjustmentMode,"KEEP_DISTRIBUTION");
  assert.deepEqual(base.gradeDistribution,[{letterGrade:"A",credits:3},{letterGrade:"B+",credits:2}]);
  const locks=new Map([["1:","A+"],[":-1","C"]]);
  const copy=structuredClone(base);
  const req=whatIfRequest(base,locks,"REBALANCE");
  assert.equal(req.lockedGrades[1].simulationCourseId,-1);
  assert.equal(req.courses[1].replacement,true);
  locks.delete("1:");
  assert.equal(whatIfRequest(base,locks,"REBALANCE").lockedGrades.length,1);
  locks.clear();
  assert.deepEqual(whatIfRequest(base,locks,base.adjustmentMode).lockedGrades,[]);
  assert.deepEqual(base,copy);
});
test("SAFE retains target and margin, rejects obsolete subject keys",()=>{
  const req=originalRequest(items,{scenarioType:"SAFE",targetGpa:3.4,safetyMargin:.1});
  assert.equal(req.adjustmentMode,"REBALANCE");
  assert.equal(req.safetyMargin,.1);
  assert.equal(req.gradeDistribution,undefined);
  assert.throws(()=>whatIfRequest(req,new Map([["99:","B"]]),"REBALANCE"));
});
test("rapid changes cancel timers and ignore in-flight stale results",async()=>{
  const queue=latestOnly();
  assert.ok(delayMs>=350 && delayMs<=500);
  const old=await new Promise(resolve=>queue.schedule(resolve,0));
  queue.schedule(()=>assert.fail("obsolete timer"),delayMs);
  const latest=await new Promise(resolve=>queue.schedule(resolve,0));
  assert.equal(old(),false);
  assert.equal(latest(),true);
  queue.clear();
  assert.equal(latest(),false);
});
