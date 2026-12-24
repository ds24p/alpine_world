// Read-only scene/component and asset verification. Run from project root with node.
const fs=require('fs'),crypto=require('crypto');
const root='Assets/AdaptiveAR/SpatialAR/Reports/Milestone2B/';
const before=fs.readFileSync('Assets/AdaptiveAR/SpatialAR/Backups/Before2B-20261203/AlpineHikingWorld-Before2B.unity.txt','utf8');
const after=fs.readFileSync('Assets/Alpine/PhaseB/Generated/Full-20261203-133013/AlpineHikingWorld.unity','utf8');
function docs(text){const map=new Map();for(const d of text.split(/(?=^--- !u!)/m)){const m=d.match(/^--- !u!(\d+) &(\d+)/);if(m)map.set(m[2],d.trim());}return map;}
const a=docs(before),b=docs(after),checks={};
for(const [type,name] of [[218,'Terrain'],[154,'TerrainCollider'],[104,'RenderSettings'],[108,'Light'],[20,'Camera'],[143,'CharacterController']]){const selected=[...a].filter(([id,d])=>d.startsWith('--- !u!'+type+' &'));checks[name]={count:selected.length,unchanged:selected.every(([id,d])=>b.get(id)===d)};}
for(const name of ['Alpine.PhaseB.HikingNetwork','Alpine.TrailGraph','Alpine.Expansion.ExpandedWorld','AdaptiveAR.Exploration.HikingFirstPersonController','AdaptiveAR.Exploration.GroundedPlayerSpawn','AdaptiveAR.Exploration.HikingSpawnPoint']){const selected=[...a].filter(([id,d])=>d.includes('::'+name+'\n')||d.includes('::'+name+'\r\n'));checks[name]={count:selected.length,unchanged:selected.every(([id,d])=>b.get(id)===d)};}
checks.changedSceneDocuments=[...a].filter(([id,d])=>b.get(id)!==d).map(([id,d])=>({id,class:d.match(/m_EditorClassIdentifier: ([^\r\n]+)/)?.[1]??d.split('\n')[0]}));
checks.addedSceneDocuments=[...b.keys()].filter(id=>!a.has(id)).length;
const baseline=JSON.parse(fs.readFileSync(root+'AssetBaseline.json','utf8').replace(/^\uFEFF/,''));
checks.assetFilesChecked=baseline.files.length;checks.changedAssets=baseline.files.filter(e=>crypto.createHash('sha256').update(fs.readFileSync(e.path)).digest('hex').toUpperCase()!==e.hash.replaceAll('-','').toUpperCase()).map(e=>e.path);
fs.writeFileSync(root+'Preservation.json',JSON.stringify(checks,null,2));console.log(JSON.stringify(checks,null,2));
