// Worker chỉ xử lý tin nhắn, không chặn các request của website.
self.addEventListener("message", event => {
  const { id, token, body } = event.data || {};
  if (!/^[a-f0-9-]{36}$/i.test(id) || !token || !body) return;
  event.waitUntil(reply());
  async function reply() {
    let result;
    try {
      const response = await fetch("/api/chatbot/messages", {
        method: "POST", headers: { Authorization: "Bearer " + token, "Content-Type": "application/json" },
        body: JSON.stringify(body)
      });
      const data = await response.json();
      const messages = data.messages?.map(m => m.text).filter(t => typeof t === "string" && t.trim());
      if (!response.ok || !messages?.length) throw new Error(data.detail || "Ruby-bot chưa trả lời được. Hãy thử gửi lại.");
      result = { messages };
    } catch (error) { result = { error: error.message }; }
    const cache = await caches.open("ruby-replies-v1");
    await cache.put("/ruby-replies/" + id, Response.json(result));
  }
});
