const signalR = require('../Frontend/node_modules/@microsoft/signalr');
const {randomUUID}=require('node:crypto');
const fs=require('node:fs');
const base='http://localhost:5080', N=200, total=1200;
const connections=[], sent=new Map(), seen=new Set(), lat=[];
let duplicates=0, errors=0, disconnected=0;
async function post(path,body,token){const r=await fetch(base+path,{method:'POST',headers:{'Content-Type':'application/json',...(token?{Authorization:'Bearer '+token}:{})},body:JSON.stringify(body)});if(!r.ok)throw Error(path+' '+r.status+' '+await r.text());return r.json();}
const login=username=>post('/api/v1/auth/login',{username,password:'Nabd123!'});
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function main(){try{
const admin=await login('test1');const room=await post('/api/v1/loadtest/prepare',{name:'LoadTest-'+randomUUID()},admin.token);
for(let offset=0;offset<N;offset+=20){await Promise.all(Array.from({length:20},async(_,j)=>{const i=offset+j;const auth=await login('load'+(i+1));const c=new signalR.HubConnectionBuilder().withUrl(base+'/hubs/nabd',{accessTokenFactory:()=>auth.token}).configureLogging(signalR.LogLevel.Error).build();connections[i]=c;c.onclose(()=>disconnected++);c.on('MessageReceived',m=>{if(m.roomId!==room.id||!sent.has(m.clientId))return;const k=i+':'+m.clientId;if(seen.has(k)){duplicates++;return;}seen.add(k);lat.push(performance.now()-sent.get(m.clientId));});await c.start();await c.invoke('JoinRoom',room.id);}));console.log('Connected',offset+20);}
const start=performance.now(), pending=[];for(let i=0;i<total;i++){await sleep(Math.max(0,start+i*50-performance.now()));const id=randomUUID();sent.set(id,performance.now());pending.push(connections[i%N].invoke('SendMessage',room.id,id,'Load '+i).catch(e=>{errors++;console.error(String(e));}));}await sleep(Math.max(0,start+60000-performance.now()));await Promise.all(pending);await sleep(5000);lat.sort((a,b)=>a-b);const p95=lat.length?lat[Math.ceil(lat.length*.95)-1]:null;const result={roomId:room.id,connections:N,plannedMessages:total,sendErrors:errors,expectedDeliveries:N*total,received:seen.size,deliveryPercent:seen.size/(N*total)*100,duplicates,missing:N*total-seen.size,p95ms:p95,disconnected,passed:errors===0&&seen.size===N*total&&duplicates===0&&disconnected===0&&p95!==null&&p95<=500};console.log(JSON.stringify(result,null,2));fs.writeFileSync(__dirname+'/load-results.json',JSON.stringify(result,null,2));if(!result.passed)process.exitCode=1;
}catch(e){console.error(e);process.exitCode=1;}finally{await Promise.allSettled(connections.map(c=>c.stop()));}}
main();
