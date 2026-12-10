import { api, session } from "./api.js";

const allowed = u => typeof u?.userId === "string" && u.userId.trim() &&
  ["ADMIN", "STUDENT"].includes(u.role);

function login() {
  // Hết phiên ở khung nổi cũng đưa người dùng về đúng trang sau đăng nhập.
  location.replace("/index.html?next=" + encodeURIComponent(location.pathname + location.search));
}

export function stillSignedIn(user) {
  const current = session.user;
  return Boolean(allowed(user) && session.isLoggedIn && current?.userId === user.userId && current.role === user.role);
}

export async function verifyChatAccount() {
  if (!session.isLoggedIn || !allowed(session.user)) { login(); return null; }
  const user = await api("/api/auth/me");
  if (!stillSignedIn(user)) {
    // Tab có thể còn giữ access token của tài khoản trước.
    sessionStorage.removeItem("htsv.accessToken");
    login();
    return null;
  }
  return user;
}

export function historyKey(user) {
  if (!allowed(user)) throw new Error("Thiếu tài khoản để mở lịch sử.");
  return "htsv.ruby.chats.v1:" + user.userId;
}

export function guardAccount(user) {
  const check = () => {
    if (stillSignedIn(user)) return;
    document.querySelector(".chat-workspace")?.setAttribute("hidden", "");
    document.getElementById("ruby-dock")?.setAttribute("hidden", "");
    login();
  };
  window.addEventListener("storage", check);
  window.addEventListener("pageshow", check);
  window.addEventListener("focus", check);
}
