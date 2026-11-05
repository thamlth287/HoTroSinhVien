// Hiển thị dữ liệu hồ sơ theo cách người Việt quen đọc.

export const GENDER_TEXT = { MALE: "Nam", FEMALE: "Nữ", OTHER: "Khác" };

/** "2005-09-02" -> "02/09/2005" */
export function formatDate(value) {
  if (!value) return "";
  const [y, m, d] = value.split("-");
  return `${d}/${m}/${y}`;
}

/** Gán chữ vào ô; trống thì hiện "Chưa cập nhật" màu nhạt. */
export function setFact(id, value, emptyText = "Chưa cập nhật") {
  const el = document.getElementById(id);
  if (!el) return;
  el.textContent = value || emptyText;
  el.classList.toggle("empty", !value);
}

const DAY_NAMES = ["Chủ nhật", "thứ Hai", "thứ Ba", "thứ Tư", "thứ Năm", "thứ Sáu", "thứ Bảy"];

/** "2026-08-10" -> "thứ Hai" (tính theo lịch, không phụ thuộc múi giờ máy) */
export function dayName(value) {
  const [y, m, d] = value.split("-").map(Number);
  return DAY_NAMES[new Date(Date.UTC(y, m - 1, d)).getUTCDay()];
}
