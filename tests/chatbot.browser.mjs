// Run through tests/fr13.mjs --fr14-browser after the --fr14 SQL fixture.
import assert from "node:assert/strict";
import {createRequire} from "node:module";
const {chromium}=createRequire(import.meta.url)("playwright");
const origin="http://127.0.0.1:5297";
const browser=await chromium.launch({channel:"chrome",headless:true});
try{
  const page=await browser.newPage();
  page.setDefaultTimeout(45000);
  await page.route("**/*",route=>new URL(route.request().url()).origin===origin?route.continue():route.abort());
  await page.goto(origin+"/index.html?next=/chatbot/index.html");
  await page.fill("#login-form [name=userId]","CT089815");
  await page.fill("#login-form [name=password]",process.env.FR09_TEST_PASS);
  await page.click("#login-form button[type=submit]");
  await page.waitForURL("**/chatbot/index.html");
  await page.locator("[data-personal]").first().waitFor();
  const replies=page.locator("#chat-messages .chat-message.assistant");
  async function ask(text,pattern){
    const index=await replies.count();
    const input=page.locator("#chat-input");
    await input.fill(text);
    await input.press("Enter");
    await replies.nth(index).waitFor();
    assert.match(await replies.nth(index).innerText(),pattern);
  }
  await ask("Nếu môn R15M018 được C thì sao?",/018 đạt C,.*GPA dự kiến/);
  await ask("Còn nếu môn đó được B thì sao?",/018 đạt B,.*GPA dự kiến/);
  await ask("Môn đó cần đạt điểm gì?",/018.*mục tiêu C .*đã khóa/);
  await ask("Quên môn vừa hỏi",/Đã quên/);
  await ask("Còn B+ thì sao?",/chưa xác định/);
  await ask("Nếu môn R15M018 được C thì sao?",/018 đạt C,/);
  await page.click("#chat-new");
  await ask("Môn đó cần đạt điểm gì?",/chưa xác định/);
  console.log("FR14 Chrome: follow-up, unchanged target, forget and new chat OK");
}finally{
  await browser.close();
}
