const fs=require('fs'),path=require('path'),crypto=require('crypto');
const root='Assets/AdaptiveAR/SpatialAR/Reports/EnvironmentalPolish/';
const backup='EnvironmentalPolishBackup-20261206-131543';
const hash=p=>crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex');
const walk=p=>fs.readdirSync(p,{withFileTypes:true}).flatMap(e=>e.isDirectory()?walk(path.join(p,e.name)):[path.join(p,e.name)]);
const scene='Assets/Alpine/PhaseB/Generated/Full-20261203-133013/AlpineHikingWorld.unity';
function docs(p){return new Map(fs.readFileSync(p,'utf8').split(/(?=^--- !u!)/m).map(d=>[d.match(/^--- !u!\d+ &(\d+)/)?.[1],d.trim()]).filter(([id])=>id));}
const a=docs(path.join(backup,scene)),b=docs(scene),checks={backup,scene};
const protectedClasses=['Alpine.HikingSignpost','Alpine.PhaseB.HikingNetwork','Alpine.TrailGraph','Alpine.Expansion.ExpandedWorld','AdaptiveAR.Exploration.HikingFirstPersonController','AdaptiveAR.Exploration.GroundedPlayerSpawn','AdaptiveAR.Exploration.HikingSpawnPoint','AdaptiveAR.Spatial.DestinationNavigation','AdaptiveAR.Spatial.InformationDensityController','AdaptiveAR.Spatial.UnifiedInformationPresenter','AdaptiveAR.Spatial.SpatialAnnotationPresenter','AdaptiveAR.Spatial.SpatialAnnotationPlacement','AdaptiveAR.Spatial.OffTrailMonitor','AdaptiveAR.Spatial.TrailMovementConstraint','AdaptiveAR.Spatial.WeatherOutlookView','AdaptiveAR.AlpineAdapter.AlpineRoutingAdapter'];
checks.components=[...protectedClasses.map(name=>({name,docs:[...a].filter(([id,d])=>d.includes('::'+name+'\n')||d.includes('::'+name+'\r\n'))})),...[218,154,104,108,20,143].map(type=>({name:'Unity class '+type,docs:[...a].filter(([id,d])=>d.startsWith('--- !u!'+type+' &'))}))].map(c=>({name:c.name,count:c.docs.length,unchanged:c.docs.every(([id,d])=>b.get(id)===d)}));
const allowed=new Set(['Assets/AdaptiveAR/SpatialAR/Runtime/SpatialAnnotationPresenter.cs','Assets/AdaptiveAR/SpatialAR/Runtime/MinimalARWidgets.cs','Assets/AdaptiveAR/SpatialAR/Runtime/SpatialAnnotationPlacement.cs','Assets/AdaptiveAR/SpatialAR/Runtime/UnifiedInformationPresenter.cs','Assets/AdaptiveAR/SpatialAR/Runtime/EnvironmentalGazeTargeting.cs']);
const protectedFiles=[...walk(path.join(backup,'Packages')),...walk(path.join(backup,'ProjectSettings')),...walk(path.join(backup,'Assets/AdaptiveAR')),...walk(path.join(backup,'Assets/Alpine'))].filter(p=>!p.endsWith('.unity'));
checks.filesChecked=protectedFiles.length;checks.intentionalPresentationChanges=[];checks.unexpectedChanges=[];
for(const p of protectedFiles){const relative=path.relative(backup,p).replaceAll('\\','/');if(!fs.existsSync(relative)||hash(p)!==hash(relative)){if(allowed.has(relative))checks.intentionalPresentationChanges.push(relative);else checks.unexpectedChanges.push(relative);}}
checks.passed=checks.components.every(c=>c.count>0&&c.unchanged)&&checks.unexpectedChanges.length===0;
fs.writeFileSync(root+'Preservation.json',JSON.stringify(checks,null,2));console.log(JSON.stringify({passed:checks.passed,files:checks.filesChecked,intentional:checks.intentionalPresentationChanges,unexpected:checks.unexpectedChanges,components:checks.components},null,2));if(!checks.passed)process.exitCode=1;
