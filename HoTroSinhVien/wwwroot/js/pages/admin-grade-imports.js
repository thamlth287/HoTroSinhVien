// Quản trị viên tải PDF điểm của Khảo thí, xem trước, ghi điểm vào bảng điểm sinh viên.
import { api, requireLogin } from "../api.js";
import { initAppShell, requireAdmin } from "../app-shell.js";
import { hideAlert, setBusy, showAlert } from "../ui.js";

const TYPES = { ORIGINAL: "Bảng điểm học phần", RETAKE: "Thi lại", CORRECTION: "Phúc khảo, đính chính" };
const BATCH_STATUS = {
  DRAFT: ["Còn dòng lỗi", "badge-pending"],
  VALIDATED: ["Sẵn sàng ghi", "badge-today"],
  IMPORTED: ["Đã ghi điểm", "badge-active"],
};
const ROW_STATUS = {
  VALID: ["Hợp lệ", "badge-active"],
  INVALID: ["Lỗi", "badge-locked"],
  WAITING: ["Chờ SV tạo tài khoản", "badge-pending"],
  IMPORTED: ["Đã ghi", "badge-active"],
  SKIPPED: ["Bỏ qua", "badge-role"],
};

if (requireLogin() && requireAdmin()) {
  initAppShell();
  start();
}

function el(tag, props = {}, ...children) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(props)) {
    if (value === undefined || value === null || value === false) continue;
    if (key === "class") node.className = value;
    else if (key === "text") node.textContent = value;
    else if (key in node) node[key] = value;
    else node.setAttribute(key, value === true ? "" : value);
  }
  node.append(...children.filter((c) => c !== null && c !== undefined));
  return node;
}

const fmt = (n) => (n === null || n === undefined ? "–" : Number(n).toLocaleString("vi-VN", { maximumFractionDigits: 2 }));
const score = (n) => (n === null || n === undefined ? "–" : Number(n).toLocaleString("vi-VN", { minimumFractionDigits: 1, maximumFractionDigits: 2 }));
const badge = ([text, cls]) => el("span", { class: `badge ${cls}`, text });
const when = (value) => new Date(value).toLocaleString("vi-VN", { dateStyle: "short", timeStyle: "short" });

