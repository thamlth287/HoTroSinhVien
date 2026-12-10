// Chuyển liên kết đã lưu từ bản workspace cũ về trang chức năng.
let path = "/home.html";
try {
  const url = new URL(decodeURIComponent(location.hash.slice(1)), location.origin);
  if (url.origin === location.origin && url.pathname.endsWith(".html") &&
      url.pathname !== "/student-workspace.html") path = url.pathname + url.search + url.hash;
} catch {}
location.replace(path);
