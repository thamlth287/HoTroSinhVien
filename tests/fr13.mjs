// Windows, SQL Express. Run after building tests/FR09Fixture (Debug).
import { spawn, execFileSync } from "node:child_process";
import { randomBytes } from "node:crypto";
import { once } from "node:events";
import { createServer } from "node:net";
import { fileURLToPath } from "node:url";

const tests=fileURLToPath(new URL("./",import.meta.url));
const web=fileURLToPath(new URL("../HoTroSinhVien/",import.meta.url));
const model=process.env.FR13_TEST_MODEL?.trim();
const chatBrowser=process.argv.includes("--fr14-browser");
const chat=chatBrowser||process.argv.includes("--fr14");
if(model==="fr13-test")throw Error("fr13-test is reserved for the mock server.");
const secret=()=>randomBytes(32).toString("base64");
const env={...process.env,
  DOTNET_gcServer:"0",
  ConnectionStrings__DefaultConnection:String.raw`Server=.\SQLEXPRESS;Database=HoTroSinhVien_SkillTest_1797332037387;Integrated Security=true;TrustServerCertificate=true;Connect Timeout=45`,
  ASPNETCORE_ENVIRONMENT:"Development",DOTNET_ENVIRONMENT:"Development",
  "Logging__LogLevel__Microsoft.Hosting.Lifetime":"Information",
  "Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command":"Warning",
  Reminder__SchedulerEnabled:"false",AdminSeed__Password:" ",Email__Host:"127.0.0.1",
  Email__Username:"fixture@example.invalid",Email__Password:secret(),
  Jwt__SigningKey:secret(),VerificationCode__HmacSecret:secret(),FR09_TEST_PASS:secret()+"X8!",
  Ollama__Model:model||"fr13-test"
};
if(!model&&!chat){
  const port=createServer();
  port.listen(11434,"127.0.0.1");
  await once(port,"listening");
  port.close();
}
const fixture=(...args)=>execFileSync("dotnet",["FR09Fixture/bin/Debug/net10.0/FR09Fixture.dll","--fr12",...args],
  {cwd:tests,env,stdio:"inherit"});
fixture("--fr13","--check-weights");
const server=spawn("dotnet",["bin/Debug/net10.0/HoTroSinhVien.dll","--urls","http://127.0.0.1:5297"],
  {cwd:web,env,stdio:["ignore","pipe","inherit"],windowsHide:true});
const exited=once(server,"exit");
try{
  await new Promise((resolve,reject)=>{
    const timer=setTimeout(()=>reject(Error("Web startup timeout")),75000);
    exited.then(()=>{clearTimeout(timer);reject(Error("Web failed to start"));});
    server.stdout.on("data",data=>{
      if(data.toString().includes("Execution Timeout Expired"))console.error("SQL Server timeout");
      for(const error of data.toString().matchAll(/fail: ([\w.]+)\[/g))console.error("Backend:",error[1]);
      if(data.toString().includes("Now listening on: http://127.0.0.1:5297")){
        clearTimeout(timer);
        resolve();
      }
    });
  });
  const suites=chatBrowser ? [["chatbot.browser.mjs"]] : chat ? [["optimization-plans.integration.mjs","--fr14"]]
    : [["optimization-plans.integration.mjs","--fr13"],["optimization-plans.browser.mjs"]];
  for(const [suite,...args] of suites){
    if(server.exitCode!==null)throw Error("Web stopped");
    const child=spawn(process.execPath,[suite,...args],
      {cwd:tests,env,stdio:"inherit",windowsHide:true});
    const [code]=await once(child,"exit");
    if(code!==0)throw Error(suite+" failed");
  }
}finally{
  server.kill();
  await exited;
  env.FR09_TEST_PASS=secret()+"X8!";
  fixture("--fr13");
}
