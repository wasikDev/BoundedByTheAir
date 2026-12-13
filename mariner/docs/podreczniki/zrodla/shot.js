const {chromium}=require('playwright');const fs=require('fs');
(async()=>{const [url,out]=process.argv.slice(2);const b=await chromium.launch({args:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader']});
const p=await b.newPage({viewport:{width:+(process.env.W||1600),height:+(process.env.H||1000)}});p.on('console',m=>console.log('C:',m.text()));p.on('pageerror',e=>console.log('E:',e.message));
await p.goto('http://localhost:8765/'+url);await p.waitForFunction('window.__done',null,{timeout:180000});
await p.waitForTimeout(500);
const info=await p.evaluate(()=>({info:window.__info,pts:window.__pts}));
const c=await p.$('canvas');await c.screenshot({path:out});fs.writeFileSync(out.replace('.png','.json'),JSON.stringify(info));console.log(JSON.stringify(info.info));await b.close();})();
