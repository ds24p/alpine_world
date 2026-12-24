const fs=require('fs'),path=require('path'),crypto=require('crypto');
const root='Assets/AdaptiveAR/SpatialAR/Reports/Milestone2F/';
const checks=JSON.parse(fs.readFileSync(root+'Preservation.json','utf8'));
const hash=file=>crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex');
function walk(dir){return fs.readdirSync(dir,{withFileTypes:true}).flatMap(e=>e.isDirectory()?walk(path.join(dir,e.name)):[path.join(dir,e.name)]);}
const oldRoot='Milestone2FBackup/AdaptiveAR';const files=walk(oldRoot);
checks.preexistingAdaptiveARFilesChecked=files.length;checks.changedPreexistingAdaptiveARFiles=files.filter(file=>{const target=path.join('Assets/AdaptiveAR',path.relative(oldRoot,file));return !fs.existsSync(target)||hash(target)!==hash(file);}).map(file=>path.relative(oldRoot,file));
checks.settingsFilesChecked=0;checks.changedSettings=[];
for(const name of ['Packages','ProjectSettings'])for(const file of walk('Milestone2FBackup/'+name)){const relative=path.relative('Milestone2FBackup',file);checks.settingsFilesChecked++;if(hash(file)!==hash(relative))checks.changedSettings.push(relative);}
const protectedComponents=Object.entries(checks).filter(([key,value])=>value&&typeof value==='object'&&'unchanged' in value);
checks.allProtectedChecksPassed=protectedComponents.every(([key,value])=>value.count>0&&value.unchanged)&&checks.changedAssets.length===0&&checks.changedSettings.length===0&&checks.changedPreexistingAdaptiveARFiles.length===0&&checks.controllerSettingsPreserved&&checks.serializedWalkingSpeed==='8';
fs.writeFileSync(root+'Preservation.json',JSON.stringify(checks,null,2));console.log(JSON.stringify({passed:checks.allProtectedChecksPassed,existingFiles:files.length,changed:checks.changedPreexistingAdaptiveARFiles,settings:checks.changedSettings},null,2));if(!checks.allProtectedChecksPassed)process.exitCode=1;
