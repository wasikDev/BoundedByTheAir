const {chromium}=require('playwright');
(async()=>{const [inp,out,png]=process.argv.slice(2);const b=await chromium.launch();const p=await b.newPage({viewport:{width:600,height:800}});
await p.goto('file://'+inp);await p.evaluate(()=>document.fonts.ready);await p.waitForTimeout(500);
const of=await p.evaluate(()=>[...document.querySelectorAll('.page')].map((s,i)=>{let m=0;for(const e of s.querySelectorAll('*')){if(e.closest('.ftr'))continue;const r=e.getBoundingClientRect();m=Math.max(m,r.bottom-s.getBoundingClientRect().top)}return [i+1,Math.round(m/3.78)]}).filter(x=>x[1]>197));
console.log('przepelnione (nr, mm):',JSON.stringify(of));
await p.pdf({path:out,preferCSSPageSize:true,printBackground:true});await b.close();})();
