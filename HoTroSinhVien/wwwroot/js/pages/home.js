import { api, homePath, requireLogin, session } from "../api.js";
import { initAdminShell } from "../admin-shell.js";
import { initAppShell } from "../app-shell.js";
import { formatDate, GENDER_TEXT, setFact } from "../profile-format.js";
import { renderItems } from "../schedule-format.js";
import { showAlert } from "../ui.js";

const STATUS_TEXT = { ACTIVE: "Đang hoạt động", PENDING: "Chờ xác thực email", LOCKED: "Đã khoá" };
const ROLE_TEXT = { STUDENT: "Sinh viên", ADMIN: "Quản trị viên" };

function formatDateTime(value) {
  if (!value) return "Chưa có";
  // Máy chủ trả giờ Việt Nam không kèm múi giờ -> hiển thị nguyên văn, không đổi múi
  const [date, time] = value.split("T");
  return `${time.slice(0, 5)} ngày ${formatDate(date)}`;
}

const isAdmin = session.user?.role === "ADMIN";
const homeRole = document.body.dataset.homeRole;

if (requireLogin() && homeRole !== (isAdmin ? "ADMIN" : "STUDENT")) {
  window.location.replace(homePath());
} else if (session.isLoggedIn) {
  if (isAdmin) initAdminShell();
  else initAppShell();
  const alertBox = document.getElementById("alert");

  try {
    // Gọi song song: /me (trạng thái tài khoản) và /profile (hồ sơ)
    const [me, profile] = await Promise.all([api("/api/auth/me"), api("/api/profile")]);
    session.setUser(me);

    const lastName = profile.fullName.trim().split(/\s+/).pop();
    document.getElementById("greeting").textContent = `Xin chào, ${lastName}`;
    document.getElementById("header-name").textContent = profile.fullName;

    if (!isAdmin && profile.student) {
      document.getElementById("study-panel").hidden = false;
      setFact("pf-userId", profile.userId);
      setFact("pf-major", profile.student.major);
      setFact("pf-cohort", profile.student.cohort);
      setFact("pf-className", profile.student.className);
    }

    setFact("pf-fullName", profile.fullName);
    setFact("pf-email", profile.email);
    setFact("pf-dateOfBirth", formatDate(profile.dateOfBirth));
    setFact("pf-gender", GENDER_TEXT[profile.gender]);
    setFact("pf-phone", profile.phone);

    document.getElementById("me-role").textContent = ROLE_TEXT[me.role] ?? me.role;
    document.getElementById("me-lastLogin").textContent = formatDateTime(me.lastLoginAt);
    const status = document.getElementById("me-status");
    status.textContent = STATUS_TEXT[me.status] ?? me.status;
    status.classList.add(`badge-${me.status.toLowerCase()}`);
  } catch (error) {
    showAlert(alertBox, "error", error.message);
  }

  // Học kỳ hiện tại (không có cũng không sao -> bỏ qua)
  try {
    const semester = await api("/api/semesters/current");
    document.getElementById("semester-line").textContent =
      `Hôm nay là tuần ${semester.currentWeek}/${semester.weeks} của ${semester.displayName.toLowerCase()}.`;
  } catch {
    // ngoài học kỳ: không hiện dòng này
  }

  // Lịch học hôm nay (chỉ sinh viên).
  if (session.user?.role === "STUDENT") {
    try {
      const week = await api("/api/schedule/week");
      const today = week.days.find((d) => d.isToday);
      const panel = document.getElementById("today-panel");
      const line = document.getElementById("today-line");
      const box = document.getElementById("today-items");
      panel.hidden = false;

      const items = today?.items ?? [];
      if (!week.semester) {
        line.textContent = "Hôm nay không thuộc học kỳ nào.";
      } else if (items.length > 0) {
        line.textContent = `${items.length} buổi.`;
        box.append(renderItems(items));
      } else {
        line.textContent = "Hôm nay bạn không có buổi học nào.";
      }
      if (week.semester && !week.timetable) {
        // Chưa lấy thời khoá biểu kỳ này -> nhắc
        line.append(" Chưa có thời khoá biểu học kỳ này. ");
        const link = document.createElement("a");
        link.href = "/schedule/index.html";
        link.textContent = "Lấy từ QLĐT";
        line.append(link);
      }
    } catch {
      // không hiện khung
    }
  }

  document.getElementById("logout-all").addEventListener("click", async (event) => {
    if (!window.confirm("Đăng xuất khỏi mọi thiết bị, kể cả máy này?")) return;
    event.currentTarget.disabled = true;
    try {
      await api("/api/auth/logout-all", { method: "POST" });
    } finally {
      session.clear();
      window.location.href = "/index.html";
    }
  });
}
