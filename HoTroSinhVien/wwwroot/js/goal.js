
// @ts-nocheck
// [Tích hợp HoTroSinhVien] Dùng api.js chung (token + tự gia hạn phiên); mã SV lấy từ token ở máy chủ.
import { api, requireLogin, session } from "/js/api.js";

const $ = id => document.getElementById(id);

let currentGpa = 0;
let completedCredits = 0;
let loaded = false;

function fmt(n) {
    return n.toFixed(2);
}

// Lấy GPA hiện tại từ Backend
async function loadGpa() {
    try {
        const data = await api("/api/gpa/dashboard");
        const s = data.summary;

        if (!s || s.gpa4 == null || s.gpaCredits <= 0) {
            throw new Error("Chưa có dữ liệu GPA.");
        }

        currentGpa = Number(s.gpa4);
        completedCredits = Number(s.gpaCredits);

        $("current").value = fmt(currentGpa);
        $("completed").value = completedCredits;

        loaded = true;
        $("calculate").disabled = false;

        calculate();
    } catch (error) {
        $("message").textContent = error.message;
        $("message").className = "error";
    }
}

// Tính GPA tốt nghiệp từ 4 nhóm tín chỉ
function projected(aPlus, a, bPlus, b, remaining) {
    const points =
        aPlus * 4 +
        a * 3.8 +
        bPlus * 3.5 +
        b * 3;

    return (
        currentGpa * completedCredits + points
    ) / (completedCredits + remaining);
}

// Tạo các phương án kết hợp 4 mức điểm
function findScenarios(remaining, target) {
    const found = [];
    const seen = new Set();

    const required =
        target * (completedCredits + remaining)
        - currentGpa * completedCredits;

    // Thử nhiều tỷ lệ B và B+
    const ratios = [0, 0.05, 0.1, 0.15, 0.2, 0.3];

    for (const br of ratios) {
        for (const bpr of ratios) {
            const b = Math.floor(remaining * br);
            const bPlus = Math.floor(remaining * bpr);

            // Ban đầu các tín chỉ khác đều A
            const available = remaining - b - bPlus;
            if (available < 0) continue;

            const base =
                b * 3 + bPlus * 3.5 + available * 3.8;

            // Cần bao nhiêu tín chỉ nâng từ A lên A+
            const minAPlus = Math.max(
                0,
                Math.ceil((required - base - 1e-9) / 0.2)
            );

            if (minAPlus > available) continue;

            for (const extra of [0, 1, 3]) {
                const aPlus = minAPlus + extra;
                if (aPlus > available) continue;

                const a = available - aPlus;

                const gpa = projected(
                    aPlus, a, bPlus, b, remaining
                );

                if (gpa + 1e-9 < target) continue;

                const key = [aPlus, a, bPlus, b].join("-");
                if (seen.has(key)) continue;
                seen.add(key);

                found.push({
                    aPlus, a, bPlus, b, gpa,
                    diversity: [aPlus, a, bPlus, b]
                        .filter(x => x > 0).length
                });
            }
        }
    }

    // Trường hợp mục tiêu quá cao:
    // bổ sung phương án toàn bộ A+
    const allPlus = projected(
        remaining, 0, 0, 0, remaining
    );

    if (allPlus + 1e-9 >= target) {
        const key = [remaining, 0, 0, 0].join("-");
        if (!seen.has(key)) {
            found.push({
                aPlus: remaining,
                a: 0,
                bPlus: 0,
                b: 0,
                gpa: allPlus,
                diversity: 1
            });
        }
    }

    // Ưu tiên đủ B, B+, A, A+
    found.sort((x, y) =>
        y.diversity - x.diversity ||
        x.gpa - y.gpa ||
        x.aPlus - y.aPlus
    );

    // Chọn các phương án khác nhau
    const selected = [];

    for (const item of found) {
        const similar = selected.some(x =>
            Math.abs(x.aPlus - item.aPlus) < 3 &&
            Math.abs(x.bPlus - item.bPlus) < 3 &&
            Math.abs(x.b - item.b) < 3
        );

        if (!similar) selected.push(item);
        if (selected.length === 5) break;
    }

    return selected;
}

// Hiển thị kết quả
function calculate() {
    if (!loaded) return;

    const remaining = Number($("remaining").value);
    const target = Number($("target").value);

    $("result").classList.add("hidden");
    $("maximum").textContent = "";

    if (
        $("remaining").value.trim() === "" ||
        $("target").value.trim() === "" ||
        !Number.isInteger(remaining) ||
        remaining < 1 || remaining > 300 ||
        !Number.isFinite(target) ||
        target < 0 || target > 4
    ) {
        $("message").textContent =
            "Vui lòng nhập tín chỉ và GPA mục tiêu hợp lệ.";
        $("message").className = "error";
        return;
    }

    const max = (
        currentGpa * completedCredits +
        remaining * 4
    ) / (completedCredits + remaining);

    const required = (
        target * (completedCredits + remaining) -
        currentGpa * completedCredits
    ) / remaining;

    $("maximum").textContent =
        "GPA tốt nghiệp tối đa: " + fmt(max);

    if (target > max + 1e-9) {
        $("message").className = "error";
        $("message").textContent =
            "Mục tiêu " + fmt(target) +
            " vượt quá khả năng. " +
            "Ngay cả khi tất cả tín chỉ còn lại đạt A+, " +
            "GPA tối đa chỉ là " + fmt(max) + ".";
        return;
    }

    $("message").className = "ok";
    $("message").textContent =
        "Mục tiêu khả thi. GPA trung bình cần đạt " +
        "trên các tín chỉ còn lại: " + fmt(required);

    const scenarios = findScenarios(remaining, target);
    const holder = $("scenarios");
    holder.innerHTML = "";

    scenarios.forEach((s, i) => {
        const section = document.createElement("section");

        const heading = document.createElement("h3");
        heading.textContent = "Phương án " + (i + 1);
        section.appendChild(heading);

        const table = document.createElement("table");
        table.innerHTML =
            "<tr><th>B</th><th>B+</th><th>A</th><th>A+</th>" +
            "<th>GPA dự kiến</th></tr>" +
            "<tr><td>" + s.b + "</td><td>" + s.bPlus +
            "</td><td>" + s.a + "</td><td>" + s.aPlus +
            "</td><td>" + fmt(s.gpa) + "</td></tr>";

        section.appendChild(table);
        holder.appendChild(section);
    });

    if (scenarios.length === 0) {
        holder.textContent =
            "Chưa tìm được tổ hợp trong các tỷ lệ thử nghiệm.";
    }

    $("result").classList.remove("hidden");
}

$("calculate").addEventListener("click", calculate);

// Chỉ sinh viên: chưa đăng nhập -> trang đăng nhập; Admin -> trang chính
if (requireLogin()) {
    if (session.user?.role === "STUDENT") {
        loadGpa();
    } else {
        window.location.replace("/home.html");
    }
}
