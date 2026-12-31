import { initAppShell } from "../app-shell.js";
import { api, requireLogin, session } from "../api.js";
import { plan } from "../graduation.mjs";

const id=name=>document.getElementById(name);
const node=(tag,text,cls="")=>Object.assign(document.createElement(tag),{textContent:text,className:cls});
const fmt=(n,d=2)=>n.toFixed(d).replace(".",",");
const floor=n=>fmt(Math.floor(n*10000+1e-8)/10000,4);
const output=id("result");
let data;

function evidence(course){
  const s=course.stats, n=s.peers.length, mark=course.grade;
  const panel=node("details","","comparison");
  const title=n?s.hits+"/"+n+" môn cùng nhóm từng đạt từ "+mark.letterGrade+" · "+s.label:s.label;
  panel.append(node("summary",title));
  if(n){
    panel.append(node("p",s.group+" · "+s.credits+" TC · TB theo tín chỉ "+fmt(s.average)+
      "/4 · Mức tham chiếu "+fmt(s.expected)+"/4."));
    const gap=mark.gradePoint-s.expected;
    panel.append(node("strong",gap>0.005?"Cần cao hơn mức tham chiếu "+fmt(gap)+" điểm hệ 4.":
      "Mục tiêu nằm trong mức tham chiếu của bạn."));
    for(const g of s.peers){
      const row=node("div","","peer");
      const info=[g.credits+" TC",g.academicYear?"Kỳ "+g.termNo+" · "+g.academicYear:"",
        g.related?"Gần chủ đề":"",g.recent?"Kỳ gần nhất":"",g.isOfficial?"":"Điểm tự nhập"].filter(Boolean);
      const name=node("span",g.courseName);
      name.append(node("small",info.join(" · ")));
      row.append(name,node("b",(g.letterGrade??"")+" · "+fmt(g.grade4)+"/4"));
      panel.append(row);
    }
    panel.append(node("small","Mức tham chiếu tính theo tín chỉ, nhân 1,5 cho môn gần chủ đề và 1,2 cho kỳ gần nhất nếu có nhiều kỳ. Số môn từng đạt chỉ mô tả lịch sử."));
  }else panel.append(node("p","Chưa có điểm môn khác cùng nhóm. Mức này được phân bổ theo yêu cầu GPA, chưa có căn cứ dự báo cá nhân."));
  panel.append(node("p",course.credits+" TC × "+fmt(mark.gradePoint)+" = "+fmt(course.credits*mark.gradePoint)+
    " điểm quy đổi"+(course.old!=null?" (thay "+fmt(course.old*course.credits)+" điểm cũ)":"")+"."));
  if(s.lower) panel.append(node("strong","Nếu chỉ đạt "+s.lower.letter+" và giữ nguyên các môn khác, GPA sẽ là "+
    floor(s.lower.gpa)+(s.lower.meets?" · Vẫn đạt mục tiêu.":" · Dưới mục tiêu.")));
  else panel.append(node("small","Đây là mức thấp nhất trong thang điểm đạt được xét."));
  return panel;
}

