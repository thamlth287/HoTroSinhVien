import test from "node:test";
import assert from "node:assert/strict";
import {buildRequest, applyResult} from "../HoTroSinhVien/wwwroot/js/grade-optimization.mjs";
const items = [{course:{courseId:1,credits:3,expectedGrade:4},grade:{letterGrade:"A"}},
  {course:{simulationCourseId:-1,credits:3,replacement:true},grade:{letterGrade:"B+"}},
  {course:{courseId:3,credits:4}}];
test("scope excludes surplus and sends no inferred costs",()=>{
  const body=buildRequest(items,{mode:"VERIFIED_ONLY"});
  assert.equal(body.courses.length,2);
  assert.deepEqual(body.gradeDistribution,[{letterGrade:"A",credits:3},{letterGrade:"B+",credits:3}]);
  assert.equal(body.courses[1].simulationCourseId,-1);
  assert.ok(body.courses[1].replacement);
  assert.equal(body.courses[0].expectedGrade,undefined);
});
test("map by identity and retain baseline",()=>{
  const list=applyResult(items,{courses:[{simulationCourseId:-1,credits:3,suggestedLetterGrade:"A"},
    {courseId:1,credits:3,suggestedLetterGrade:"B+"}]});
  assert.equal(list[0].grade.letterGrade,"B+");
  assert.equal(items[0].grade.letterGrade,"A");
  assert.equal(list[2],items[2]);
});
test("reject incomplete or stale results",()=>{
  assert.throws(()=>applyResult(items,{courses:[]}));
  assert.throws(()=>applyResult(items,{courses:[{courseId:1,credits:4},{simulationCourseId:-1,credits:3}]}));
});
