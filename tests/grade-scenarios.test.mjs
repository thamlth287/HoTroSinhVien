import test from "node:test";
import assert from "node:assert/strict";
import {samePlan,selections,setupScenarios} from "../HoTroSinhVien/wwwroot/js/grade-scenarios.mjs";
test("only identities and replacement flags cross the request boundary",()=>{
  assert.deepEqual(selections([{courseId:4,simulationCourseId:9,replacement:1,baselineLetter:"A",effortCost:0},
    {simulationCourseId:4}]),[{courseId:4,simulationCourseId:9,replacement:true},
    {courseId:undefined,simulationCourseId:4,replacement:false}]);
});
test("identical allocations require feasible results",()=>{
  const plan={isFeasible:true,courses:[{suggestedLetterGrade:"B"}]};
  assert.ok(samePlan(plan,structuredClone(plan)));
  assert.ok(!samePlan(plan,{...plan,isFeasible:false}));
  assert.ok(!samePlan(plan,{...plan,courses:[{suggestedLetterGrade:"A"}]}));
});

test("ignore stale responses and keep FR09 detail visible in manual mode",async()=>{
  const fields=new Map();
  const id=name=>{
    if(!fields.has(name)) fields.set(name,{name,replaceChildren(){},textContent:""});
    return fields.get(name);
  };
  let finish;
  const api=()=>new Promise(resolve=>{finish=resolve;});
  const ui=setupScenarios(api,id,()=>{},()=>assert.fail("unexpected render"));
  id("ai").hidden=true;
  id("course-detail").hidden=false;
  ui.clear();
  assert.equal(id("course-detail").hidden,false);
  const previous=globalThis.Option;
  globalThis.Option=class {};
  try {
    const loading=id("auto").onclick;
    id("auto").getAttribute=()=>"false";
    id("manual").setAttribute=id("auto").setAttribute=()=>{};
    const init=loading();
    finish({defaultMargin:.05,alternateMargin:.10,gradeFloor:2});
    await init;
    ui.prepare({courses:[],points:10,listed:2},[{isPassed:true,gradePoint:4}],{totalCredits:6});
    const pending=id("generate").onclick();
    ui.clear();
    finish({});
    await pending;
    assert.equal(id("feedback").textContent,"");
    assert.equal(id("course-detail").hidden,true);
    assert.equal(id("generate").disabled,true);
  } finally {
    if(previous===undefined) delete globalThis.Option;
    else globalThis.Option=previous;
  }
});
