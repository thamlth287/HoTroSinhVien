// Mã SV: ngành (AT|CT|DT) + khóa + lớp + số thứ tự, VD CT080248.
export const STUDENT_CODE = /^(AT|CT|DT)(0[1-9]|[1-9]\d)(0[1-9]|1\d|2[0-6])\d{2}$/i;

// Email trường suy ra từ mã SV (BR-01)
export function schoolEmailOf(code) {
  return `${code.trim().toUpperCase()}@actvn.edu.vn`;
}
