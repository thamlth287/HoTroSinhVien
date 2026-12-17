import test from "node:test";
import assert from "node:assert/strict";
import {equivalent,improvementRequest} from "../HoTroSinhVien/wwwroot/js/grade-improvement.mjs";

test("Giữ khóa và bản nháp, bỏ điểm và chi phí từ dòng hiển thị",()=>{
  const source={courses:[{simulationCourseId:-2,credits:9,estimatedEffort:1}],draft:{},rowVersion:"v",lockedGrades:[{simulationCourseId:-2,letterGrade:"C"}],safetyMargin:.1};
  const r=improvementRequest(source,"VERIFIED_ONLY",true,1,4,[]);
  assert.equal(r.scenarioType,"SAFE");
  assert.equal(r.safetyMargin,.1);
  assert.equal(r.courses[0].simulationCourseId,-2);
  assert.equal(r.courses[0].credits,undefined);
  assert.equal(r.courses[0].estimatedEffort,undefined);
  assert.deepEqual(r.lockedGrades,source.lockedGrades);
  assert.deepEqual(r.selected,[]);
  assert.equal(r.maxCredits,4);
  assert.equal(improvementRequest(source,"VERIFIED_ONLY",false).safetyMargin,undefined);
});
test("Chỉ gộp khi cả phần học cải thiện và phần còn lại trùng nhau",()=>{
  const a={isFeasible:true,improvementCourses:[{studentCourseId:1,suggestedLetterGrade:"A"}],remainingCoursePlan:[{simulationCourseId:-2,suggestedLetterGrade:"B"}]};
  const b=structuredClone(a);
  assert.ok(equivalent(a,b));
  b.remainingCoursePlan[0].suggestedLetterGrade="A";
  assert.ok(!equivalent(a,b));
  assert.ok(!equivalent(a,{...a,isFeasible:false}));
});
