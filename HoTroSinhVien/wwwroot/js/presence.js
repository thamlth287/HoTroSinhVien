// H6: báo cho máy chủ "trình duyệt này vẫn đang mở trang" mỗi 30 giây (BR-24).
// visitorId là mã ngẫu nhiên của trình duyệt, không chứa thông tin cá nhân.
import { session } from "./api.js";

const VISITOR_KEY = "htsv.visitorId";

function visitorId() {
  try {
    let id = localStorage.getItem(VISITOR_KEY);
    if (!id) {
      id = crypto.randomUUID();
      localStorage.setItem(VISITOR_KEY, id);
    }
    return id;
  } catch {
    return null; // không lưu được -> bỏ qua, không đếm trình duyệt này
  }
}

let timer = null;

async function beat() {
  const id = visitorId();
  if (!id) return;

  let nextSeconds = 30;
  try {
    const headers = { "Content-Type": "application/json" };
    if (session.accessToken) {
      headers.Authorization = `Bearer ${session.accessToken}`; // gắn với tài khoản nếu đang đăng nhập
    }
    const response = await fetch("/api/presence/heartbeat", {
      method: "POST",
      headers,
      body: JSON.stringify({ visitorId: id }),
      keepalive: true,
    });
    if (response.ok) {
      nextSeconds = (await response.json()).nextHeartbeatSeconds || 30;
    }
  } catch {
    // mất mạng: thử lại ở nhịp sau
  }
  timer = setTimeout(beat, nextSeconds * 1000);
}

export function startPresence() {
  if (timer === null) {
    timer = 0;
    beat();
  }
}