function display(){
  output.replaceChildren();
  const target=id("target").valueAsNumber;
  try {
    const p=plan(data,target);
    const box=node("div","","decision"+(!p.feasible||p.blocked?" warning":""));
    output.append(box);
    box.append(node("h2",p.feasible?"GPA dự kiến "+floor(p.projected)+" / 4":"Chưa thể đạt "+fmt(target)+" với các môn đã chọn"));
    if(p.high) {
      box.append(node("p","Đã dùng "+p.used+" TC trượt hoặc cải thiện · Giới hạn "+p.limit+" TC nguyên trên "+p.total+" TC toàn ngành."));
      if(p.blocked) box.append(node("strong","Đã vượt 5%. Dù đạt GPA mục tiêu, xếp loại tối đa theo demo là Khá."));
      else if(p.feasible) box.append(node("p","Sau kế hoạch: "+(p.used+p.extra)+" TC. Còn "+(p.limit-p.used-p.extra)+" TC trước khi vượt giới hạn 5%."));
    }
    if(p.outside) box.append(node("p","Có "+p.outside+" môn ngoài chương trình hoặc chưa khớp. Điểm đã tính GPA vẫn được giữ. Kiểm tra lại trước khi đăng ký."));
    if(!p.feasible) {
      box.append(node("p","GPA tối đa theo ràng buộc hiện tại: "+floor(p.max)+". "+
        (p.high && p.withoutLimit>=target?"Vượt giới hạn 5% mới có thể đạt mục tiêu này.":"Hãy đặt mục tiêu thấp hơn hoặc kiểm tra lại bảng điểm.")));
      if(p.rows.length) box.append(node("strong","Bảng dưới là phương án đạt GPA tối đa trong giới hạn, chưa đạt mục tiêu."));
    } else box.append(node("p",p.improvements?"Chỉ học các môn còn lại thì GPA tối đa là "+floor(p.baseMax)+". Cần cải thiện "+p.improvements+" môn D dưới đây.":
      "Không cần học cải thiện. "+(p.rows.length?"Đạt ít nhất các mức điểm dưới đây để giữ mục tiêu.":"Bảng điểm hiện tại đã đạt mục tiêu.")));
    if(!p.feasible && !p.eligible) box.append(node("p","Không có môn D đủ điều kiện để nâng điểm."));
    const scored=p.rows.filter(c=>c.grade);
    if(scored.length){
      const stretch=scored.filter(c=>c.stats.peers.length>=2 && c.stats.hits*2<c.stats.peers.length);
      const limited=scored.filter(c=>c.stats.peers.length<2);
      box.append(node("p","GPA = ("+fmt(p.fixedPoints)+" điểm giữ lại + "+fmt(p.plannedPoints)+
        " điểm kế hoạch) / "+p.credits+" TC = "+floor(p.projected)+"."));
      box.append(node("small","Ưu tiên điểm cao cho nhóm có kết quả tốt, ổn định và môn nhiều tín chỉ. "+
        stretch.length+" môn cần vượt mức thường đạt · "+limited.length+" môn có dưới 2 dẫn chứng."));
    }
    if(p.rows.some(c=>c.elective)) output.append(node("p","Đã chọn một tổ hợp môn tự chọn đủ tín chỉ. Kết quả áp dụng cho tổ hợp này."));
    let section="";
    for(const c of p.rows){
      const title=c.improve?"Học cải thiện":"Học kỳ "+c.semester;
      if(title!==section) {section=title;output.append(node("h3",title))}
      const line=node("div","","course"),left=node("div",""),right=node("div","","mark");
      left.append(node("strong",c.name),node("small",c.kind+" · "+c.credits+" TC"+
        (c.expected!=null && c.grade?" · Tham chiếu "+fmt(c.expected)+"/4":"")));
      right.append(node("strong",c.grade?(c.improve?"D → ":"")+c.grade.letterGrade:"Đạt"),
        node("small",c.grade?"Tổng kết ≥ "+fmt(c.grade.minScore,2)+"/10":"Không tính GPA"));
      line.append(left,right);
      if(c.grade) line.append(evidence(c));
      output.append(line);
    }
  } catch(error) {output.replaceChildren(node("p",error.message,"decision warning"))}
}

export async function initPlan(){
    data=await api("/api/academic-intelligence/graduation");
    id("current").textContent=(data.program.programName??"Chưa chọn chương trình")+" · GPA hiện tại "+(data.current==null?"—":fmt(data.current)+"/4");
    id("calculate").disabled=false;
    id("target-form").onsubmit=e=>{e.preventDefault();display()};
    id("target").oninput=()=>output.replaceChildren();
}

if (requireLogin()) {
  if (session.user?.role !== "STUDENT") location.replace("/home.html");
  else {
    initAppShell();
    initPlan().catch(error => { id("current").textContent = error.message; });
  }
}
