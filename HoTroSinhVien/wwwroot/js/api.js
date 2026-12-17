
const ACCESS_KEY = "htsv.accessToken";
const REFRESH_KEY = "htsv.refreshToken";
const USER_KEY = "htsv.user";

function read(storage, key) {
  try {
    return storage.getItem(key);
  } catch {
    return null;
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
  // Lưu kết quả của /login hoặc /refresh.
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

// Lỗi trả về từ API (dạng ProblemDetails).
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

// Kiểm tra phiên đã lưu khi người dùng mở lại trang đăng nhập.
export function restoreSession() {
  return session.refreshToken ? refreshTokens() : Promise.resolve(false);
}

export function homePath(user = session.user) {
  return user?.role === "ADMIN" ? "/admin/home.html" : "/home.html";
}

// Gọi API.
export async function api(path, { method = "GET", body, auth = true, onText, signal } = {}, canRetry = true) {
  if (auth && !session.accessToken && session.refreshToken) {
    await refreshTokens(); // vừa mở lại trình duyệt: chỉ còn refresh token
  }

  // FormData (gửi file): để trình duyệt tự đặt Content-Type multipart kèm boundary
  const isForm = body instanceof FormData;
  const headers = { Accept: onText ? "text/plain, application/json" : "application/json" };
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
      signal,
      headers,
      body: body === undefined ? undefined : isForm ? body : JSON.stringify(body),
    });
  } catch {
    throw new ApiError(0, { detail: "Không kết nối được máy chủ. Kiểm tra mạng rồi thử lại." });
  }

  if (response.status === 204) {
    return null;
  }

  if (response.ok && onText) {
    const reader = response.body.pipeThrough(new TextDecoderStream()).getReader();
    try {
      while (true) {
        const { done, value } = await reader.read();
        if (done) return;
        onText(value);
      }
    } finally {
      reader.releaseLock();
    }
  }
  const data = await response.json().catch(() => null);
  if (response.ok) {
    return data;
  }

  if (auth && response.status === 401) {
    if (data?.code === "TOKEN_EXPIRED" && canRetry && (await refreshTokens())) {
      return api(path, { method, body, auth, onText, signal }, false);
    }
    session.clear();
    goToLogin();
  }

  if (response.status === 403 && data?.code === "PASSWORD_CHANGE_REQUIRED") {
    // Đang ở trang đổi mật khẩu thì không chuyển nữa (chuyển sẽ tải lại trang liên tục)
    if (window.location.pathname !== "/change-password.html") {
      window.location.href = "/change-password.html";
    }
  }

  throw new ApiError(response.status, data);
}

// Trang cần đăng nhập: gọi ở đầu file.
export function requireLogin() {
  if (!session.isLoggedIn) {
    goToLogin();
    return false;
  }
  return true;
}

export function goToLogin() {
  const next = encodeURIComponent(window.location.pathname + window.location.search);
  window.top.location.href = `/index.html?next=${next}`;
}

// Trang đích sau khi đăng nhập.
export function safeNextPath(user = session.user) {
  if (user?.mustChangePassword) return "/change-password.html";

  const fallback = homePath(user);
  const next = new URLSearchParams(window.location.search).get("next");
  if (!next?.startsWith("/") || next.startsWith("//") || next.includes(String.fromCharCode(92))) return fallback;

  const target = new URL(next, location.origin);
  const path = target.pathname.toLowerCase();
  if (target.origin !== location.origin || path === "/" || path === "/index.html") return fallback;
  if (path === "/home.html" || path === "/admin/home.html") return fallback;
  if (path.startsWith("/admin/") && user?.role !== "ADMIN") return fallback;
  return target.pathname + target.search + target.hash;
}

