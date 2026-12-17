const key = c => [c.courseId ?? "",c.simulationCourseId ?? ""].join(":");
export function buildRequest(items, options) {
  const selected = items.filter(x => x.grade);
  const distribution = new Map();
  const courses = selected.map(({course,grade}) => {
    const {courseId,simulationCourseId,replacement} = course;
    distribution.set(grade.letterGrade,(distribution.get(grade.letterGrade) ?? 0) + course.credits);
    return {courseId,simulationCourseId,replacement:!!replacement,baselineLetter:grade.letterGrade};
  });
  const gradeDistribution = Array.from(distribution,([letterGrade,credits]) => ({letterGrade,credits}));
  return {...options,courses,gradeDistribution};
}

export function applyResult(items, response) {
  const rows = new Map(response.courses.map(c => [key(c),c]));
  if (rows.size !== items.filter(x => x.grade).length) throw Error("Số môn không khớp.");
  return items.map(item => {
    if (!item.grade) return item;
    const detail = rows.get(key(item.course));
    if (!detail || detail.credits !== item.course.credits) throw Error("Phạm vi môn đã thay đổi.");
    rows.delete(key(item.course));
    return {...item,detail,grade:{letterGrade:detail.suggestedLetterGrade,
      gradePoint:detail.suggestedGradePoint,minScore:detail.minimumScore10}};
  });
}

const fmt = x => x == null ? "–" : x.toLocaleString("vi-VN",{maximumFractionDigits:4});
const id = key => document.getElementById("goal-" + key);
function node(tag,text) {
  const el = document.createElement(tag);
  el.textContent = text;
  return el;
}

export function summarize(result, basic, optimized) {
  const cards = id("opt-cards");
  const metrics = [["GPA mục tiêu",result.targetGpa],["GPA dự kiến",result.predictedGpa],
    ["Nỗ lực cơ bản",result.baselineEstimatedEffort],["Nỗ lực sau phân bổ",result.totalEstimatedEffort],
    ["Giảm ước tính",result.effortReductionPercent == null ? "–" : fmt(result.effortReductionPercent) + "%"],
    ["Môn đủ dữ liệu",result.courses.filter(x => x.confidenceLevel === "SUFFICIENT").length]];
  cards.replaceChildren(...metrics.map(([label,value]) => {
    const box = node("div",label);
    box.append(node("strong",fmt(value)));
    return box;
  }));
  const summary = result.isOptimal ? "Đã chứng minh tối ưu theo chi phí đã chuẩn hóa" :
    result.isPersonalized ? "Đã tìm thấy phân bổ khả thi" : "Đang hiển thị phân bổ cơ bản";
  id("opt-message").textContent = [result.solverStatus + " · " + summary,
    result.personalizedCourseCount + " môn có cá nhân hóa · " + result.fallbackCourseCount +
    " môn dùng dự phòng một phần hoặc toàn bộ. Nỗ lực là chỉ số tương đối, không tính bằng giờ.",
    ...result.warnings].join("\n");
  const compare = id("compare");
  compare.hidden = !result.isPersonalized;
  if (!compare.hidden) {
    const body = id("comparison-rows");
    body.replaceChildren();
    optimized.forEach(({course,grade,detail},i) => {
      if (!detail) return;
      const old = basic[i].grade, delta = grade.gradePoint - old.gradePoint;
      const row = body.insertRow();
      row.classList.toggle("changed-grade",delta !== 0);
      for (const value of [course.code,course.name,old.letterGrade,grade.letterGrade,
          (delta > 0 ? "+" : "")+fmt(delta),detail.explanation])
        row.insertCell().textContent = value ?? "–";
    });
    compare.onclick = () => id("comparison").showModal();
  }
}
