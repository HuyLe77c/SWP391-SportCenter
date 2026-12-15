import {strict as assert} from 'node:assert'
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
 for(const role of ['Coach','Receptionist','Member']){
  token=undefined
  profiles[role+'Token']=(await call('auth/login',{login:profiles[role],password})).accessToken
 }
 token=manager
 const plan=await call('plans',{name:'QA Unlimited '+suffix,price:140000,durationValue:1,durationUnit:'Month',priority:1,benefits:[{type:'GroupClass',isUnlimited:true}]})
 const buy=async(id,pl=plan)=>call('members/'+id+'/memberships',{planId:pl.planId,receivedAmount:pl.price})
 const ms=await buy(profiles.memberId)
 const sport=await call('sports',{name:'QA '+suffix})
 const cls=await call('classes',{sportId:sport.sportId,className:'QA Class '+suffix,defaultCapacity:1,defaultDurationMinutes:60})
 await call('classes/'+cls.classId+'/publish',{})
 const session=async mins=>call('class-sessions',{classId:cls.classId,startAt:new Date(Date.now()+mins*60000).toISOString(),capacity:1,coachId:profiles.CoachId})
 const a=await session(0.3)
 token=profiles.MemberToken
 const first=await call('bookings',{sessionId:a.sessionId,membershipId:ms.membershipId})
 assert.ok(first.bookingId)
 const bookingId=first.bookingId
 token=profiles.CoachToken
 const list=await call('coaches/me/students')
 assert.ok(JSON.stringify(list).includes(profiles.memberId))
 token=profiles.ReceptionistToken
 const checkin=await call('check-ins',{bookingId})
 assert.ok(JSON.stringify(checkin).includes(bookingId))
 token=profiles.CoachToken
 const early=await call('class-sessions/'+a.sessionId+'/attendance',{entries:[{bookingId,status:'Present'}]})
 assert.equal(early.status,422)
 await new Promise(resolve=>setTimeout(resolve,Math.max(0,Date.parse(a.startAt)-Date.now()+1200)))
 const attendance=await call('class-sessions/'+a.sessionId+'/attendance',{entries:[{bookingId,status:'Present'}]})
 assert.equal(attendance.status,409)
 const updated=await fetch('http://localhost:5184/api/v1/attendances/'+checkin.attendanceId,{method:'PATCH',headers:{Authorization:'Bearer '+token,'Content-Type':'application/json'},body:JSON.stringify({status:'Present',reason:'QA verify attendance',notes:'QA coach verified',checkInAt:checkin.checkInAt})})
 console.log('coach update',updated.status)
 assert.ok(updated.ok)
 const roster=await call('class-sessions/'+a.sessionId+'/attendance')
 assert.ok(JSON.stringify(roster).includes('Present'))
 const wp=await call('workout-plans',{name:'QA plan '+suffix,startDate:new Date().toISOString().slice(0,10),memberId:profiles.memberId,active:true,visibleToMember:true})
 assert.ok(wp.workoutPlanId)
 const result=await call('workout-results',{workoutPlanId:wp.workoutPlanId,memberId:profiles.memberId,performedAt:new Date().toISOString(),status:'Complete',actualDurationSeconds:3600,notes:'QA test'})
 assert.ok(result.workoutResultId)
 token=profiles.MemberToken
 assert.ok(JSON.stringify(await call('workout-results')).includes(result.workoutResultId))
 assert.ok(JSON.stringify(await call('attendances/my')).includes('Present'))
 console.log('training attendance and history OK')
 token=manager
 const member=async i=>(await call('members',{fullName:'Synthetic '+i+' '+suffix,phoneNumber:'0'+i+suffix})).memberId
 const other=await member(4)
 const m2=await buy(other)
 const b=await session(3000)
 token=profiles.ReceptionistToken
 const reserve=(sessionId,memberId,ms)=>call('bookings',{sessionId,memberId,membershipId:ms.membershipId})
 const both=await Promise.all([reserve(b.sessionId,profiles.memberId,ms),reserve(b.sessionId,other,m2)])
 assert.equal(both.filter(v=>v.status==='Confirmed').length,1)
 console.log('last seat OK')
 token=manager
 const gym=await call('plans',{name:'QA Gym '+suffix,price:120000,durationValue:1,durationUnit:'Month',priority:1,benefits:[{type:'GymAccess',isUnlimited:true}]})
 const gymId=await member(5),gymMs=await buy(gymId,gym)
 const c=await session(4500)
 token=profiles.ReceptionistToken
 assert.equal((await reserve(c.sessionId,gymId,gymMs)).status,422)
 assert.equal((await call('check-ins',{memberId:gymId})).code,'CHECKIN_BOOKING_NOT_FOUND')
 console.log('gym, booking-only check-in policy OK')
 token=manager
 const expiredId=await member(6),exp=await buy(expiredId)
 assert.ok(/^SportsCenterQA_Fix_[a-z0-9]+$/.test(db))
 assert.ok(/^[0-9a-f-]{36}$/i.test(exp.membershipId))
 const {execFileSync}=await import('node:child_process')
 execFileSync('sqlcmd',['-I','-S','localhost','-E','-C','-b','-d',db,'-Q',"SET ANSI_NULLS ON; SET ANSI_WARNINGS ON; SET ARITHABORT ON; SET QUOTED_IDENTIFIER ON; SET ANSI_PADDING ON; SET CONCAT_NULL_YIELDS_NULL ON; SET NUMERIC_ROUNDABORT OFF; IF DB_NAME() <> '"+db+"' THROW 51001,'Wrong QA DB',1; UPDATE dbo.Memberships SET StartAt=DATEADD(month,-2,SYSUTCDATETIME()), EndAt=DATEADD(month,-1,SYSUTCDATETIME()), Status='Expired' WHERE MembershipId='"+exp.membershipId+"' AND Status='Active'; IF @@ROWCOUNT<>1 THROW 51002,'Wrong fixture',1;"],{windowsHide:true,encoding:'utf8'})
 token=profiles.ReceptionistToken
 assert.equal((await reserve(c.sessionId,expiredId,exp)).status,422)
 const renewed=await call('memberships/'+exp.membershipId+'/renew',{planId:plan.planId,receivedAmount:plan.price})
 assert.equal(renewed.status,'Active')
 assert.equal((await reserve(c.sessionId,expiredId,renewed)).status,'Confirmed')
 console.log('expired, renew, book OK')
}finally{await browser?.close();api.kill();web.httpServer.close()}
