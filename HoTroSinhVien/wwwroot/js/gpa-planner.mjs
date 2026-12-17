const key = name => name.normalize("NFC").toLowerCase().trim().replace(/\s+/g, " ")
  .replace(/\s*[-–—‑−]\s*/g, "-");
const code = c => c.code?.trim().toUpperCase();
const sum = courses => courses.reduce((n, c) => n + c.credits, 0);

export function collectCourses(goal, progress, selected = new Set()) {
  const simulation = goal.courses;
  const courses = [], groups = [], issues = [], improvements = [];
  const semesters = progress?.semesters ?? [];
  const catalog = semesters.flatMap(s => [...s.required, ...s.groups.flatMap(g => g.options)]);
  const used = new Set(), planned = new Set();
  let replaced = 0, oldPoints = 0;
  function resolve(c) {
    const source = simulation.find(r => r.sourceStudentCourseId != null && r.sourceStudentCourseId === c.studentCourseId);
    if (source) return source;
    for (const field of [code, x => key(x.name)]) {
      const value = field(c);
      if (!value) continue;
      // Transcript recognition belongs to the server. Only local drafts need fallback matching.
      const matches = simulation.filter(r => field(r) === value &&
        (r.sourceStudentCourseId == null || !progress?.outsideProgram));
      if (!matches.length) continue;
      if (matches.length === 1 && matches[0].credits === c.credits && catalog.filter(x => field(x) === value).length === 1) return matches[0];
      issues.push("Cần xác minh " + c.name);
      return null;
    }
  }
  function plan(c, semester, group) {
    if (planned.has(c.courseId)) return;
    planned.add(c.courseId);
    if (c.matchStatus === "NEEDS_REVIEW") {
      issues.push(c.name + " đang chờ xác minh, chưa đưa vào phân bổ.");
      return;
    }
    const row = resolve(c);
    if (row === null) return;
    if (row && used.has(row)) return;
    if (row) used.add(row);
    if (c.transcriptCredits && c.transcriptCredits !== c.credits)
      issues.push(c.name + " có " + c.transcriptCredits + " TC trên bảng điểm, " + c.credits + " TC trong chương trình.");
    if (row?.status === "PASSED" || c.status === "PASSED") {
      if (group && c.status !== "PASSED") group.missing -= c.credits ?? 0;
      return;
    }
    if (!c.countsTowardGpa || row?.includeInGpa === false) return;
    if (!c.credits || row?.status === "UNMAPPED") {
      issues.push("Thiếu tín chỉ hoặc điểm quy đổi của " + c.name);
      return;
    }
    const item = { ...c, semester, type: group ? "Tự chọn" : "Bắt buộc",
      simulationCourseId: row?.simulationCourseId };
    if (group && row?.status !== "PENDING" && c.status !== "IN_PROGRESS") {
      group.options.push(item);
      if (!selected.has(c.courseId)) return;
    }
    if (group) group.missing -= c.credits;
    if (row?.grade4 != null) {
      replaced += row.credits;
      oldPoints += row.credits * row.grade4;
      item.replacement = true;
      item.type += " · học lại";
    }
    courses.push(item);
  }
  for (const s of semesters) {
    for (const c of s.required) plan(c, s.semesterNo);
    for (const g of s.groups) {
      const group = { title: g.title, missing: g.creditsRequired - g.creditsEarned, options: [] };
      groups.push(group);
      for (const c of g.options) plan(c, s.semesterNo, group);
    }
  }
  for (const row of simulation) {
    if (!row.includeInGpa || !row.credits) continue;
    if (progress?.otherTrack?.some(c => code(c) && code(c) === code(row) || key(c.name) === key(row.name))) continue;
    if (row.status === "PASSED") {
      improvements.push(row);
      if (!selected.has("retry-" + row.simulationCourseId)) continue;
      replaced += row.credits;
      oldPoints += row.grade4 * row.credits;
      courses.push({ ...row, semester: null, replacement: true, type: "Cải thiện" });
    } else if (!used.has(row) && row.status === "PENDING") {
      courses.push({ ...row, type: row.sourceStudentCourseId == null ? "Dự kiến" : "Đang học" });
    }
  }
  const missing = groups.reduce((n,g) => n + Math.max(0, g.missing), 0);
  const missingGpa = groups.reduce((n,g) => n + Math.min(Math.max(0, g.missing),
    sum(g.options.filter(c => !selected.has(c.courseId)))), 0);
  if (missingGpa < missing) issues.push("Một số tín chỉ tự chọn chưa xác định được môn tính GPA.");
  return { courses, groups, issues, improvements, missing, missingGpa, listed: sum(courses),
    known: goal.knownCredits - replaced, points: goal.knownWeightedPoints - oldPoints };
}

