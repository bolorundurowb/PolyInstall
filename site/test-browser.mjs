import { chromium } from 'playwright';
import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import assert from 'node:assert/strict';
const mime={'.html':'text/html','.js':'text/javascript','.mjs':'text/javascript','.css':'text/css','.json':'application/json','.svg':'image/svg+xml','.png':'image/png','.wasm':'application/wasm','.woff2':'font/woff2','.txt':'text/plain'};
const server=http.createServer((req,res)=>{
 const u=new URL(req.url,'http://localhost');
 let file=path.join('dist',decodeURIComponent(u.pathname.replace(/^\/PolyInstall\//,'')));
 try{if(fs.statSync(file).isDirectory())file=path.join(file,'index.html');res.setHeader('Content-Type',mime[path.extname(file)]||'application/octet-stream');res.end(fs.readFileSync(file));}catch{res.statusCode=404;res.end('Not found');}
});
await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
const base='http://127.0.0.1:'+server.address().port+'/PolyInstall/';
const browser=await chromium.launch({executablePath:process.env.CHROME_PATH,headless:true,args:['--no-sandbox']});
fs.mkdirSync('validation/screenshots',{recursive:true});
const errors=[];
try{
 for(const [name,viewport] of [['desktop',{width:1440,height:900}],['mobile',{width:390,height:844}],['small-mobile',{width:320,height:740}]]){
  const page=await browser.newPage({viewport,hasTouch:name!=='desktop',isMobile:name!=='desktop'});
  page.on('pageerror',err=>errors.push(name+': '+err.message));
  for(const route of ['', 'getting-started/quick-start/','reference/task-actions/','reference/schema-fields/','resources/examples/','experience/wizard/']){
   const response=await page.goto(base+route);assert.equal(response.status(),200);
   await page.waitForTimeout(250);
   const dimensions=await page.evaluate(()=>({w:document.documentElement.scrollWidth,v:innerWidth}));
   assert.ok(dimensions.w<=dimensions.v+1,name+' overflow '+route+' '+JSON.stringify(dimensions));
   if(name!=='small-mobile')await page.screenshot({path:'validation/screenshots/'+name+'-'+(route.replaceAll('/','-')||'home')+'.png'});
  }
  await page.goto(base+'getting-started/quick-start/');
  assert.equal(await page.locator('h1').innerText(),'Build your first installer');
  await page.getByRole('tab',{name:'Linux / macOS'}).first().click();
  assert.ok(await page.locator('[role=tabpanel]:visible').first().isVisible());
  assert.equal(await page.getByRole('tab',{name:'Linux / macOS'}).first().getAttribute('aria-selected'),'true');
  assert.ok(await page.getByRole('button',{name:/copy/i}).first().count()); await page.context().grantPermissions(['clipboard-read','clipboard-write']); const copy=page.getByRole('button',{name:/copy/i}).first(); await copy.hover(); await copy.click(); assert.ok((await page.evaluate(()=>navigator.clipboard.readText())).length>0);
  if(name==='desktop'){
   assert.ok(await page.getByRole('navigation',{name:'Breadcrumb'}).isVisible()); await page.locator('starlight-theme-select select:visible').first().selectOption('dark'); assert.equal(await page.locator('html').getAttribute('data-theme'),'dark'); await page.screenshot({path:'validation/screenshots/desktop-dark.png'}); await page.locator('starlight-theme-select select:visible').first().selectOption('light');
   await page.getByRole('combobox',{name:'Documentation version'}).selectOption('/PolyInstall/versions/3.1.0/');
   await page.waitForURL('**/versions/3.1.0/');
   await page.goto(base+'#schema-wizard-steps');await page.waitForURL('**/reference/wizard-steps/#wizard_steps-entries');
  }else{
   await page.locator('button.sl-menu-button').click();
   await page.locator('summary').filter({hasText:/^Reference$/}).first().click(); assert.ok(await page.getByRole('link',{name:'Diagnostic codes',exact:true}).first().isVisible());
   await page.getByRole('link',{name:'Diagnostic codes',exact:true}).first().click();
   await page.waitForURL('**/reference/diagnostics/');
  }
  await page.goto(base);
  await page.getByRole('button',{name:/search/i}).first().click();
  const input=page.locator('input.pagefind-ui__search-input');
  await input.fill('PI204');
  await page.waitForTimeout(1500);
  assert.ok(await page.locator('.pagefind-ui__result').count(),name+' search returned no results');
  await page.screenshot({path:'validation/screenshots/'+name+'-search.png'});
  console.log(name+' passed: navigation, search, platform tabs, responsive layout, copy control');
  await page.close();
 }
 assert.deepEqual(errors,[]);
}finally{await browser.close();server.close();}






