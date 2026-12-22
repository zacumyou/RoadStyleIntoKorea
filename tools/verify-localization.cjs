const assert=require('assert'),fs=require('fs'),path=require('path');const root=path.resolve(__dirname,'..');
const en=JSON.parse(fs.readFileSync(path.join(root,'lang/en-US.json'),'utf8')),ko=JSON.parse(fs.readFileSync(path.join(root,'lang/ko-KR.json'),'utf8'));
assert.deepEqual(Object.keys(en).sort(),Object.keys(ko).sort());
const signLabel='Options.OPTION[RoadStyleIntoKorea.RoadStyleIntoKorea.Mod.Settings.AutoTrafficSigns]';
const noHelp=signLabel.replace('OPTION[','OPTION_DESCRIPTION[');
const valid=(key,value)=>typeof value==='string'&&(value.trim().length>0||(key===noHelp||key===noHelp.replace('AutoTrafficSigns','AutoPaving'))&&value==='');
for(const locale of [en,ko])for(const [key,value]of Object.entries(locale))assert(valid(key,value),key);
const catalog=JSON.parse(fs.readFileSync(path.join(root,'localization/ui.json'),'utf8'));for(const [key,v]of Object.entries(catalog)){assert.equal(en[key],v.en,key);assert.equal(ko[key],v.ko,key);}
for(const file of ['index.tsx','brush-hint.tsx','road-signs.tsx','style-presets.tsx']){const source=fs.readFileSync(path.join(root,'ui/src',file),'utf8');for(const m of source.matchAll(/\bt\(["']([^"']+)["']\)/g))assert(en[m[1]],file+': '+m[1]);}
for(const prefix of ['RSIK.UI.Tool.','RSIK.UI.Sign.'])assert.equal(Object.keys(en).filter(k=>k.startsWith(prefix)).length,Object.keys(catalog).filter(k=>k.startsWith(prefix)).length);
assert(en['Options.OPTION[RoadStyleIntoKorea.RoadStyleIntoKorea.Mod.Settings.Crosswalks]']);
for(const [locale,data]of [['en-US',en],['ko-KR',ko]])fs.writeFileSync(path.join(root,'lang',locale+'.json'),JSON.stringify(data,null,2)+'\n');
console.log('PASS: '+Object.keys(en).length+' matching native/exported translation keys, UI references and settings IDs');
const languages=fs.readdirSync(path.join(root,'lang')).filter(name=>name.endsWith('.json')).map(name=>path.basename(name,'.json')).filter(id=>id!=='en-US'&&id!=='ko-KR');
const tokens=s=>(s.match(/\b(?:Shift|Ctrl|Alt)\+[A-Za-z]|\b(?:RSIK|TLIK)\b|[0-9]+(?:[.,][0-9]+)*|\{[^}]*\}/g)||[]).sort();
for(const language of languages){
 const data=JSON.parse(fs.readFileSync(path.join(root,'lang',language+'.json'),'utf8'));
 assert.deepEqual(Object.keys(data).sort(),Object.keys(en).sort(),language+': keys');
 for(const [key,value] of Object.entries(data)){
  assert(valid(key,value),language+': '+key);
  assert(!/ZXQ\s*\d+|QXZ|\[\d{4}\]/i.test(value),language+': draft token in '+key);
  if(key==='RSIK.Menu.Language'){assert.equal(value,language);continue;}
  assert.deepEqual(tokens(value),tokens(en[key]),language+': tokens in '+key);
  assert.equal(value.match(/^\s*/)[0],en[key].match(/^\s*/)[0],language+': leading space '+key);
  assert.equal(value.match(/\s*$/)[0],en[key].match(/\s*$/)[0],language+': trailing space '+key);
 }
 console.log('PASS: '+language+' '+Object.keys(data).length+' keys, shortcuts, numbers and status fragments');
}

