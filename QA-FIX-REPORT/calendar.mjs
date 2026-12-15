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
 browser=await chromium.launch({channel:'chrome',headless:true})
 const errors=[]
 const pages={}
 for(const role of ['Coach','Receptionist','Member','Manager']){
   const name=role==='Manager'?login:profiles[role]
   const page=await browser.newPage()
   pages[role]=page
   page.setDefaultTimeout(15000)
   page.on('pageerror',e=>errors.push(e.message.slice(0,80)))
   page.on('response',r=>{if(r.status()>=400)console.log(role,r.status(),new URL(r.url()).pathname.split('/').slice(0,4).join('/'))})
   await page.route('**/*',r=>['http://localhost:5173','http://localhost:5184'].includes(new URL(r.request().url()).origin)?r.continue():r.abort())
   await page.goto('http://localhost:5173/login')
   await page.locator('input[placeholder="name@sporthub.vn"]').fill(name)
   await page.locator('input[type=password]').fill(password)
   await page.locator('button[type=submit]').click()
   await page.waitForURL('**/'+role.toLowerCase()+'/**')
   await page.waitForLoadState('networkidle')
   assert.ok((await page.locator('body').innerText()).length>100)
   console.log('Chrome',role,new URL(page.url()).pathname)
   profiles[role+'Token']=(await call('auth/login',{login:name,password})).accessToken
 }
 token=profiles.MemberToken
 const ticket=await call('support-requests',{category:'Other',subject:'QA issue '+suffix,description:'QA synthetic member request'})
 assert.ok(ticket.supportRequestId)
 token=profiles.ReceptionistToken
 const desk=pages.Receptionist
 await desk.goto('http://localhost:5173/receptionist/support')
 await desk.getByText('QA issue '+suffix,{exact:false}).first().waitFor()
 console.log('ticket visible to desk')
 const path='support-requests/'+ticket.supportRequestId
 await call(path+'/assign',{employeeId:profiles.ReceptionistId})
 await call(path+'/replies',{body:'QA staff response'})
 token=profiles.MemberToken
 const detail=await call(path)
 assert.ok(JSON.stringify(detail).includes('QA staff response'))
 const p=pages.Member
 await p.goto('http://localhost:5173/member/notices')
 await p.waitForLoadState('networkidle')
 const unread=async()=>{const v=await call('notifications/unread-count');return v.unreadCount??v.count??v}
 const n=await unread()
 console.log('unread before',Number(n))
 assert.ok(n>0)
 const button=p.getByText('Đánh dấu tất cả đã đọc',{exact:true}).first()
 await p.route('**/notifications/read-all',r=>r.fulfill({status:500,json:{message:'QA failure'}}),{times:1})
 var RES = await Promise.all([p.waitForResponse(r=>r.url().endsWith('/notifications/read-all') && r.request().method()==='POST'),button.click()])
 console.log('mark response',RES[0].status())
 await p.waitForLoadState('networkidle')
 assert.equal(await unread(),n)
 assert.ok(!(await p.locator('body').innerText()).includes('Đã đánh dấu toàn bộ thông báo là đã đọc'))
 console.log('failed acknowledgement did not mark read')
 var RES = await Promise.all([p.waitForResponse(r=>r.url().endsWith('/notifications/read-all') && r.request().method()==='POST'),button.click()])
 console.log('mark response',RES[0].status())
 await p.waitForLoadState('networkidle')
 await p.reload()
 await p.waitForLoadState('networkidle')
 assert.equal(await unread(),0)
 console.log('read-all persisted after reload')
 token=manager
 const closed=await call(path+'/status',{status:'Closed'})
 assert.equal(closed.status,'Closed')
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
 for(const [role,route] of [['Coach','coach/schedule'],['Member','member/schedule']]){
 const page=pages[role]
 await page.goto('http://localhost:5173/'+route)
 await page.waitForLoadState('networkidle')
 const cell=page.locator('td').filter({hasText:'QA Class '+suffix})
 if(!await cell.count()) await page.getByText('Chuyển đến tuần có lịch',{exact:true}).first().click()
 await cell.first().waitFor()
 if(role==='Member' && await cell.count()===2){
 assert.ok((await cell.first().innerText()).includes('Chưa đặt'))
 assert.ok((await cell.last().innerText()).includes('Đã đặt'))
 await page.locator('label').filter({hasText:'Hiện cả các buổi chưa đặt'}).getByRole('switch').click()
 }
 assert.equal(await cell.count(),role==="Coach"?2:1)
 const header=await cell.evaluateAll(tds=>tds.map(td=>td.closest('table').querySelectorAll('th')[td.cellIndex].innerText).join(' '))
 const expected=new Intl.DateTimeFormat('en-GB',{timeZone:'Asia/Ho_Chi_Minh'}).format(new Date(start(2)))
 console.log(role,header.replaceAll('\n',' '),expected,await cell.last().innerText().then(t=>t.includes('15:00')))
 assert.ok(header.includes(expected))
 assert.ok(!header.includes(new Intl.DateTimeFormat('en-GB',{timeZone:'Asia/Ho_Chi_Minh'}).format(new Date(start(1)))))
 assert.ok((await cell.last().innerText()).includes('15:00'))
 }
 console.log('schedule conflict, move and notification OK')
 assert.deepEqual(errors,[])
}finally{await browser?.close();api.kill();web.httpServer.close()}
