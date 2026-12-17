// Run after optimization-plans.integration.mjs on the isolated FR12 fixture.
import assert from "node:assert/strict";
import {createRequire} from "node:module";
import {createServer} from "node:http";
const {chromium}=createRequire(import.meta.url)("playwright");
assert.ok(process.env.FR09_TEST_PASS);
const origin="http://127.0.0.1:5297";
const browser=await chromium.launch({channel:"chrome",headless:true});
let mock;
try{
  if(process.env.Ollama__Model==="fr13-test"){
    mock=createServer(async(req,res)=>{
      let data="";
      for await(const chunk of req)data+=chunk;
      if(req.url!=="/api/generate"||/CT089815|R15M001|FR12 Test|UC02/i.test(data)||!JSON.parse(data).stream)
        return res.writeHead(400).end();
      res.write(JSON.stringify({response:"Hãy xem M1. ",done:false})+"\n");
      setTimeout(()=>res.end(JSON.stringify({response:"<img src=x>Đã xong.",done:true})+"\n"),1000);
    });
    await new Promise((resolve,reject)=>mock.once("error",reject).listen(11434,"127.0.0.1",resolve));
  }
  const page=await browser.newPage();
  page.setDefaultTimeout(15000);
  await page.route("**/*",route=>new URL(route.request().url()).origin===origin?route.continue():route.abort());
  const click=id=>page.locator("#"+id).click();
  const button=name=>page.getByRole("button",{name,exact:true}).click();
  const body=page.locator("#goal-library-body");
  async function login(){
    await page.goto(origin+"/index.html?next=/gpa/simulation.html");
    await page.fill("#login-form [name=userId]","CT089815");
    await page.fill("#login-form [name=password]",process.env.FR09_TEST_PASS);
    await page.click("#login-form button[type=submit]");
    await page.waitForURL("**/gpa/simulation.html");
  }
  async function open(name){
    await click("goal-open");
    const loaded=page.waitForResponse(r=>r.url()===origin+"/api/optimization-plans"&&r.request().method()==="GET",{timeout:40000});
    await click("goal-library");
    const response=await loaded;
    assert.equal(response.status(),200,"Không tải được danh sách kế hoạch");
    assert.ok((await response.json()).some(p=>p.name===name),"Thiếu kế hoạch sau đăng nhập");
    const card=body.locator("article").filter({hasText:name}).first();
    await card.getByRole("button",{name:"Mở lại trong giả lập"}).click();
    const rows=page.locator("#goal-restored tbody tr");
    await rows.first().waitFor();
    const values=await rows.allTextContents();
    assert.equal(values.length,18);
    assert.equal(values.filter(x=>x.includes("Đã khóa")).length,4);
    assert.equal(values.filter(x=>x.includes("NEEDS_VERIFICATION")).length,2);
    return values;
  }
  await login();
  await open("UC02 <b>kiểm thử</b>");
  await button("Tính lại và so sánh");
  await body.getByRole("button",{name:"Giải thích kế hoạch"}).click();
  await body.getByText(/GPA dự kiến .*94 TC/).first().waitFor();
  if(mock){
    await body.getByText(/Hãy xem M1/).first().waitFor();
    assert.doesNotMatch(await body.textContent(),/Đã xong/);
    await body.getByText(/<img src=x>Đã xong/).first().waitFor();
  }
  await page.locator("#goal-library-body:not([inert])").waitFor({timeout:100000});
  if(process.env.FR13_TEST_MODEL){
    assert.match(await body.textContent(),/Gợi ý từ AI/);
    assert.doesNotMatch(await body.textContent(),/Không nhận được đầy đủ/);
  }
  assert.equal(await body.locator("script, img").count(),0);
  await button("Lưu thành kế hoạch mới");
  const name="UC02 UI "+Date.now();
  await body.getByLabel("Tên kế hoạch").fill(name);
  await body.getByRole("button",{name:"Lưu",exact:true}).click();
  await body.getByText(name,{exact:false}).first().waitFor();
  await page.reload();
  const saved=await open(name);
  await click("goal-close");
  if(!await page.locator("#logout").isVisible())await page.locator(".ruby-avatar").click();
  await click("logout");
  await page.waitForURL("**/index.html");
  await login();
  assert.deepEqual(await open(name),saved);
  console.log("Chrome FR13: report, replay, save, reload, logout, login, exact rows OK");
}finally{
  mock?.close();
  await browser.close();
}
