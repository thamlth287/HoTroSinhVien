// Recommendations are estimates. Grade thresholds always come from the selected plan.
export function outlook(points, total, left, target, ceiling) {
  if (!(total > 0 && left > 0 && left <= total && ceiling > 0) ||
      ![points,total,left,target,ceiling].every(Number.isFinite)) return null;
  const needed = Math.max(0,(target*total-points)/left);
  return {needed, max:(points+left*ceiling)/total, possible:needed<=ceiling+1e-9};
}

export function exam(target, current, weight) {
  if (![target,current,weight].every(Number.isFinite) || target<0 || target>10 ||
      current<0 || current>10 || weight<=0 || weight>100) return null;
  return Math.max(0,Math.ceil((target*100-current*(100-weight))*100/weight-1e-8)/100);
}

// Largest remainder rounding keeps the sum exactly equal to the weekly budget.
export function minutes(weights, hours) {
  const total = Math.round(hours*60);
  if (!weights.length || !Number.isFinite(total) || total<1 || hours>168 ||
      weights.some(w=>!Number.isFinite(w)||w<=0)) return [];
  const sum = weights.reduce((a,b)=>a+b,0);
  const raw = weights.map(w=>w*total/sum);
  const result = raw.map(Math.floor);
  const order = result.map((n,i)=>({i,r:raw[i]-n})).sort((a,b)=>b.r-a.r);
  const extra = total-result.reduce((a,b)=>a+b,0);
  for (const {i} of order.slice(0,extra)) result[i]++;
  return result;
}

function method(name) {
  const topics = [
    [/triết học|chính trị|chủ nghĩa xã hội|đảng cộng sản|tư tưởng hồ chí minh/i,"So sánh các luận điểm, lập trục thời gian rồi tự trình bày bằng ví dụ."],
    [/mạch|vi xử lý|nhúng|hệ điều hành|điện tử/i,"Vẽ sơ đồ khối, dự đoán đầu ra rồi đối chiếu với bài thực hành."],
    [/cơ sở dữ liệu|sql/i,"Vẽ quan hệ giữa các bảng, viết truy vấn rồi kiểm tra với dữ liệu mẫu."],
    [/mạng máy tính|truyền dữ liệu/i,"Vẽ đường đi của gói tin và kiểm tra lại từng bước bằng bài thực hành."],
    [/tiếng anh|ngoại ngữ/i,"Ôn từ theo cụm, đọc một đoạn ngắn rồi tự tóm tắt mà không nhìn tài liệu."],
    [/trí tuệ nhân tạo|học máy/i,"Tính tay một ví dụ nhỏ, sau đó lập trình và so sánh kết quả."],
    [/lập trình|thuật toán|phần mềm|web/i,"Tự viết một chức năng nhỏ, bổ sung ca kiểm thử và ghi lại lỗi đã sửa."],
    [/toán|giải tích|đại số|xác suất/i,"Làm bài theo dạng, đánh dấu bước sai và làm lại sau hai ngày."],
    [/đồ án|thực tập/i,"Chia mục tiêu thành sản phẩm nhỏ theo tuần và xin phản hồi sau mỗi mốc."]
  ];
  return topics.find(([re])=>re.test(name))?.[1] ??
    "Chọn một mục trong đề cương, tự trả lời câu hỏi và làm lại phần còn sai.";
}

const node=(tag,text)=>Object.assign(document.createElement(tag),{textContent:text});
export function study(root,list) {
  const rows=list.filter(x=>x.grade && x.course.credits>0);
  root.hidden=!rows.length;
  root.replaceChildren();
  if(!rows.length) return;
  const terms=node("select","");
  const term=x=>String(x.course.semester || "Chưa xếp kỳ");
  for(const t of new Set(rows.map(term))) terms.add(new Option(t,t));
  const hours=Object.assign(node("input",""),{type:"number",min:0.5,max:168,step:0.5,value:root.dataset.hours||"15"});
  function field(title,input) {
    const label=node("label",title);
    label.append(input);
    return label;
  }
  const cards=node("div","");
  cards.className="coach-grid";
  root.append(node("h3","4 · Lịch tự học theo tuần"),node("p","Chọn kỳ và quỹ giờ tự học. Gợi ý chia theo tín chỉ, tăng ưu tiên khi điểm mục tiêu cao hơn dự kiến đáng tin cậy. Bạn có thể chọn thêm môn cần hỗ trợ. Các điều chỉnh ở đây chỉ dùng để thử."),
    field("Học kỳ",terms),field("Giờ mỗi tuần",hours),cards);
  function render() {
    const group=rows.filter(x=>term(x)===terms.value);
    cards.replaceChildren();
    const controls=group.map(({course,grade,detail})=>{
      const card=node("article","");
      const time=node("strong","");
      const boost=Object.assign(node("input",""),{type:"checkbox"});
      const reliable=detail?.confidenceLevel==="SUFFICIENT" && detail.expectedGrade!=null && !detail.usedFallback;
      const gap=reliable?Math.max(0,grade.gradePoint-detail.expectedGrade):0;
      card.append(time,node("h4",course.name+" · "+course.credits+" TC"),
        node("p","Mục tiêu "+grade.letterGrade+" ("+grade.gradePoint+"/4) · "+
          (reliable?"Dự kiến "+detail.expectedGrade.toFixed(2)+"/4":"Chưa đủ căn cứ dự báo")),
        node("p",method(course.name)),field("Ưu tiên thêm 50% trọng số",boost));
      if(grade.minScore!=null) {
        const box=node("details","");
        const input=()=>Object.assign(node("input",""),{type:"number",step:"any",min:0,max:10});
        const avg=input(), weight=input(), result=node("output","");
        weight.max=100;
        box.append(node("summary","Tính điểm thi để đạt "+grade.minScore+"/10"),
          field("Điểm TB có trọng số phần đã học /10",avg),field("Tỷ trọng thi còn lại (%)",weight),result,
          node("small","Ước tính trước làm tròn. Kiểm tra thêm điểm liệt và quy định học phần."));
        box.oninput=()=>{
          const w=weight.valueAsNumber;
          const n=exam(grade.minScore,w===100?0:avg.valueAsNumber,w);
          result.textContent=n==null?"Nhập điểm 0–10 và tỷ trọng trên 0 đến 100%.":n>10?
            "Cần trên 10. Hãy hạ mục tiêu môn này và tính lại các môn khác.":"Cần ít nhất "+n.toFixed(2)+"/10.";
        };
        card.append(box);
      }
      cards.append(card);
      return {time,boost,weight:course.credits*(1+Math.min(gap,1))};
    });
    function update() {
      const allocation=minutes(controls.map(c=>c.weight*(c.boost.checked?1.5:1)),hours.validity.valid?hours.valueAsNumber:NaN);
      if(allocation.length) root.dataset.hours=hours.value;
      controls.forEach(({time},i)=>{
        const n=allocation[i];
        time.textContent=n==null?"Nhập 0,5–168 giờ, bước 0,5":Math.floor(n/60)+" giờ "+n%60+" phút / tuần";
      });
    }
    hours.oninput=update;
    controls.forEach(c=>c.boost.onchange=update);
    update();
  }
  terms.onchange=render;
  render();
}