// Hiển thị góp ý dùng chung cho trang sinh viên và trang quản trị.

export const STATUS_BADGE = {
  NEW: "badge-today",
  IN_PROGRESS: "badge-pending",
  RESOLVED: "badge-active",
  REJECTED: "badge-role",
};

// "2026-11-12T22:40:00" -> "22:40 12/11/2026" (giờ VN do máy chủ trả).
export function formatDateTime(value) {
  const [date, time] = value.split("T");
  const [y, m, d] = date.split("-");
  return `${time.slice(0, 5)} ${d}/${m}/${y}`;
}

export function badge(text, className) {
  const span = document.createElement("span");
  span.className = `badge ${className}`;
  span.textContent = text;
  return span;
}

function para(className, text) {
  const p = document.createElement("p");
  p.className = className;
  p.textContent = text;
  return p;
}

// Phần thông tin của một góp ý: tiêu đề + nhãn, nội dung, thời gian, câu trả lời (nếu có).
export function feedbackInfo(f, metaText) {
  const info = document.createElement("div");
  const head = document.createElement("div");
  head.className = "fb-head";
  const title = para("announce-title", f.title);
  head.append(title, badge(f.categoryText, "badge-role"), badge(f.statusText, STATUS_BADGE[f.status]));
  info.append(head, para("announce-content", f.content), para("announce-meta", metaText));

  if (f.adminReply) {
    const reply = document.createElement("div");
    reply.className = "fb-reply";
    const label = document.createElement("strong");
    label.textContent = `Trả lời của quản trị viên${f.handledAt ? ` lúc ${formatDateTime(f.handledAt)}` : ""}`;
    reply.append(label, document.createTextNode(f.adminReply));
    info.append(reply);
  }
  return info;
}