// Iterate large courses first. Keep the first whole-course solution for each reachable sum.
function subsets(courses) {
  const paths = new Map([[0, []]]);
  for (const c of courses) {
    for (const [n, items] of [...paths]) {
      if (!paths.has(n + c.credits)) paths.set(n + c.credits, [...items, c]);
    }
  }
  return paths;
}

// With surplus courses, choosing a 48-credit subset first can hide a valid split.
// Track both the selected total and its high-grade part, without splitting a course.
function findSplit(courses, total, high) {
  const low = total - high;
  const width = low + 1;
  const states = new Map([[0, null]]);
  const target = high * width + low;
  for (const course of courses) {
    for (const [id, path] of [...states]) {
      const a = Math.floor(id / width), b = id % width;
      for (const upper of [true, false]) {
        if (upper ? a + course.credits > high : b + course.credits > low) continue;
        const next = id + course.credits * (upper ? width : 1);
        if (!states.has(next)) states.set(next, { course, upper, path });
      }
    }
    if (states.has(target)) break;
  }
  if (!states.has(target)) return null;
  const picked = new Map();
  for (let step = states.get(target); step; step = step.path) picked.set(step.course, step.upper);
  return picked;
}

export function simulationScope(model, total, selected) {
  const capacity = total - model.known;
  if (model.listed <= capacity) return model;
  const courses = model.courses.filter(c => c.replacement || selected.has(c));
  return { ...model, courses, listed: sum(courses), outside: model.courses.filter(c => !courses.includes(c)) };
}

export function allocate(model, scales, target, total) {
  const remaining = total - model.known;
  const levels = scales.filter(g => g.isPassed).sort((a,b) => a.gradePoint - b.gradePoint);
  const courses = [...model.courses].sort((a,b) => b.credits - a.credits);
  const needed = (target * total - model.points) / remaining;
  const plans = [];
  if (remaining <= 0 || !levels.length) return { plans, needed };
  // Keep all rows visible, but separate surplus courses from the manual estimate.
  const available = subsets(courses);
  const covered = Math.max(...[...available.keys()].filter(n => n <= remaining));
  const active = new Set(available.get(covered));
  const paths = covered === model.listed ? available : subsets([...active]);
  const sums = [...paths.keys()].sort((a,b) => a-b);
  const unassigned = remaining - covered;
  function add(high, low, count, split) {
    const reachable = split ? count : sums.filter(n => n >= count - unassigned && n <= count).at(-1);
    const highSet = new Set(paths.get(reachable));
    const items = courses.map(course => ({
      course, grade: split ? (split.has(course) ? (split.get(course) ? high : low) : null)
        : active.has(course) ? (highSet.has(course) ? high : low) : null
    }));
    const weighted = items.reduce((n,x) => n + x.course.credits * (x.grade?.gradePoint ?? 0), 0);
    const extraHigh = count - reachable;
    const estimate = weighted + extraHigh * high.gradePoint + (unassigned - extraHigh) * low.gradePoint;
    const predicted = (model.points + estimate) / total;
    if (predicted + 1e-10 < target) return;
    const label = count + " TC đạt " + high.letterGrade +
      (count < remaining ? " và " + (remaining-count) + " TC đạt " + low.letterGrade : "");
    if (!plans.some(p => p.label === label)) plans.push({ label, predicted, items, covered });
  }
  const highs = levels.filter(g => g.gradePoint >= needed - 1e-10);
  if (highs.length) add(highs[0], highs[0], remaining);
  for (const low of [...levels].reverse().filter(g => g.gradePoint < needed - 1e-10)) {
    for (const high of highs) {
      const min = Math.ceil((needed-low.gradePoint)*remaining/(high.gradePoint-low.gradePoint)-1e-9);
      const feasible = sums.find(n => n + unassigned >= min);
      const count = Math.max(min, feasible);
      if (!Number.isFinite(count) || count > remaining) continue;
      let split;
      if (covered === remaining && model.listed > remaining && count > min) {
        for (let n = min; n < count; n++) {
          split = findSplit(courses, remaining, n);
          if (split) {
            add(high, low, n, split);
            break;
          }
        }
      }
      if (!split) add(high, low, count);
      if (plans.length >= 5) return {plans, needed};
    }
  }
  return {plans, needed};
}
