const fs=require('fs');
const root='Assets/AdaptiveAR/SpatialAR/Reports/Milestone2E/';
const report={files:[],checks:{}};
for(const name of ['ResearchValidation.jsonl','FinalRegression.jsonl','NativeWheel.jsonl']){
 const records=fs.readFileSync(root+name,'utf8').trim().split(/\r?\n/).filter(Boolean).map(JSON.parse);
 const trails=records.filter(e=>e.eventType==='TRAIL_DEPARTURE'||e.eventType==='TRAIL_RETURN');
 report.files.push({name,records:records.length,allDevelopment:records.filter(e=>e.eventType!=='SESSION_START'&&e.eventType!=='STUDY_DISCLOSURE').every(e=>e.developerTriggered),trailEvents:trails.map(e=>({type:e.eventType,distance:e.nearestCorridorDistance,duration:e.offTrailDurationSeconds,warning:e.offTrailWarningDisplayed})),types:[...new Set(records.map(e=>e.eventType))]});
 if(name==='FinalRegression.jsonl'){
  report.checks.departureAndReturn=trails.some(e=>e.eventType==='TRAIL_DEPARTURE'&&e.offTrailWarningDisplayed&&e.nearestCorridorDistance>0)&&trails.some(e=>e.eventType==='TRAIL_RETURN'&&!e.offTrailWarningDisplayed&&e.offTrailDurationSeconds>0);
  report.checks.noPerFrameTrailSpam=trails.length===2;
  const outlook=records.flatMap(e=>e.presentedInformation?.annotations??[]).filter(e=>e.id==='weather-outlook'&&e.disposition==='Visible');
  report.checks.weatherExposureMatchesColumns=outlook.every(e=>e.fields.includes('upcomingHours:5')?e.text.includes('+5 h'):e.fields.includes('upcomingHours:2')?!e.text.includes('+3 h'):false);
 }
 if(name==='ResearchValidation.jsonl'){
  report.checks.realPreferenceInfluence=records.some(e=>e.eventType==='AUTOMATIC_DENSITY_CHANGE'&&e.sessionPreferenceOffset===1&&e.candidateDensity===4&&e.density===4);
  report.checks.overrideRecorded=records.some(e=>e.eventType==='MANUAL_DENSITY_CORRECTION'&&e.manualOverrideActive);
 }
 if(name==='NativeWheel.jsonl'){
  report.nativeInputs=records.filter(e=>e.eventType==='DENSITY_SCROLL_INPUT').map(e=>({mode:e.mode,density:e.density,reason:e.reason}));
  const inputs=report.nativeInputs.slice(-3);report.checks.threeNativeModes=inputs.length===3&&inputs[0].mode==='Manual'&&inputs[1].mode==='UserCorrectableAutomatic'&&inputs[2].mode==='Automatic'&&inputs.every(e=>e.reason.includes('focus=True')&&e.reason.includes('cursor=Locked'));
  report.checks.nativeAutomaticRejected=records.some(e=>e.eventType==='MANUAL_DENSITY_GESTURE_REJECTED'&&e.mode==='Automatic'&&e.reason==='Automatic mode policy');
 }
}
report.passed=Object.values(report.checks).every(Boolean);fs.writeFileSync(root+'LogValidation.json',JSON.stringify(report,null,2));console.log(JSON.stringify({checks:report.checks,passed:report.passed},null,2));if(!report.passed)process.exitCode=1;
