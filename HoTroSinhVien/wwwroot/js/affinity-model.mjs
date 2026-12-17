export function effortFor(course, target) {
  const gap = course?.expectedGrade == null || target == null ? null : Math.max(0, target - course.expectedGrade);
  return { gap, effort: gap == null || course?.effortCost == null ? null : gap * course.effortCost };
}

export function category(course) {
  return ["SUFFICIENT","NO_MAPPING"].includes(course.confidenceLevel) ? course.confidenceLevel : "MISSING";
}

export function visibleCourses(courses, filter, key) {
  const direction = ["semesterOrder","effortCost"].includes(key) ? 1 : -1;
  return courses.filter(c => !filter || category(c) === filter || c.courseType === filter)
    .sort((a,b) => a[key] == null || b[key] == null
      ? Number(a[key] == null) - Number(b[key] == null) : direction * (a[key]-b[key]));
}
