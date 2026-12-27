import fs from 'node:fs';
import path from 'node:path';
import * as cheerio from 'cheerio';
const files=fs.readdirSync('dist',{recursive:true}).filter(f=>f.endsWith('.html')&&!f.startsWith('versions'));
const errors=new Set();
for(const p of files){
 const $=cheerio.load(fs.readFileSync(path.join('dist',p),'utf8'));
 const base=new URL('https://bolorundurowb.github.io/PolyInstall/'+p.replace(/\\/g,'/'));
 for(const n of $('main a[href],main img[src]')){
  const href=$(n).attr('href')||$(n).attr('src');
  const u=new URL(href,base);
  if(u.origin!==base.origin||!u.pathname.startsWith('/PolyInstall/'))continue;
  let file=path.join('dist',decodeURIComponent(u.pathname.slice('/PolyInstall/'.length)));
  if(fs.existsSync(file)&&fs.statSync(file).isDirectory())file=path.join(file,'index.html');
  if(!fs.existsSync(file)){errors.add(p+' -> '+href);continue}
  if(u.hash&&file.endsWith('.html')){
    const d=cheerio.load(fs.readFileSync(file,'utf8'));
    if(!d('[id]').toArray().some(e=>d(e).attr('id')===decodeURIComponent(u.hash.slice(1))))errors.add(p+' -> '+href);
  }
 }
}
console.log('Checked '+files.length+' HTML pages; '+errors.size+' invalid links');
console.log([...errors].join('\n'));
if(errors.size)process.exitCode=1;
