// Biểu đồ SVG nhỏ, tự viết (không thêm thư viện): đường theo thời gian và cột theo nhóm.
const NS = "http://www.w3.org/2000/svg";
const M = { top: 16, right: 16, bottom: 28, left: 40 };

function svgEl(tag, attrs = {}) {
  const n = document.createElementNS(NS, tag);
  for (const [k, v] of Object.entries(attrs)) n.setAttribute(k, String(v));
  return n;
}

// Trục y "đẹp": 0 .. max làm tròn, 4 vạch.
function niceTicks(max) {
  if (max <= 0) return [0, 1];
  const raw = max / 4;
  const pow = 10 ** Math.floor(Math.log10(raw));
  const step = [1, 2, 2.5, 5, 10].map((m) => m * pow).find((s) => s >= raw);
  const ticks = [];
  for (let v = 0; v <= max + step * 0.001; v += step) ticks.push(v);
  if (ticks[ticks.length - 1] < max) ticks.push(ticks[ticks.length - 1] + step);
  return ticks;
}

function fmt(n) {
  return Number(n).toLocaleString("vi-VN");
}

// Khung chung: svg + tooltip + hàm vẽ lại khi đổi kích thước.
function frame(container, height, draw) {
  container.replaceChildren();
  container.classList.add("chart");
  const tip = document.createElement("div");
  tip.className = "chart-tip";
  tip.hidden = true;
  const svg = svgEl("svg", { role: "img", height });
  container.append(svg, tip);

  const render = () => {
    const width = Math.max(container.clientWidth, 240);
    svg.setAttribute("viewBox", `0 0 ${width} ${height}`);
    svg.setAttribute("width", width);
    svg.replaceChildren();
    draw(svg, width, height, tip);
  };
  render();
  const ro = new ResizeObserver(() => render());
  ro.observe(container);
  return { svg, tip };
}

function grid(svg, width, height, ticks, y) {
  const g = svgEl("g", { class: "chart-grid" });
  for (const t of ticks) {
    const yy = y(t);
    g.append(svgEl("line", { x1: M.left, x2: width - M.right, y1: yy, y2: yy }));
    const label = svgEl("text", { x: M.left - 6, y: yy + 4, "text-anchor": "end", class: "chart-axis" });
    label.textContent = fmt(t);
    g.append(label);
  }
  svg.append(g);
}

function showTip(tip, container, x, y, title, rows) {
  tip.replaceChildren();
  const h = document.createElement("strong");
  h.textContent = title;
  tip.append(h);
  for (const r of rows) {
    const line = document.createElement("div");
    if (r.color) {
      const sw = document.createElement("span");
      sw.className = "chart-swatch";
      sw.style.background = r.color;
      line.append(sw);
    }
    line.append(`${r.name}: `);
    const b = document.createElement("b");
    b.textContent = r.value;
    line.append(b);
    tip.append(line);
  }
  tip.hidden = false;
  const box = container.getBoundingClientRect();
  const left = Math.min(Math.max(x + 12, 0), box.width - tip.offsetWidth - 4);
  tip.style.left = `${left}px`;
  tip.style.top = `${Math.max(y - tip.offsetHeight - 8, 0)}px`;
}

// Biểu đồ đường theo thời gian, nhiều dãy, một trục y.
export function lineChart(container, { labels, series, title, height = 240 }) {
  container.setAttribute("aria-label", title);
  frame(container, height, (svg, width, h, tip) => {
    const max = Math.max(1, ...series.flatMap((s) => s.values));
    const ticks = niceTicks(max);
    const top = ticks[ticks.length - 1];
    const plotW = width - M.left - M.right;
    const x = (i) => M.left + (labels.length === 1 ? plotW / 2 : (i * plotW) / (labels.length - 1));
    const y = (v) => M.top + (h - M.top - M.bottom) * (1 - v / top);
    grid(svg, width, h, ticks, y);

    // Nhãn trục x: thưa bớt để không chồng chữ
    const every = Math.ceil(labels.length / Math.max(2, Math.floor(plotW / 56)));
    labels.forEach((l, i) => {
      if (i % every && i !== labels.length - 1) return;
      const t = svgEl("text", { x: x(i), y: h - 8, "text-anchor": "middle", class: "chart-axis" });
      t.textContent = l;
      svg.append(t);
    });

    for (const s of series) {
      const d = s.values.map((v, i) => `${i ? "L" : "M"}${x(i).toFixed(1)},${y(v).toFixed(1)}`).join("");
      svg.append(svgEl("path", { d, fill: "none", stroke: s.color, "stroke-width": 2, "stroke-linejoin": "round", "stroke-linecap": "round" }));
    }

    // Đường dọc + điểm khi rê chuột
    const cross = svgEl("line", { class: "chart-cross", y1: M.top, y2: h - M.bottom, visibility: "hidden" });
    const dots = series.map((s) => svgEl("circle", { r: 4, fill: s.color, stroke: "#fff", "stroke-width": 2, visibility: "hidden" }));
    svg.append(cross, ...dots);

    const hit = svgEl("rect", { x: M.left, y: M.top, width: plotW, height: h - M.top - M.bottom, fill: "transparent" });
    const move = (ev) => {
      const r = svg.getBoundingClientRect();
      const px = ev.clientX - r.left;
      const i = Math.round(((px - M.left) / plotW) * (labels.length - 1));
      const idx = Math.min(Math.max(i, 0), labels.length - 1);
      cross.setAttribute("x1", x(idx));
      cross.setAttribute("x2", x(idx));
      cross.setAttribute("visibility", "visible");
      dots.forEach((d, k) => {
        d.setAttribute("cx", x(idx));
        d.setAttribute("cy", y(series[k].values[idx]));
        d.setAttribute("visibility", "visible");
      });
      showTip(tip, svg.parentElement, x(idx), Math.min(...series.map((s) => y(s.values[idx]))), labels[idx],
        series.map((s) => ({ name: s.name, value: fmt(s.values[idx]), color: s.color })));
    };
    hit.addEventListener("pointermove", move);
    hit.addEventListener("pointerdown", move);
    hit.addEventListener("pointerleave", () => {
      cross.setAttribute("visibility", "hidden");
      dots.forEach((d) => d.setAttribute("visibility", "hidden"));
      tip.hidden = true;
    });
    svg.append(hit);
  });
}