function start() {
  const alertBox = document.getElementById("alert");
  const uploadForm = document.getElementById("upload-form");
  const fileInput = document.getElementById("pdf");
  const detail = document.getElementById("detail");
  const tabs = document.getElementById("row-tabs");
  const q = document.getElementById("row-q");
  const commit = document.getElementById("commit");
  const revalidate = document.getElementById("revalidate");
  const removeButton = document.getElementById("delete-batch");
  const skipWrap = document.getElementById("skip-wrap");
  const skip = document.getElementById("skip-invalid");

  let current = null;     // chi tiết đợt đang xem
  let status = "";
  let request = 0;

  // ----- Danh sách đợt -----

  async function loadBatches() {
    try {
      const list = await api("/api/admin/grade-imports");
      document.getElementById("batch-table").hidden = list.length === 0;
      document.getElementById("batches-empty").hidden = list.length > 0;
      document.getElementById("batch-rows").replaceChildren(...list.map((b) => el("tr", {},
        el("td", { class: "wrap", text: b.fileName }),
        el("td", { text: b.semesterName }),
        el("td", { text: TYPES[b.importType] ?? b.importType }),
        el("td", {}, badge(BATCH_STATUS[b.status] ?? [b.status, "badge-role"])),
        el("td", { class: "num", text: b.totalRows }),
        el("td", { text: when(b.createdAt) }),
        el("td", { class: "row-actions" },
          el("button", { class: "button button-link", type: "button", text: "Xem", "aria-label": `Xem đợt ${b.fileName}`, onclick: () => open(b.id) })))));
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  // ----- Chi tiết một đợt -----

  async function open(id, keepFilter = false) {
    if (!keepFilter) {
      status = "";
      q.value = "";
    }
    const no = ++request;
    const params = new URLSearchParams();
    if (status) params.set("status", status);
    if (q.value.trim()) params.set("q", q.value.trim());
    try {
      const data = await api(`/api/admin/grade-imports/${id}?${params}`);
      if (no !== request) return;
      show(data);
      if (!keepFilter) detail.scrollIntoView({ behavior: "smooth", block: "start" });
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    }
  }

  function show(data) {
    current = data;
    const b = data.batch;
    detail.hidden = false;
    document.getElementById("detail-title").textContent = `Đợt #${b.id}: ${b.fileName}`;
    document.getElementById("detail-meta").textContent =
      `${TYPES[b.importType] ?? b.importType}, học kỳ ${b.semesterName}. Tải lên lúc ${when(b.createdAt)} bởi ${b.createdBy}`
      + (b.importedAt ? `, ghi điểm lúc ${when(b.importedAt)}.` : ".");

    const card = (label, value, sub) => el("div", { class: "stat-card" },
      el("p", { class: "stat-label", text: label }), el("p", { class: "stat-value", text: value }), sub ? el("p", { class: "stat-sub", text: sub }) : null);
    const imported = b.status === "IMPORTED";
    document.getElementById("detail-stats").replaceChildren(...[
      card("Tổng số dòng", b.totalRows),
      imported ? card("Đã ghi", b.importedRows) : card("Hợp lệ", b.validRows),
      imported ? card("Bỏ qua", b.skippedRows) : card("Lỗi", b.invalidRows, "Phải sửa hoặc bỏ qua khi ghi"),
      imported
        ? card("Chờ SV tạo tài khoản", b.waitingRows, "Tự ghi khi SV xác thực email")
        : card("SV chưa có tài khoản", b.noAccountRows, "Lưu chờ, ghi khi SV xác thực email"),
    ]);

    const warnings = document.getElementById("detail-warnings");
    warnings.hidden = data.warnings.length === 0;
    warnings.replaceChildren(...data.warnings.map((w) => el("li", { text: w })));

    renderTabs(b);
    renderRows(data.rows);
    document.getElementById("rows-info").textContent = data.rowsTotal > data.rows.length
      ? `Hiện ${data.rows.length}/${data.rowsTotal} dòng. Dùng ô tìm kiếm để xem dòng khác.`
      : `${data.rowsTotal} dòng.`;

    revalidate.hidden = imported;
    removeButton.hidden = false;
    removeButton.textContent = imported ? "Huỷ ghi điểm và xoá đợt" : "Xoá đợt này";
    commit.hidden = imported;
    skipWrap.hidden = imported || b.invalidRows === 0;
    skip.checked = false;
  }

  function renderTabs(b) {
    const imported = b.status === "IMPORTED";
    const items = imported
      ? [["", "Tất cả", b.totalRows], ["IMPORTED", "Đã ghi", b.importedRows], ["WAITING", "Chờ tài khoản", b.waitingRows], ["SKIPPED", "Bỏ qua", b.skippedRows]]
      : [["", "Tất cả", b.totalRows], ["INVALID", "Lỗi", b.invalidRows], ["VALID", "Hợp lệ", b.validRows]];
    tabs.replaceChildren(...items.map(([value, text, n]) => {
      const button = el("button", { type: "button", class: "plan-tab", "aria-pressed": String(value === status) },
        el("span", { class: "plan-tab-name", text }), el("span", { class: "plan-tab-sub", text: `${n} dòng` }));
      button.addEventListener("click", () => {
        status = value;
        open(current.batch.id, true);
      });
      return button;
    }));
  }

  function renderRows(rows) {
    document.getElementById("rows").replaceChildren(...rows.map((r) => {
      const student = el("td", { class: "wrap" },
        el("span", { text: r.studentCode }),
        el("span", { class: "cell-sub", text: [r.studentName, r.className].filter(Boolean).join(", ") }));
      if (!r.hasAccount && r.status !== "INVALID") student.append(el("span", { class: "cell-sub", text: "Chưa có tài khoản" }));
      const course = el("td", { class: "wrap" },
        el("span", { text: r.courseName }),
        el("span", { class: "cell-sub", text: (r.courseCode ?? "Thiếu mã") + (r.newCourse && r.courseCode ? ", môn mới, sẽ thêm vào danh mục" : "") }));
      const exam = el("td", { class: "num", text: score(r.finalExam) });
      if (r.examBeforeReview !== null && r.examBeforeReview !== undefined && r.examBeforeReview !== r.finalExam) {
        exam.append(el("span", { class: "cell-sub", text: `trước phúc khảo ${score(r.examBeforeReview)}` }));
      }
      const state = el("td", { class: "wrap" }, badge(ROW_STATUS[r.status] ?? [r.status, "badge-role"]));
      if (r.note) state.append(el("span", { class: `cell-sub${r.status === "INVALID" ? " is-warning" : ""}`, text: r.note }));
      return el("tr", { class: r.status === "INVALID" ? "is-error" : "" },
        el("td", { class: "num", text: `${r.page}` }),
        student,
        course,
        el("td", { class: "num", text: fmt(r.credits) }),
        el("td", { class: "num", text: score(r.tP1) }),
        el("td", { class: "num", text: score(r.tP2) }),
        exam,
        el("td", { class: "num", text: score(r.courseScore) }),
        el("td", { text: [r.letterGrade, r.resultCode].filter(Boolean).join(", ") || "–" }),
        state);
    }));
  }

  // ----- Thao tác -----

  // ----- Nhiều file: đọc + ghi lần lượt -----

  const afterRead = document.getElementById("after-read");
  const queueBox = document.getElementById("queue");
  const queueRows = document.getElementById("queue-rows");
  const queueSummary = document.getElementById("queue-summary");

  /** Thứ tự xử lý theo tên file "nam-23-24-hk1-dot-2": năm, kỳ, đợt thường < thi lại < phúc khảo/đính chính, số đợt. */
  function orderKey(name) {
    const n = name.toLowerCase();
    const term = n.match(/nam-(\d{2})-(\d{2})-hk([1-3])/);
    const type = /phuc-khao|dinh-chinh/.test(n) ? 3 : /thi-lai/.test(n) ? 2 : 1;
    const dot = Number(n.match(/dot-(\d+)/)?.[1] ?? 0);
    return [term ? Number(term[1]) : 99, term ? Number(term[3]) : 9, type, dot];
  }
  const compareFiles = (a, b) => {
    const ka = orderKey(a.name), kb = orderKey(b.name);
    for (let i = 0; i < ka.length; i++) if (ka[i] !== kb[i]) return ka[i] - kb[i];
    return a.name.localeCompare(b.name, "vi");
  };

  function queueRow(file) {
    const state = el("td", {}, badge(["Chờ", "badge-role"]));
    const result = el("td", { class: "wrap", text: "" });
    const action = el("td", { class: "row-actions" });
    const tr = el("tr", {}, el("td", { class: "wrap", text: file.name }), state, result, action);
    queueRows.append(tr);
    return {
      set(label, cls, text, batchId) {
        state.replaceChildren(badge([label, cls]));
        result.textContent = text ?? "";
        action.replaceChildren(batchId
          ? el("button", { class: "button button-link", type: "button", text: "Xem", onclick: () => open(batchId) })
          : "");
      },
    };
  }

  /** Đọc rồi (tuỳ chọn) ghi một file. File đã tải lên trước đó: dùng lại đợt cũ nếu chưa ghi. */
  async function processFile(file, mode, row, totals) {
    if (file.size > 20_000_000) {
      row.set("Lỗi", "badge-locked", "File lớn hơn 20 MB.");
      totals.failed++;
      return;
    }
    row.set("Đang đọc…", "badge-today", "");
    let batch;
    try {
      const form = new FormData();
      form.append("file", file);
      batch = (await api("/api/admin/grade-imports", { method: "POST", body: form })).batch;
    } catch (error) {
      const again = error.message.match(/đợt #(\d+) \((\w+)\)/);
      if (!again) {
        row.set("Lỗi", "badge-locked", error.message);
        totals.failed++;
        return;
      }
      const id = Number(again[1]);
      if (again[2] === "IMPORTED") {
        row.set("Đã ghi trước đó", "badge-role", `File đã ghi điểm ở đợt #${id}.`, id);
        totals.already++;
        return;
      }
      try {
        batch = (await api(`/api/admin/grade-imports/${id}/revalidate`, { method: "POST" })).batch;
      } catch (revalidateError) {
        row.set("Lỗi", "badge-locked", revalidateError.message, id);
        totals.failed++;
        return;
      }
    }

    const read = `${batch.totalRows} dòng, học kỳ ${batch.semesterName}, ${TYPES[batch.importType] ?? batch.importType}`;
    if (mode === "none" || (mode === "clean" && batch.invalidRows > 0)) {
      row.set(batch.invalidRows ? "Còn dòng lỗi" : "Chưa ghi", batch.invalidRows ? "badge-pending" : "badge-today",
        `${read}${batch.invalidRows ? `, ${batch.invalidRows} dòng lỗi (mở để xem)` : ""}.`, batch.id);
      totals.waiting++;
      return;
    }

    row.set("Đang ghi…", "badge-today", read, batch.id);
    try {
      const result = await api(`/api/admin/grade-imports/${batch.id}/commit`, { method: "POST", body: { skipInvalid: mode === "skip" } });
      row.set("Đã ghi", "badge-active",
        `${read}. Ghi ${result.importedRows}, chờ SV tạo tài khoản ${result.waitingRows}, bỏ qua ${result.skippedRows}`
        + (result.newCourses ? `, thêm ${result.newCourses} môn mới` : "") + ".", batch.id);
      totals.done++;
    } catch (error) {
      row.set("Lỗi khi ghi", "badge-locked", error.message, batch.id);
      totals.failed++;
    }
  }

  uploadForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    hideAlert(alertBox);
    const files = [...fileInput.files].sort(compareFiles);
    if (files.length === 0) {
      showAlert(alertBox, "error", "Chọn file PDF trước.");
      return;
    }
    const mode = afterRead.value;
    if (files.length > 1 || mode !== "none") {
      if (mode !== "none" && !window.confirm(
        `Xử lý ${files.length} file theo thứ tự:\n${files.map((f, i) => `${i + 1}. ${f.name}`).join("\n")}\n\n`
        + (mode === "skip"
          ? "Điểm hợp lệ được ghi ngay vào bảng điểm sinh viên; dòng lỗi bị bỏ qua và KHÔNG ghi lại được. Tiếp tục?"
          : "File không có dòng lỗi được ghi ngay vào bảng điểm sinh viên; file còn lỗi chỉ đọc để bạn xem. Tiếp tục?"))) return;

      const button = document.getElementById("upload");
      setBusy(button, true, "Đang xử lý…");
      fileInput.disabled = afterRead.disabled = true;
      queueRows.replaceChildren();
      queueBox.hidden = false;
      const rows = files.map(queueRow);
      const totals = { done: 0, waiting: 0, already: 0, failed: 0 };
      const started = Date.now();
      for (let i = 0; i < files.length; i++) {
        queueSummary.textContent = `Đang xử lý file ${i + 1}/${files.length}…`;
        await processFile(files[i], mode, rows[i], totals);
      }
      const seconds = Math.round((Date.now() - started) / 1000);
      queueSummary.textContent = `Xong ${files.length} file trong ${seconds} giây: ${totals.done} đã ghi, ${totals.waiting} chờ bạn xem, `
        + `${totals.already} đã ghi từ trước, ${totals.failed} lỗi.`;
      uploadForm.reset();
      afterRead.value = mode;
      fileInput.disabled = afterRead.disabled = false;
      setBusy(button, false);
      await loadBatches();
      return;
    }

    const file = files[0];
    if (file.size > 20_000_000) {
      showAlert(alertBox, "error", "File lớn hơn 20 MB.");
      return;
    }
    const button = document.getElementById("upload");
    setBusy(button, true, "Đang đọc file…");
    try {
      const form = new FormData();
      form.append("file", file);
      const data = await api("/api/admin/grade-imports", { method: "POST", body: form });
      uploadForm.reset();
      status = "";
      q.value = "";
      show(data);
      await loadBatches();
      const b = data.batch;
      showAlert(alertBox, b.invalidRows ? "info" : "success",
        `Đọc được ${b.totalRows} dòng, học kỳ ${b.semesterName}.`
        + (b.invalidRows ? ` Có ${b.invalidRows} dòng lỗi, xem tab Lỗi.` : " Kiểm tra rồi bấm Ghi điểm."));
      detail.scrollIntoView({ behavior: "smooth", block: "start" });
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    } finally {
      setBusy(button, false);
    }
  });

  revalidate.addEventListener("click", async () => {
    hideAlert(alertBox);
    setBusy(revalidate, true, "Đang kiểm tra…");
    try {
      show(await api(`/api/admin/grade-imports/${current.batch.id}/revalidate`, { method: "POST" }));
      status = "";
      await loadBatches();
      showAlert(alertBox, "success", "Đã đối chiếu lại với danh mục môn và tài khoản sinh viên.");
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    } finally {
      setBusy(revalidate, false);
    }
  });

  commit.addEventListener("click", async () => {
    const b = current.batch;
    const skipInvalid = skip.checked;
    if (b.invalidRows > 0 && !skipInvalid) {
      showAlert(alertBox, "error", `Còn ${b.invalidRows} dòng lỗi. Sửa rồi bấm Kiểm tra lại, hoặc chọn "Bỏ qua các dòng lỗi".`);
      return;
    }
    if (!window.confirm(`Ghi điểm của đợt "${b.fileName}" vào bảng điểm sinh viên? Sau khi ghi không xoá được đợt này.`)) return;
    hideAlert(alertBox);
    setBusy(commit, true, "Đang ghi…");
    try {
      const result = await api(`/api/admin/grade-imports/${b.id}/commit`, { method: "POST", body: { skipInvalid } });
      status = "";
      await open(b.id, true);
      await loadBatches();
      showAlert(alertBox, "success", result.message + (result.newCourses ? ` Đã thêm ${result.newCourses} môn mới vào danh mục.` : ""));
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    } finally {
      setBusy(commit, false);
    }
  });

  removeButton.addEventListener("click", async () => {
    const b = current.batch;
    const imported = b.status === "IMPORTED";
    if (!window.confirm(imported
      ? `Huỷ đợt "${b.fileName}" đã ghi điểm?\n\nBảng điểm sinh viên được trả về như trước khi ghi đợt này: môn do đợt này thêm sẽ bị xoá, môn đã có được khôi phục điểm cũ. Các dòng đang chờ sinh viên tạo tài khoản cũng bị xoá. Không hoàn tác được.`
      : `Xoá đợt "${b.fileName}"? Điểm chưa được ghi nên bảng điểm sinh viên không đổi.`)) return;
    setBusy(removeButton, true, imported ? "Đang huỷ…" : "Đang xoá…");
    try {
      const result = await api(`/api/admin/grade-imports/${b.id}`, { method: "DELETE" });
      detail.hidden = true;
      current = null;
      await loadBatches();
      showAlert(alertBox, "success", result.message);
    } catch (error) {
      showAlert(alertBox, "error", error.message);
    } finally {
      setBusy(removeButton, false);
    }
  });

  let timer = null;
  q.addEventListener("input", () => {
    clearTimeout(timer);
    timer = setTimeout(() => current && open(current.batch.id, true), 300);
  });
  document.getElementById("row-filter").addEventListener("submit", (e) => e.preventDefault());

  loadBatches();
}
