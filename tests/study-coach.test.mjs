import test from "node:test";
import assert from "node:assert/strict";
import {outlook, minutes, exam} from "../HoTroSinhVien/wwwroot/js/study-coach.mjs";

test("remaining GPA and unreachable target",()=>{
  const result=outlook(256.5,150,60,3.2,4);
  assert.equal(result.needed,3.725);
  assert.equal(result.max,3.31);
  assert.equal(outlook(256.5,150,60,3.4,4).possible,false);
  assert.equal(outlook(200,60,0,3,4),null);
});
test("exam threshold rounds upward, including infeasible scores",()=>{
  assert.equal(exam(8.5,7.875,60),8.92);
  assert.ok(exam(9,4,20)>10);
  assert.equal(exam(4,9,30),0);
  assert.equal(exam(7,4,0),null);
});
test("weekly budgets remain exact after rounding",()=>{
  for(let n=1;n<81;n++){
    const a=minutes(Array.from({length:n},(_,i)=>1+i%5),13.5);
    assert.equal(a.reduce((s,v)=>s+v,0),810);
  }
  assert.deepEqual(minutes([1,2],3),[60,120]);
  assert.deepEqual(minutes([1],0),[]);
});

import {compareOfficial} from "../HoTroSinhVien/wwwroot/js/optimization-plans.mjs";
test("track only unambiguous official grades",()=>{
  const plan={courseId:9,credits:3,suggestedGrade4:4};
  const result={courseId:9,credits:3,isOfficial:true,includeInGpa:true,grade4:3.5};
  const delta=(rows)=>compareOfficial([plan],rows)[0].delta;
  assert.equal(delta([result]),-1.5);
  assert.equal(delta([result,result]),null);
  assert.equal(delta([{...result,isOfficial:false}]),null);
  assert.equal(delta([{...result,courseId:1}]),null);
});
