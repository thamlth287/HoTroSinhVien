import {plan,compareCourses} from "../HoTroSinhVien/wwwroot/js/graduation.mjs";
import test from "node:test";
import assert from "node:assert/strict";

function demo(total=100){
  const scale=["C","B","A"].map((letterGrade,i)=>({letterGrade,gradePoint:i+2,minScore:5+i*2}));
  const grades=[{credits:85,grade4:3,letterGrade:"B"},{credits:5,grade4:1,letterGrade:"D"}]
    .map((g,i)=>({...g,courseId:i+1,courseName:"M"+i,studentCourseId:i+1,status:"PASSED",
      includeInGpa:true,isOfficial:true,group:"T"}));
  const required=grades.map(g=>({...g,name:g.courseName,countsTowardGpa:true}));
  required.push({name:"Next",courseId:3,credits:10,countsTowardGpa:true,status:"NOT_TAKEN"});
  return {grades,scale,groups:{Next:"T"},cap:4,excluded:[],
    program:{totals:{requiredCredits:total},semesters:[{semesterNo:1,required,groups:[]}]}};
}
test("3.20 needs improvement and exactly five percent is allowed",()=>{
  const d=demo();d.grades[0].grade4=3.1;
  const p=plan(d,3.2);
  assert.equal(p.extra,5);assert.equal(p.credits,100);assert.equal(p.projected,3.235);
  assert.equal(p.rows[0].grade.letterGrade,"A");
});
test("never suggest D+, C or unofficial D",()=>{
  for(const letterGrade of ["D+","C","D"]){
    const d=demo();Object.assign(d.grades[1],{letterGrade,isOfficial:letterGrade!=="D"});
    assert.equal(plan(d,3.1).feasible,false);
  }
});
test("no D needed and no rounding a shortfall into success",()=>{
  const d=demo();assert.equal(plan(d,3).improvements,0);
  d.grades[0].grade4=2.999;
  assert.equal(plan(d,3).improvements,1);
});
test("threshold applies only from 3.20 and uses program credits",()=>{
  const d=demo(99);d.grades[0].grade4=3.1;
  assert.equal(plan(d,3.2).feasible,false);
  assert.equal(plan(d,3.19).feasible,true);
  d.program.totals.requiredCredits=120;
  assert.equal(plan(d,3.2).feasible,true);
});
test("failed subject is replaced once and still consumes budget",()=>{
  const d=demo(); d.grades[0].grade4=3.6;
  Object.assign(d.grades[1],{grade4:0,status:"FAILED",letterGrade:"F"});
  d.program.semesters[0].required[1].status="FAILED";
  const p=plan(d,3.2);
  assert.equal(p.used,5);assert.equal(p.credits,100);assert.equal(p.improvements,0);
  assert.equal(p.rows[0].kind,"Học lại");
  assert.equal(p.projected,3.36);
});
test("past repeats can block rank even with high GPA",()=>{
  const d=demo();Object.assign(d.grades[0],{grade4:3.9,hasRepeatHistory:true});
  const p=plan(d,3.2);
  assert.ok(p.feasible && p.blocked);assert.equal(p.improvements,0);
});
test("a D already counted in history does not consume budget twice",()=>{
  const d=demo();d.grades[0].grade4=3.1;d.grades[1].hasRepeatHistory=true;
  const p=plan(d,3.2);
  assert.equal(p.used,5);assert.equal(p.extra,0);assert.equal(p.improvements,1);
});
test("only one elective option counts, non GPA course stays pass only",()=>{
  const d=demo(),s=d.program.semesters[0],c=s.required.pop();
  s.groups=[{creditsRequired:10,creditsEarned:0,options:[c,{...c,courseId:5}]}];
  s.required.push({...c,courseId:8,countsTowardGpa:false});
  const p=plan(d,3);
  assert.equal(p.rows.length,2);assert.equal(p.credits,100);
});
test("infeasible target still returns a maximum plan",()=>{
  const p=plan(demo(),4);
  assert.equal(p.feasible,false);
  assert.equal(p.max,p.projected);
  assert.equal(p.rows.length,2);
});

test("recent programming evidence outweighs an older grade and ignores the target itself",()=>{
  const peers=["Lập trình Web","Kiểm thử","Thực tập tốt nghiệp","Triết học"].map((courseName,i)=>({
    courseName,studentCourseId:i+1,courseId:i+1,group:i===3?"P":"Code",grade4:i===0?4:2,
    academicYear:"2025-2026",termNo:i===0?2:1,credits:3
  }));
  const s=compareCourses({name:"Thực tập tốt nghiệp",courseId:3},"Code",peers);
  assert.equal(s.peers.length,2);
  assert.equal(s.average,3);
  assert.ok(Math.abs(s.expected-(4*1.8+2)/2.8)<1e-8);
  assert.equal(compareCourses({name:"X"},"Chưa phân nhóm",peers).expected,null);
});
test("GPA breakdown, lower-grade simulation and D self exclusion",()=>{
  const d=demo(); d.grades[0].grade4=3.1;
  const p=plan(d,3.2);
  assert.equal((p.fixedPoints+p.plannedPoints)/p.credits,p.projected);
  const improved=p.rows.find(r=>r.improve);
  assert.equal(improved.stats.peers.length,1);
  assert.equal(improved.stats.lower.meets,false);
  assert.equal(improved.stats.lower.gpa,3.185);
});
test("allocation favors proven results for two equally sized modules",()=>{
  const d=demo(); d.grades[1].group="P";d.groups.Next="T";d.groups.Second="P";
  const list=d.program.semesters[0].required;
  list[2].credits=5;
  list.push({...list[2],name:"Second",courseId:4});
  const p=plan(d,2.9);
  assert.ok(p.rows[0].grade.gradePoint>p.rows[1].grade.gradePoint);
  assert.ok(p.projected>=2.9);
});
