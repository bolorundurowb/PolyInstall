import fs from 'node:fs';
import path from 'node:path';
const nav=JSON.parse(fs.readFileSync('navigation.json','utf8'));
const base='https://bolorundurowb.github.io/PolyInstall/';
let index='# PolyInstall documentation v3.2.0\n\nPolyInstall packages application files into self-contained installers using a YAML manifest.\n\n- [JSON Schema]('+base+'schema/v1.json)\n- [Quick start]('+base+'getting-started/quick-start/)\n';
fs.mkdirSync('public/markdown',{recursive:true});
for(const group of nav){index+='\n## '+group.label+'\n\n';for(const item of group.items){const source='src/content/docs/'+item.slug+'.md';const result='public/markdown/'+item.slug+'.md';fs.mkdirSync(path.dirname(result),{recursive:true});if(fs.existsSync(source))fs.copyFileSync(source,result);else {const mdx=fs.readFileSync(source+'x','utf8').replace(/^import .*\r?\n/gm,'').replace(/<Tabs[^>]*>|<\/Tabs>|<\/TabItem>/g,'').replace(/<TabItem label="([^"]+)">/g,'**'+'$'+'1**');fs.writeFileSync(result,mdx);}index+='- ['+item.label+']('+base+'markdown/'+item.slug+'.md)\n';}}
fs.writeFileSync('public/llms.txt',index);


