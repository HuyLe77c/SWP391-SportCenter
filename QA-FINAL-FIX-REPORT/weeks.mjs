import {pathToFileURL} from 'node:url'
import {readFile} from 'node:fs/promises'
import {strict as assert} from 'node:assert'
const {chromium}=await import(pathToFileURL(resolve(process.env.TEMP,'sportfix-browser/node_modules/playwright-core/index.mjs')))
let browser
import {spawn} from 'node:child_process'
import {randomUUID} from 'node:crypto'
import {preview} from '../FE/node_modules/vite/dist/node/index.js'
import {resolve} from 'node:path'
const login='qa'+randomUUID()+'@example.test', password=randomUUID()+'Qa!'
const db=process.env.SPORTFIX_QA_DB
if (!/^SportsCenterQA_Fix_[a-z0-9]+$/.test(db)) throw Error('SPORTFIX_QA_DB must name a dedicated local QA database')
const env={...process.env,ASPNETCORE_ENVIRONMENT:'Production',ASPNETCORE_URLS:'http://localhost:5184',ConnectionStrings__SportsCenterManagement:'Server=localhost;Database='+db+';Integrated Security=true;TrustServerCertificate=true',Jwt__SigningKey:randomUUID()+randomUUID(),Seed__Enabled:'true',Seed__AdminEmail:login,Seed__AdminPassword:password,HttpsRedirection__Enabled:'false',Ai__Enabled:'false',SePay__Enabled:'false',Email__MailjetApiKey:'',Email__MailjetSecretKey:'',Smtp__Host:'',Email__Provider:'Logging',Mailjet__ApiKey:'',Mailjet__SecretKey:''}
const web=await preview({root:resolve('FE'),configFile:false,preview:{host:'localhost',port:5173,strictPort:true}})
const api=spawn('dotnet',['bin/Debug/net10.0/SportsCenterManagement.Api.dll'],{cwd:resolve('BE/src/SportsCenterManagement.Api'),env,windowsHide:true})
let token
async function call(path,body,key=randomUUID(),quiet=false){
 const r=await fetch('http://localhost:5184/api/v1/'+path,{headers:{Origin:'http://localhost:5173','Content-Type':'application/json','Idempotency-Key':key,...(token?{Authorization:'Bearer '+token}:{})},method:body?'POST':'GET',body:JSON.stringify(body)})
 const json=await r.json().catch(()=>({})), d=json.data??json
 if(!quiet||!r.ok)console.log(path.split('?')[0],r.status,json.code??'',d.status??'',d.amount??'',d.items?.length??d.length??'',json.meta?.totalCount??d.totalCount??'',path==='auth/login'?r.headers.get('access-control-allow-origin'):'')
 return d
}
try{
 await new Promise((ok,fail)=>{
 const timer=setTimeout(()=>fail(Error('Startup timeout')),30000)
 api.stdout.on('data',s=>{if(String(s).includes('Now listening')){clearTimeout(timer);ok()}})
 api.stderr.on('data',s=>console.log(String(s).split('\n')[0].slice(0,160)))
 api.once('exit',()=>{clearTimeout(timer);fail(Error('API exit'))})
 })
 token=(await call('auth/login',{login,password})).accessToken
 if(!token) throw Error('Login failed')
 const manager=token
 const suffix=String(Math.floor(Math.random()*90000000)+10000000)
 const profiles={}
 for(const [i,role] of ['Member','Coach','Receptionist'].entries()){
   const info={fullName:'Test '+role+' '+suffix,email:randomUUID()+'@example.test',phoneNumber:'0'+i+suffix}
   if(role==='Member'){
      const m=await call('members',info)
      assert.ok(m.memberId)
      profiles.memberId=m.memberId
      const u=await call('members/'+m.memberId+'/account',{password})
      assert.ok(u.userId)
   }else{
      const employee=await call('employees',{...info,role,position:role,password})
      assert.ok(employee.employeeId)
      profiles[role+'Id']=employee.employeeId
   }
   profiles[role]=info.email
 }
 profiles.MemberToken=(await call('auth/login',{login:profiles.Member,password})).accessToken
 const plan=await call('plans',{name:'QA Week '+suffix,price:130000,durationValue:1,durationUnit:'Month',priority:1,benefits:[{type:'GroupClass',weeklyLimit:1,isUnlimited:false}]})
 const key=randomUUID(), url='members/'+profiles.memberId+'/memberships', body={planId:plan.planId,receivedAmount:plan.price}
 const rev=async()=> (await call('reports/revenue')).collectedAmount
 const before=await rev()
 const lost=await fetch('http://localhost:5184/api/v1/'+url,{method:'POST',headers:{'Content-Type':'application/json','Idempotency-Key':key,Authorization:'Bearer '+manager},body:JSON.stringify(body)})
 assert.ok(lost.ok)
 await lost.body.cancel()
 const ms=await call(url,body,key)
 assert.equal(ms.status,'Active')
 assert.equal(await rev(),before+plan.price)
 assert.equal(ms.benefits[0].weeklyLimit,1)
 const receipt=await call('receipts/'+ms.paymentId)
 assert.ok(receipt.receiptId || receipt.receiptNumber || receipt.paymentId)
 console.log('membership + receipt + response loss replay OK')
 const sport=await call('sports',{name:'QA '+suffix})
 const cls=await call('classes',{sportId:sport.sportId,className:'QA Class '+suffix,defaultCapacity:1,defaultDurationMinutes:60})
 await call('classes/'+cls.classId+'/publish',{})
 const date=new Date()
 date.setUTCDate(date.getUTCDate()+8-date.getUTCDay());date.setUTCHours(8,0,0,0)
 const start=i=>new Date(date.getTime()+i*86400000).toISOString()
 const session=i=>call('class-sessions',{classId:cls.classId,startAt:start(i),capacity:1,coachId:profiles.CoachId})
 const a=await session(0),b=await session(1)
 assert.ok(a.sessionId && b.sessionId)
 token=profiles.MemberToken
 const reserve=s=>call('bookings',{sessionId:s.sessionId,membershipId:ms.membershipId})
 const first=await reserve(a)
 assert.ok(first.bookingId)
 assert.equal((await reserve(b)).status,422)
 assert.equal((await call('bookings/'+first.bookingId+'/cancel',{reason:'QA release'})).status,'Cancelled')
 const next=await reserve(b)
 assert.ok(next.bookingId)
 console.log('weekly limit cancellation and rebooking OK')
 token=manager
 const move=t=>call('class-sessions/'+b.sessionId+'/reschedule',{startAt:start(t),reason:'QA schedule change'})
 const conflict=await move(0)
 assert.ok([409,422].includes(conflict.status))
 assert.equal((await move(2)).sessionId,b.sessionId)
 token=profiles.MemberToken
 const notes=await call('notifications?type=NOTI-007')
 assert.equal((notes.items??notes).length,1)

 token=manager
 const second=await session(7)
 token=profiles.MemberToken
 const held=await reserve(second)
 assert.ok(held.bookingId)
 token=manager
 const denied=await move(8)
 assert.ok([409,422].includes(denied.status))
 token=profiles.MemberToken
 assert.equal((await reserve(a)).status,422)
 assert.equal((await call('bookings/'+held.bookingId+'/cancel',{reason:'QA release second week'})).status,'Cancelled')
 token=manager
 assert.equal((await move(8)).sessionId,b.sessionId)
 assert.equal((await move(8)).sessionId,b.sessionId)
 token=profiles.MemberToken
 assert.ok((await reserve(a)).bookingId)
 assert.equal((await reserve(second)).status,422)
 const updates=await call('notifications?type=NOTI-007')
 assert.equal((updates.items??updates).length,2)
 console.log('weekly move denied into full week, allowed after cancellation, usage moved, two notices for two changes')
}finally{await browser?.close();api.kill();web.httpServer.close()}
