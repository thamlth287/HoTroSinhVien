import test from "node:test";
import assert from "node:assert/strict";
import { effortFor, visibleCourses } from "../HoTroSinhVien/wwwroot/js/affinity-model.mjs";

test("changing GPA option reuses course without modifying it", () => {
  const c = Object.freeze({expectedGrade:3, effortCost:2});
  assert.deepEqual(effortFor(c,3.5),{gap:.5,effort:1});
  assert.deepEqual(effortFor(c,2),{gap:0,effort:0});
  assert.deepEqual(effortFor(c,null),{gap:null,effort:null});
});
test("missing differs from zero", () => {
  assert.equal(effortFor(null,4).effort,null);
  assert.deepEqual(effortFor({expectedGrade:0,effortCost:null},4),{gap:4,effort:null});
});
test("sort null last and filter independently", () => {
  const a = {expectedGrade:null,confidenceLevel:"NO_MAPPING"};
  const b = {expectedGrade:0,confidenceLevel:"LIMITED",courseType:"ELECTIVE"};
  const c = {expectedGrade:4,confidenceLevel:"SUFFICIENT"};
  const rows = [a,b,c];
  assert.deepEqual(visibleCourses(rows,"","expectedGrade"),[c,b,a]);
  assert.deepEqual(visibleCourses(rows,"MISSING","expectedGrade"),[b]);
  assert.deepEqual(visibleCourses(rows,"ELECTIVE","expectedGrade"),[b]);
  assert.deepEqual(rows,[a,b,c]);
});