// Biểu đồ cột (một dãy).
export function columnChart(container, { labels, values, color, title, valueName, height = 220 }) {
  container.setAttribute("aria-label", title);
  frame(container, height, (svg, width, h, tip) => {
    const max = Math.max(1, ...values);
    const ticks = niceTicks(max);
    const top = ticks[ticks.length - 1];
    const plotW = width - M.left - M.right;
    const band = plotW / labels.length;
    const barW = Math.min(24, Math.max(band - 2, 2));   // cách nhau ít nhất 2px
    const base = h - M.bottom;
    const y = (v) => M.top + (h - M.top - M.bottom) * (1 - v / top);
    grid(svg, width, h, ticks, y);

    const every = Math.ceil(labels.length / Math.max(2, Math.floor(plotW / 28)));
    labels.forEach((l, i) => {
      const cx = M.left + band * i + band / 2;
      if (i % every === 0) {
        const t = svgEl("text", { x: cx, y: h - 8, "text-anchor": "middle", class: "chart-axis" });
        t.textContent = l;
        svg.append(t);
      }
      const v = values[i];
      const hh = base - y(v);
      if (hh > 0) {
        // Đầu cột bo 4px, chân cột vuông
        const r = Math.min(4, hh, barW / 2);
        const x0 = cx - barW / 2;
        const x1 = cx + barW / 2;
        const yt = base - hh;
        svg.append(svgEl("path", {
          d: `M${x0},${base}V${yt + r}Q${x0},${yt} ${x0 + r},${yt}H${x1 - r}Q${x1},${yt} ${x1},${yt + r}V${base}Z`,
          fill: color,
        }));
      }
      // Vùng rê chuột rộng cả dải, lớn hơn cột
      const hit = svgEl("rect", { x: M.left + band * i, y: M.top, width: band, height: base - M.top, fill: "transparent" });
      const show = () => showTip(tip, svg.parentElement, cx, y(v), l, [{ name: valueName, value: fmt(v), color }]);
      hit.addEventListener("pointerenter", show);
      hit.addEventListener("pointerdown", show);
      hit.addEventListener("pointerleave", () => { tip.hidden = true; });
      svg.append(hit);
    });
  });
}

// A missing observation leaves a gap. A measured zero sits at the centre.
export function radarChart(container, skills) {
  container.replaceChildren();
  if (!skills.some(s => s.score100 != null)) {
    container.textContent = "Chưa có điểm kỹ năng cho nguồn trọng số này.";
    return;
  }
  const svg = svgEl("svg", { viewBox:"-180 -180 360 360", role:"img",
    "aria-label":skills.map(s => s.skillName + " " + (s.score100?.toFixed(1) ?? "chưa có điểm")).join(", ") });
  const point = (index, radius) => {
    const angle = index * 2 * Math.PI / skills.length;
    return [Math.sin(angle)*radius, -Math.cos(angle)*radius];
  };
  for (const radius of [30,60,90,120]) {
    svg.append(svgEl("circle", {r:radius, fill:"none", stroke:"currentColor", opacity:.17}));
  }
  skills.forEach((skill,i) => {
    const [x2,y2] = point(i,120);
    const [x,y] = point(i,148);
    const value = skill.score100;
    svg.append(svgEl("line", {x2,y2, stroke:"currentColor", opacity:.3,
      "stroke-dasharray":value == null ? "4 4" : "none"}));
    const label = svgEl("text", {x,y:y+4,"text-anchor":"middle","font-size":11,fill:"currentColor"});
    label.textContent = (i+1) + " · " + (value == null ? "–" : Math.round(value));
    svg.append(label);
    if (value == null) return;
    const [cx,cy] = point(i,value*1.2);
    const next = skills[(i+1)%skills.length].score100;
    if (next != null) {
      const [nx,ny] = point(i+1,next*1.2);
      svg.append(svgEl("line",{x1:cx,y1:cy,x2:nx,y2:ny,stroke:"var(--primary)","stroke-width":2}));
    }
    const dot = svgEl("circle",{cx,cy,r:4,fill:"var(--primary)"});
    const title = svgEl("title");
    title.textContent = skill.skillName + " · " + value.toFixed(2);
    dot.append(title);
    svg.append(dot);
  });
  container.append(svg);
}
