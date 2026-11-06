// =========================================================================
// Gọi API + quản lý phiên đăng nhập phía trình duyệt.
// - accessToken (30 phút): sessionStorage -> đóng trình duyệt là mất.
// - refreshToken (7 ngày): localStorage -> mở lại trình duyệt vẫn còn đăng nhập.
// Hết hạn access token (code TOKEN_EXPIRED) -> tự gọi /api/auth/refresh rồi gửi lại request.
// =========================================================================

const ACCESS_KEY = "htsv.accessToken";
const REFRESH_KEY = "htsv.refreshToken";
const USER_KEY = "htsv.user";

function read(storage, key) {
  try {
    return storage.getItem(key);
  } catch {
    return null; // trình duyệt chặn bộ nhớ (chế độ riêng tư...) -> coi như chưa đăng nhập
  }
}

function write(storage, key, value) {
  try {
    if (value === null || value === undefined) {
      storage.removeItem(key);
    } else {
      storage.setItem(key, value);
    }
  } catch {
    // bỏ qua: không lưu được thì người dùng phải đăng nhập lại khi tải trang
  }
}

export const session = {
  get accessToken() {
    return read(sessionStorage, ACCESS_KEY);
  },
  get refreshToken() {
    return read(localStorage, REFRESH_KEY);
  },
  get user() {
    const raw = read(localStorage, USER_KEY);
    try {
      return raw ? JSON.parse(raw) : null;
    } catch {
      return null;
    }
  },
  get isLoggedIn() {
    return Boolean(this.refreshToken);
  },
  /** Lưu kết quả của /login hoặc /refresh. */
  save(loginResponse) {
    write(sessionStorage, ACCESS_KEY, loginResponse.accessToken);
    write(localStorage, REFRESH_KEY, loginResponse.refreshToken);
    write(localStorage, USER_KEY, JSON.stringify(loginResponse.user));
  },
  setUser(user) {
    write(localStorage, USER_KEY, JSON.stringify(user));
  },
  clear() {
    write(sessionStorage, ACCESS_KEY, null);
    write(localStorage, REFRESH_KEY, null);
    write(localStorage, USER_KEY, null);
  },
};

/** Lỗi trả về từ API (dạng ProblemDetails). */
export class ApiError extends Error {
  constructor(status, problem) {
    super(problem?.detail || problem?.title || "Đã có lỗi xảy ra. Vui lòng thử lại.");
    this.status = status;
    this.code = problem?.code ?? null;
    this.ruleCode = problem?.ruleCode ?? null;
    this.fieldErrors = problem?.errors ?? {}; // lỗi 400 theo từng ô nhập
  }
}

// Nhiều request cùng hết hạn một lúc -> chỉ gọi /refresh MỘT lần, các request khác chờ chung
let refreshInFlight = null;

async function refreshTokens() {
  if (!refreshInFlight) {
    refreshInFlight = (async () => {
      const refreshToken = session.refreshToken;
      if (!refreshToken) {
        return false;
      }
      try {
        const response = await fetch("/api/auth/refresh", {
          method: "POST",
          headers: { "Content-Type": "application/json", Accept: "application/json" },
          body: JSON.stringify({ refreshToken }),
        });
        if (!response.ok) {
          session.clear();
          return false;
        }
        session.save(await response.json());
        return true;
      } catch {
        return false; // mất mạng: giữ nguyên phiên, lần sau thử lại
      }
    })().finally(() => {
      refreshInFlight = null;
    });
  }
  return refreshInFlight;
}

/**
 * Gọi API. auth = true -> tự gắn access token, tự refresh khi hết hạn.
 * Thành công: trả dữ liệu JSON. Thất bại: ném ApiError.
 */
export async function api(path, { method = "GET", body, auth = true } = {}, canRetry = true) {
  if (auth && !session.accessToken && session.refreshToken) {
    await refreshTokens(); // vừa mở lại trình duyệt: chỉ còn refresh token
  }

  // FormData (gửi file): để trình duyệt tự đặt Content-Type multipart kèm boundary
  const isForm = body instanceof FormData;
  const headers = { Accept: "application/json" };
  if (body !== undefined && !isForm) {
    headers["Content-Type"] = "application/json";
  }
  if (auth && session.accessToken) {
    headers.Authorization = `Bearer ${session.accessToken}`;
  }

  let response;
  try {
    response = await fetch(path, {
      method,
      headers,
      body: body === undefined ? undefined : isForm ? body : JSON.stringify(body),
    });
  } catch {
    throw new ApiError(0, { detail: "Không kết nối được máy chủ. Kiểm tra mạng rồi thử lại." });
  }

  if (response.status === 204) {
    return null;
  }

  const data = await response.json().catch(() => null);
  if (response.ok) {
    return data;
  }

  if (auth && response.status === 401) {
    if (data?.code === "TOKEN_EXPIRED" && canRetry && (await refreshTokens())) {
      return api(path, { method, body, auth }, false);
    }
    session.clear();
    goToLogin();
  }

  if (response.status === 403 && data?.code === "PASSWORD_CHANGE_REQUIRED") {
    window.location.href = "/change-password.html";
  }

  throw new ApiError(response.status, data);
}

/** Trang cần đăng nhập: gọi ở đầu file. Chưa đăng nhập -> chuyển về trang đăng nhập. */
export function requireLogin() {
  if (!session.isLoggedIn) {
    goToLogin();
    return false;
  }
  return true;
}

export function goToLogin() {
  const next = encodeURIComponent(window.location.pathname + window.location.search);
  window.location.href = `/index.html?next=${next}`;
}

/**
 * Trang đích sau khi đăng nhập. Chỉ nhận đường dẫn NỘI BỘ ("/home.html"),
 * không nhận "https://trang-la.com" hay "//trang-la.com" -> chống chuyển hướng tới trang lừa đảo.
 */
export function safeNextPath(fallback = "/home.html") {
  const next = new URLSearchParams(window.location.search).get("next");
  if (next && next.startsWith("/") && !next.startsWith("//") && !next.startsWith("/\\")) {
    return next;
  }
  return fallback;
}
