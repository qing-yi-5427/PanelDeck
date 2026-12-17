// Deterministic samples shared by the gallery and screenshot exporter only.
const readings=(()=>{
  const sample = {
    cpuLoad:42,cpuTemp:63,cpuClock:5400,cpuPower:86.4,cpuFan:1320,
    gpuLoad:89,gpuTemp:72,gpuClock:2790,gpuPower:362.5,gpuFan:1840,
    ramUsed:28.6,vramUsed:15.8,ramLoad:45,vramLoad:66,
    gameFps:144,gameFrameTime:6.9,gameFpsLow:112,netDownload:24.6,netUpload:3.4
  };
  const step = (t, seed) => {
    const x=Math.sin(t * 81.7 + seed*323.4)*43758.5453;
    return (x-Math.floor(x)) * 2 - 1;
  };
  function signal(t, seed) {
    return .46*Math.sin(t*.27+seed)+.29*Math.sin(t*.91+seed*3)+.25*step(t,seed);
  }
  function readings(t) {
    if (!t) return sample;
    const cpu=signal(t,3), gpu=signal(t,5), frames=signal(t,7), gameFps=Math.round(144 + frames*18);
    const ramUsed=28.6+signal(t*.03,11), vramUsed=15.8+signal(t*.05,8)*.5;
    return {
      cpuLoad:42+cpu*21,cpuTemp:63+cpu*6,cpuClock:5400+Math.round(cpu*3)*100,
      cpuPower:86.4+cpu*11,cpuFan:1320+Math.round(cpu*14)*10,
      gpuLoad:89+gpu*11,gpuTemp:72+gpu*4,gpuClock:2790+Math.round(gpu*6)*15,
      gpuPower:362.5+gpu*46,gpuFan:1840+Math.round(gpu*19)*10,
      ramUsed,vramUsed,ramLoad:ramUsed/64*100,vramLoad:vramUsed/24*100,
      gameFps,gameFrameTime:1000/gameFps,gameFpsLow:112+signal(t*.1,8)*7,
      netDownload:24.6+signal(t*2,2)*20,netUpload:3.4+signal(t*1.7,4)*2
    };
  }
  readings.companion=(t,fiveHour=false)=>{
    const now=t?new Date(t*1000):new Date(2026,11,12,21,48,36);
    const reset=(days,hour,minute)=>Math.floor(new Date(now.getFullYear(),now.getMonth(),now.getDate()+days,hour,minute).getTime()/1000);
    return {keyboardBattery:78,mouseBattery:94,codexWeeklyUsed:62,codexWeeklyReset:reset(3,9,30),
      ...(fiveHour?{codexFiveHourUsed:31,codexFiveHourReset:reset(0,now.getHours()+3,15)}:{}),
      codexForecast24h:13,codexForecast48h:24,codexPeakStartUtc:4,codexPeakEndUtc:7};
  };
  return readings;
})();
if (typeof module !== 'undefined') module.exports=readings;
