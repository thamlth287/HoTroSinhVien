// Form "môn cá nhân / lịch cá nhân" (tên, ghi chú, các buổi hằng tuần) - dùng chung cho
// trang Lập lịch học (D4b) và trang Lịch học (D5.1). Gán chữ bằng textContent, không innerHTML.
import { clearErrors, handleFormError, setBusy } from "./ui.js";

const DAYS = [2, 3, 4, 5, 6, 7, 8];
const dayName = (d) => (d === 8 ? "Chủ nhật" : `Thứ ${d}`);
const hhmm = (t) => t.slice(0, 5);
const ddmm = (iso) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;

function dateOf(semesterStart, week, day) {
  const d = new Date(`${semesterStart}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() + (week - 1) * 7 + (day - 2));
  return d.toISOString().slice(0, 10);
}

function el(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined && text !== null) node.textContent = text;
  return node;
}

function option(value, text, selected = false) {
  const o = el("option", null, text);
  o.value = String(value);
  o.selected = selected;
  return o;
}

function labelled(text, control) {
  const wrap = el("div", "field");
  const label = el("label", null, text);
  const id = `c${crypto.randomUUID().slice(0, 8)}`;
  control.id = id;
  label.htmlFor = id;
  wrap.append(label, control);
  return wrap;
}

function numberSelect(from, to, selected, text) {
  const select = el("select");
  for (let i = from; i <= to; i++) select.append(option(i, text(i), i === selected));
  return select;
}

/**
 * Gắn xử lý cho form có sẵn trong HTML.
 * @param {object} o
 * @param {string} o.prefix tiền tố id các ô: `${prefix}-form`, `${prefix}-form-title`, `${prefix}-name`, `${prefix}-note`,
 *   `${prefix}-sessions`, `${prefix}-weeks-hint`, `${prefix}-submit`, `${prefix}-add-session`, `${prefix}-cancel`.
 * @param {HTMLElement} o.alertBox khung thông báo lỗi chung.
 * @param {string} o.addText chữ trên nút khi thêm mới (VD "Thêm vào phương án").
 * @param {string} o.noun "môn cá nhân" / "lịch cá nhân" - dùng trong tiêu đề form.
 * @param {(body: object, editing: object|null) => Promise<void>} o.onSave gọi API; ném lỗi thì form hiện lỗi.
 */
export function setupCustomCourseForm({ prefix, alertBox, addText, noun, onSave }) {
  const $ = (suffix) => document.getElementById(`${prefix}-${suffix}`);
  const form = $("form");
  const title = $("form-title");
  const name = $("name");
  const note = $("note");
  const sessions = $("sessions");
  const weeksHint = $("weeks-hint");
  const submit = $("submit");
  let ctx = null;        // { weeks, semesterStartDate, semesterDisplayName, periods }
  let editing = null;    // null = thêm mới

  function renumber() {
    [...sessions.children].forEach((row, i) => row.setAttribute("aria-label", `Buổi ${i + 1}`));
  }

  function addRow(x = {}) {
    const { periods, weeks } = ctx;
    const row = el("div", "session-row");
    const day = el("select");
    for (const d of DAYS) day.append(option(d, dayName(d), d === (x.dayOfWeek ?? 2)));
    const periodText = (n) => `${n} · ${hhmm(periods[n - 1].startTime)}`;
    const from = numberSelect(1, periods.length, x.startPeriod ?? 1, periodText);
    const to = numberSelect(1, periods.length, x.endPeriod ?? 3, periodText);
    const room = el("input");
    room.maxLength = 50;
    room.placeholder = "VD: Trung tâm ILA";
    room.value = x.room ?? "";
    const weekFrom = numberSelect(1, weeks, Math.min(x.startWeek ?? ctx.defaultStartWeek ?? 1, weeks), (w) => `Tuần ${w}`);
    const weekTo = numberSelect(1, weeks, Math.min(x.endWeek ?? weeks, weeks), (w) => `Tuần ${w}`);
    const dates = el("p", "session-dates");
    const remove = el("button", "button button-link danger", "Xoá buổi");
    remove.type = "button";
    remove.addEventListener("click", () => {
      row.remove();
      renumber();
    });

    const update = () => {
      const d = Number(day.value);
      const start = periods[Number(from.value) - 1];
      const end = periods[Number(to.value) - 1];
      dates.textContent = `${dayName(d)} ${hhmm(start.startTime)}–${hhmm(end.endTime)}, `
        + `từ ${ddmm(dateOf(ctx.semesterStartDate, Number(weekFrom.value), d))} đến ${ddmm(dateOf(ctx.semesterStartDate, Number(weekTo.value), d))}`;
    };
    for (const c of [day, from, to, weekFrom, weekTo]) c.addEventListener("change", update);

    row.append(labelled("Thứ", day), labelled("Từ tiết", from), labelled("Đến tiết", to), labelled("Địa điểm", room),
      labelled("Từ tuần", weekFrom), labelled("Đến tuần", weekTo), remove, dates);
    row.controls = { day, from, to, room, weekFrom, weekTo };
    sessions.append(row);
    update();
    renumber();
  }

  function readSessions() {
    return [...sessions.children].map((row) => {
      const c = row.controls;
      return {
        dayOfWeek: Number(c.day.value),
        startPeriod: Number(c.from.value),
        endPeriod: Number(c.to.value),
        room: c.room.value.trim() || null,
        startWeek: Number(c.weekFrom.value),
        endWeek: Number(c.weekTo.value),
      };
    });
  }

  /** Mở form. context: { weeks, semesterStartDate, semesterDisplayName, periods, defaultStartWeek? }. */
  function open(context, course = null) {
    ctx = context;
    editing = course;
    clearErrors(form);
    form.hidden = false;
    title.textContent = course ? `Sửa ${noun} "${course.name}"` : `Thêm ${noun}`;
    submit.textContent = course ? "Lưu" : addText;
    name.value = course?.name ?? "";
    note.value = course?.note ?? "";
    const s = ctx.semesterStartDate;
    weeksHint.textContent = `${ctx.semesterDisplayName}: ${ctx.weeks} tuần. Tuần 1 bắt đầu ${ddmm(s)}/${s.slice(0, 4)}.`;
    sessions.replaceChildren();
    (course?.sessions ?? [{}]).forEach((x) => addRow(x));
    name.focus();
  }

  function close() {
    editing = null;
    form.hidden = true;
  }

  $("cancel").addEventListener("click", close);
  $("add-session").addEventListener("click", () => addRow());

  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearErrors(form);
    const body = { name: name.value.trim(), note: note.value.trim() || null, sessions: readSessions() };
    const current = editing;
    setBusy(submit, true, "Đang lưu…");
    try {
      await onSave(body, current);
    } catch (error) {
      handleFormError(form, alertBox, error);
    } finally {
      setBusy(submit, false);
    }
  });

  return {
    open,
    close,
    get editing() {
      return editing;
    },
  };
}
