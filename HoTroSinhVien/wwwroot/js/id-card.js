// Thẻ sinh viên ở cột trái các trang tài khoản: cập nhật theo những gì người dùng gõ.
// Email trường suy ra từ mã sinh viên (BR-01) -> sinh viên thấy ngay email sẽ nhận mã xác thực.

// Mã SV: ngành (AT|CT|DT) + khóa 01-99 + lớp 01-26 (A-Z) + 2 số thứ tự. Khớp StudentAccountRules ở máy chủ.
export const STUDENT_CODE = /^(AT|CT|DT)(0[1-9]|[1-9]\d)(0[1-9]|1\d|2[0-6])\d{2}$/i;
const SCHOOL_DOMAIN = "actvn.edu.vn";
const MAJORS = { AT: "An toàn thông tin", CT: "Công nghệ thông tin", DT: "Kỹ thuật điện tử viễn thông" };

/** CT080248 -> { cohort: "CT8", className: "CT8B", major: "Công nghệ thông tin" } */
export function parseStudentCode(code) {
  const value = code.trim().toUpperCase();
  if (!STUDENT_CODE.test(value)) return null;
  const majorCode = value.slice(0, 2);
  const cohort = `${majorCode}${Number(value.slice(2, 4))}`;
  const classLetter = String.fromCharCode(64 + Number(value.slice(4, 6)));
  return { cohort, className: `${cohort}${classLetter}`, major: MAJORS[majorCode] };
}

export function schoolEmailOf(code) {
  return `${code.trim().toUpperCase()}@${SCHOOL_DOMAIN}`;
}

export function createIdCard(root) {
  const nameEl = root.querySelector("[data-card-name]");
  const codeEl = root.querySelector("[data-card-code]");
  const emailEl = root.querySelector("[data-card-email]");
  const photoEl = root.querySelector("[data-card-photo]");
  const barcodeEl = root.querySelector("[data-card-barcode]");
  const classEl = root.querySelector("[data-card-class]");

  function setText(el, value, placeholder) {
    if (!el) return;
    el.textContent = value || placeholder;
    el.classList.toggle("id-card-placeholder", !value);
  }

  /** Mã vạch trang trí: mỗi ký tự của mã sinh ra 4 vạch, độ rộng lấy từ các bit của mã ký tự. */
  function renderBarcode(text) {
    if (!barcodeEl) return;
    const source = (text || "KMA-HTSV").toUpperCase();
    const bars = [];
    for (const char of source) {
      const n = char.charCodeAt(0);
      bars.push(1 + (n & 1) * 2, 1 + ((n >> 1) & 1), 1 + ((n >> 2) & 3), 1 + ((n >> 4) & 1));
    }
    barcodeEl.replaceChildren(
      ...bars.map((width, i) => {
        const bar = document.createElement("span");
        bar.style.flexGrow = String(width);
        bar.style.opacity = i % 2 === 0 ? "1" : "0"; // vạch đen xen khoảng trắng
        return bar;
      }),
    );
  }

  function initials(fullName) {
    const words = (fullName || "").trim().split(/\s+/).filter(Boolean);
    if (words.length === 0) return "";
    const last = words[words.length - 1];
    return (words.length > 1 ? words[0][0] + last[0] : last.slice(0, 2)).toUpperCase();
  }

  return {
    update({ code = "", fullName = "" } = {}) {
      const cleanCode = code.trim();
      const isStudent = STUDENT_CODE.test(cleanCode);
      setText(codeEl, isStudent ? cleanCode.toUpperCase() : cleanCode, "Mã sinh viên");
      setText(nameEl, fullName.trim(), "Họ và tên");
      setText(emailEl, isStudent ? schoolEmailOf(cleanCode) : "", `mã-sinh-viên@${SCHOOL_DOMAIN}`);
      const info = parseStudentCode(cleanCode);
      setText(classEl, info ? `Lớp ${info.className}, ${info.major}` : "", "Lớp và ngành tự nhận theo mã");
      if (photoEl) photoEl.textContent = initials(fullName) || "Ảnh";
      renderBarcode(cleanCode);
    },
  };
}
