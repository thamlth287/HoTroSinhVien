// Hiển thị buổi học (D5) - dùng chung cho trang Lịch học và khung "Lịch hôm nay" ở trang chính.
// Mọi dữ liệu đưa vào bằng textContent (không dùng innerHTML) để tránh chèn mã.

const TYPE_TEXT = { THEORY: "Lý thuyết", PRACTICE: "Thực hành" };

/** "07:00:00" -> "07:00". */
export function shortTime(value) {
  return value ? value.slice(0, 5) : "";
}

/** Date "yyyy-MM-dd" -> "dd/MM/yyyy" (không qua Date để khỏi lệch múi giờ). */
export function viDate(value) {
  const [y, m, d] = value.split("-");
  return `${d}/${m}/${y}`;
}

/** Ngày hôm nay/ngày bất kỳ cộng thêm n ngày, trả "yyyy-MM-dd". */
export function addDays(value, n) {
  const [y, m, d] = value.split("-").map(Number);
  const date = new Date(Date.UTC(y, m - 1, d + n));
  return date.toISOString().slice(0, 10);
}

function el(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined && text !== null) node.textContent = text;
  return node;
}

/** Một dòng buổi học: cột giờ + nội dung. */
export function renderItem(item) {
  const row = el("li", `sched-item${item.kind === "PERSONAL" ? " is-custom" : ""}`);

  const time = el("div", "sched-time");
  if (item.startTime) {
    time.append(el("strong", null, `${shortTime(item.startTime)}–${shortTime(item.endTime)}`));
  }
  time.append(el("span", null, item.startPeriod === item.endPeriod
    ? `Tiết ${item.startPeriod}` : `Tiết ${item.startPeriod}–${item.endPeriod}`));
  row.append(time);

  const body = el("div", "sched-body");
  const title = el("p", "sched-title", item.title);
  if (item.kind === "PERSONAL") {
    title.append(" ", el("span", "badge badge-role", "Cá nhân"));
  } else if (item.sessionType) {
    title.append(" ", el("span", `badge sched-type-${item.sessionType.toLowerCase()}`, TYPE_TEXT[item.sessionType] ?? item.sessionType));
  }
  body.append(title);

  const meta = [];
  // Lớp trên trường: "Phòng 601-TA1"; lịch cá nhân: địa điểm tự do ("ILA Cầu Giấy")
  if (item.room) meta.push(item.kind === "PERSONAL" ? item.room : `Phòng ${item.room}`);
  if (item.sectionCode) meta.push(item.sectionCode);
  if (item.lecturerName) meta.push(`GV: ${item.lecturerName}`);
  if (meta.length) body.append(el("p", "sched-meta", meta.join(" · ")));

  row.append(body);
  return row;
}

/** Danh sách buổi của một ngày (ul). */
export function renderItems(items) {
  const list = el("ul", "sched-list");
  for (const item of items) list.append(renderItem(item));
  return list;
}
