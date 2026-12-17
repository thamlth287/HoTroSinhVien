import test from "node:test";
import assert from "node:assert/strict";
import { collectCourses, allocate, simulationScope } from "../HoTroSinhVien/wwwroot/js/gpa-planner.mjs";

const scales = [4,3.8,3.5,3,2].map((gradePoint,i) => ({
  gradePoint, letterGrade:["A+","A","B+","B","C"][i], isPassed:true, minScore:9-i
}));
const goal = {knownCredits:46, knownWeightedPoints:141.5, courses:[]};
const course = (id,credits=3) => ({courseId:id, name:"M"+id, code:"C"+id, countsTowardGpa:true, credits, status:"NOT_TAKEN"});
const program = (required,groups=[]) => ({semesters:[{semesterNo:3, required, groups}]});
const row = {simulationCourseId:33, sourceStudentCourseId:50, includeInGpa:true,
  name:"M1", code:"C1", credits:3, status:"PENDING"};

test("Empty simulation, non-GPA subjects and partial drafts", () => {
  const progress = program([course(1),course(2),{...course(3),countsTowardGpa:false}]);
  assert.equal(collectCourses(goal,progress).listed,6);
  assert.equal(collectCourses({...goal,courses:[row]},progress).listed,6);
  assert.equal(collectCourses({...goal,courses:[row]},null).listed,3);
  assert.equal(collectCourses({...goal,courses:[{...row,status:"PASSED",grade4:3}]},progress).listed,3);
});
test("Only selected electives and active track", () => {
  const progress = program([course(2)],[{creditsRequired:3, creditsEarned:0, options:[course(3),course(4)]}]);
  progress.otherTrack = [course(1)];
  const draft = {...goal,courses:[row]};
  assert.equal(collectCourses(draft,progress).missing,3);
  assert.equal(collectCourses(draft,progress,new Set([3])).listed,6);
});
test("Retakes replace existing points and credits", () => {
  const model = collectCourses({...goal,courses:[{...row,status:"PASSED",grade4:2}]},program([course(1)]),new Set(["retry-33"]));
  assert.equal(model.known+model.listed,46);
  assert.equal(model.points,135.5);
  const failed = collectCourses({...goal,courses:[{...row,status:"FAILED",grade4:0}]},program([course(1)]));
  assert.equal(failed.known+failed.listed,46);
});
for (const listed of [0,45,48,51]) {
  test("94 total credits with "+listed+" listed", () => {
    const m = collectCourses(goal,program(Array.from({length:listed/3},(_,i)=>course(i))));
    const {plans,needed} = allocate(m,scales,3.4,94);
    assert.ok(Math.abs(needed-178.1/48)<1e-10);
    assert.ok(plans.length);
    assert.equal(new Set(plans.map(p=>p.label)).size,plans.length);
    for (const p of plans) {
      assert.equal(p.items.length,listed/3);
      if (listed===48) {
        const actual = (141.5+p.items.reduce((n,i)=>n+i.grade.gradePoint*i.course.credits,0))/94;
        assert.ok(actual>=3.4);
        assert.equal(actual,p.predicted);
      }
    }
    assert.equal(allocate(m,scales,4,94).plans.length,0);
  });
}
test("DP finds 3+2 instead of a greedy 4+3 and rounds up unreachable sums", () => {
  const m = collectCourses({knownCredits:0,knownWeightedPoints:0,courses:[]},program([course(1,4),course(2,3),course(3,2)]));
  const levels = [scales[0],scales[3]];
  for(const [target,expected] of [[3.55,5],[3.1,2]]) {
    const p=allocate(m,levels,target,9).plans.at(-1);
    assert.equal(p.items.filter(i=>i.grade.gradePoint===4).reduce((n,i)=>n+i.course.credits,0),expected);
  }
});

test("Surplus courses allow a better split than the first subset", () => {
  const m = collectCourses({knownCredits:0,knownWeightedPoints:0,courses:[]},
    program([course(1,4),course(2,4),course(3,3),course(4,3),course(5,2)]));
  const p = allocate(m,[scales[0],scales[3]],3.375,8).plans.at(-1);
  assert.equal(p.label,"3 TC đạt A+ và 5 TC đạt B");
  assert.equal(p.predicted,3.375);
  assert.equal(p.items.filter(i=>i.grade).length,3);
});

test("Manual 94-credit scenario only includes explicitly selected subjects", () => {
  const model = collectCourses(goal,program(Array.from({length:17},(_,i)=>course(i))));
  assert.equal(simulationScope(model,94,new Set()).listed,0);
  const selection = new Set(model.courses.slice(1));
  const scope = simulationScope(model,94,selection);
  assert.equal(scope.listed,48);
  assert.equal(scope.outside[0],model.courses[0]);
  assert.equal(model.listed,51);
  assert.ok(allocate(scope,scales,3.4,94).plans.every(p=>p.items.every(i=>selection.has(i.course))));
});
test("A credit conflict is held for review and never automatically retaken", () => {
  const progress = program([{...course(1), matchStatus:"NEEDS_REVIEW"}]);
  const model = collectCourses({...goal,courses:[{...row,credits:4,status:"PASSED",grade4:3}]},progress);
  assert.equal(model.listed,0);
  assert.equal(model.issues.length,1);
  assert.equal(model.known,46);
});
