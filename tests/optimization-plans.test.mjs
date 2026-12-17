import test from "node:test";
import assert from "node:assert/strict";
import {readFileSync} from "node:fs";
import {compareRows,metrics,replayRequest} from "../HoTroSinhVien/wwwroot/js/optimization-plans.mjs";

const a={details:[{courseId:1,credits:4,suggestedGradeLetter:"A",isImprovement:true},
  {courseId:null,simulationCourseId:-1,courseNameSnapshot:"Thử",credits:3,suggestedGradeLetter:"B",isLocked:true}],
  totalGpaCredits:94,estimatedEffort:12,improvementCredits:4};
test("Không ghép môn tạm với bản nháp khác khi tính lại",()=>{
  assert.throws(()=>replayRequest(a,"v2"),/môn tạm/);
});
test("Giữ biên an toàn, điểm sàn, khóa và lựa chọn cải thiện",()=>{
  const plan=structuredClone(a);
  Object.assign(plan,{scenarioType:"SAFE",targetGpa:3.4,effectiveTargetGpa:3.45});
  plan.details[0].studentCourseId=75;
  Object.assign(plan.details[1],{simulationCourseId:9,minimumGrade:2.4});
  const [route,request]=replayRequest(plan,"v2");
  assert.equal(route,"improvement-preview");
  assert.equal(request.safetyMargin,.05);
  assert.equal(request.courses[0].minimumGrade,2.4);
  assert.equal(request.lockedGrades[0].letterGrade,"B");
  assert.deepEqual(request.selected,[{studentCourseId:75,letterGrade:"A"}]);
});
test("So khớp theo loại môn và ID, độc lập thứ tự",()=>{
  const b=structuredClone(a);
  b.details.reverse();
  assert.ok(compareRows([a,b]).every(c=>!c.different));
  b.details[0].isLocked=false;
  assert.equal(compareRows([a,b])[1].different,true);
  b.details[0].suggestedGradeLetter="A";
  assert.deepEqual(compareRows([a,b,a])[1].grades,["B","A","B"]);
  b.details[0].courseNameSnapshot="Khác";
  assert.equal(compareRows([a,b]).length,3);
});
test("Ẩn chi phí không cùng cơ sở, phân biệt môn và tín chỉ",()=>{
  assert.deepEqual(metrics(a,false).slice(3,8),[94,"—",1,1,4]);
  assert.equal(metrics(a,true)[4],"12");
});
test("Không chèn HTML từ tên kế hoạch hoặc tên môn",()=>{
  const source=readFileSync(new URL("../HoTroSinhVien/wwwroot/js/optimization-plans.mjs",import.meta.url),"utf8");
  assert.doesNotMatch(source,/innerHTML|outerHTML|insertAdjacentHTML|document.write/);
});
