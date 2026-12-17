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
   const signedIn=page.waitForResponse(r=>r.url().endsWith('/auth/login')&&r.request().method()==='POST')
   await page.locator('button[type=submit]').click()
   await page.waitForURL('**/'+role.toLowerCase()+'/**')
   await page.waitForLoadState('networkidle')
   assert.ok((await page.locator('body').innerText()).length>100)
   console.log('Chrome',role,new URL(page.url()).pathname)
   const payload=await (await signedIn).json()
   profiles[role+'Token']=(payload.data??payload).accessToken
 }
 const base='http://localhost:5173/'
 const plan=await call('plans',{name:'QA Desk '+suffix,price:149000,durationUnit:'Month',durationValue:1,priority:1,benefits:[{type:'GroupClass',value:10,weeklyLimit:2}]})
 const revenue=async()=> (await call('reports/revenue')).collectedAmount
 const before=await revenue()
 const P=pages.Manager
 const R=pages.Receptionist
 for(const [page,isManager] of [[P,true],[R,false]]){
  const label=isManager?'Manager':'Receptionist'
  const name='QA modal '+label+' '+suffix
  await page.goto(base+(isManager?'manager/users':'receptionist/members'))
  await page.waitForLoadState('networkidle')
  await page.getByRole('button',{name:isManager?'Thêm tài khoản':'Đăng ký hội viên mới'}).click()
  const dialog=page.getByRole('dialog')
  await dialog.getByPlaceholder(isManager?'Nguyễn Văn A':'Nguyễn Minh Anh').fill(name)
  await dialog.getByPlaceholder(isManager?'email@sporthub.vn':'anh.nguyen@gmail.com').fill(randomUUID()+'@example.test')
  await dialog.getByPlaceholder(isManager?'0901234567':'0909 888 777').fill((isManager?'07':'08')+suffix)
  await dialog.locator('.ant-select').last().click()
  await page.locator('.ant-select-item-option').filter({hasText:plan.name}).first().click()
  const response=page.waitForResponse(r=>r.url().endsWith('/members')&&r.request().method()==='POST')
  await dialog.getByRole('button',{name:isManager?'Tạo tài khoản':'Tạo hội viên'}).click()
  const m=await (await response).json()
  const id=(m.data??m).memberId
  assert.ok(id)
  await page.getByRole('button',{name:'Để sau'}).click()
  assert.equal(await revenue(),before)
  const histories=await call('memberships?memberId='+id)
  assert.equal((histories.items??histories).length,0)
  console.log(label,'profile created, payment dismissed, no membership or revenue')
  if(isManager)profiles.cancelId=id
 }
 await P.getByPlaceholder('Tìm theo họ tên',{exact:false}).fill('QA modal Manager '+suffix)
 await P.getByText('QA modal Manager '+suffix,{exact:true}).first().waitFor()
 await P.getByText('Sửa',{exact:true}).first().click()
 await P.locator('.ant-modal .ant-select').last().click()
 await P.locator('.ant-select-item-option').filter({hasText:plan.name}).first().click()
 await P.getByText('Lưu thay đổi',{exact:true}).click()
 const cash=P.getByLabel('Tiền thực nhận',{exact:true})
 const confirm=P.getByRole('button',{name:'Xác nhận số tiền đã nhận'})
 await cash.fill('149000')
 const endpoint='**/members/'+profiles.cancelId+'/memberships'
 let original
 const sent=[]
 let release
 const gate=new Promise(ok=>{release=ok})
 await P.route(endpoint,async r=>{
  sent.push(r.request().headers()['idempotency-key'])
  console.log('submit',sent.length)
  if(sent.length===1){await gate;return r.abort('internetdisconnected')}
  if(sent.length===2){
    original=r.request().postData()
    const res=await r.fetch()
    assert.equal(res.status(),201)
    return r.abort('connectionreset')
  }
  await r.continue()
 })
 await confirm.dblclick()
 release()
 await P.locator('.ant-modal .ant-alert-error').waitFor()
 await P.locator('.ant-modal:visible button.ant-btn-loading').first().waitFor({state:'hidden'})
 assert.equal(sent.length,1)
 assert.equal(await revenue(),before)
 const network=P.waitForEvent('requestfailed',r=>r.url().endsWith('/memberships')&&r.method()==='POST')
 await confirm.click()
 await network
 await P.locator('.ant-modal:visible button.ant-btn-loading').first().waitFor({state:'hidden'})
 assert.equal(await revenue(),before+plan.price)
 assert.ok(sent[0] && sent[0]===sent[1])
 await P.reload()
 await P.waitForLoadState('networkidle')
 assert.equal(await revenue(),before+plan.price)
 console.log('double click, offline before commit, retry same key, response loss and reload OK')
 const order=await call('orders',{memberId:profiles.memberId,orderType:'Membership',planId:plan.planId})
 const payment=await call('payments',{orderId:order.orderId,method:'Cash'})
 const race=await Promise.all([manager,profiles.ReceptionistToken].map(async t=>{
  const res=await fetch('http://localhost:5184/api/v1/payments/'+payment.paymentId+'/cash-confirmation',{method:'POST',headers:{Authorization:'Bearer '+t,'Idempotency-Key':randomUUID(),'Content-Type':'application/json'},body:JSON.stringify({amount:plan.price})})
  return res.status
 }))
 assert.ok(race.some(s=>s>=200&&s<300))
 assert.equal(await revenue(),before+2*plan.price)
 const rows=await call('memberships?memberId='+profiles.memberId)
 assert.equal((rows.items??rows).length,1)
 console.log('concurrent cash confirmation',race,'one new membership, one increase')
 const member=pages.Member
 await member.goto(base+'member/notices')
 await member.waitForLoadState('networkidle')
 const mark=member.getByRole('button',{name:'Đánh dấu đã đọc'}).first()
 await mark.waitFor()
 const unread=async()=>{token=profiles.MemberToken;const v=await call('notifications/unread-count');token=manager;return v.unreadCount??v.count??v}
 const count=await unread()
 await member.route('**/notifications/*/read',r=>r.fulfill({status:500,json:{message:'Lỗi kiểm thử QA'}}),{times:1})
 for (const status of [500,200]){
  const response=member.waitForResponse(r=>r.url().endsWith('/read')&&r.request().method()==='POST')
  await mark.click()
  const r=await response
  assert.ok(status===500?r.status()===500:r.ok())
  assert.equal(await unread(),status===500?count:count-1)
 }
 await member.reload()
 await member.waitForLoadState('networkidle')
 assert.equal(await unread(),count-1)
 console.log('single notice failure, retry, F5 OK')
 await P.route('**/members?*',r=>new URL(r.request().url()).searchParams.get('page')==='2'?r.fulfill({status:500,json:{message:'QA'}}):r.continue())
 await P.goto(base+'manager/users')
 await P.getByText('Không tải đủ dữ liệu.',{exact:false}).first().waitFor()
 assert.equal(await P.getByText('Xuất CSV',{exact:true}).count(),0)
 await P.unroute('**/members?*')
 await P.getByText('Thử lại',{exact:true}).first().click()
 await P.getByText('Xuất CSV',{exact:true}).first().waitFor()
 console.log('page 2 failure prevents partial export and retry works')
 for(const role of ['Manager','Coach','Receptionist','Member']){
  const page=pages[role]
  const email=role==='Manager'?login:profiles[role]
  if(role==='Coach')await page.route('**/auth/logout',async route=>{
    await new Promise(ok=>setTimeout(ok,650))
    assert.ok(!page.url().endsWith('/login'))
    await route.continue()
  },{times:1})
  await page.setViewportSize({width:role==='Member'?390:role==='Coach'?820:1400,height:910})
  await page.locator('button.ant-dropdown-trigger').last().click()
  await page.getByText('Đăng xuất',{exact:true}).last().click()
  await page.waitForURL('**/login')
  await page.waitForLoadState('networkidle')
  await page.bringToFront()
  await page.getByPlaceholder('name@sporthub.vn').fill(email)
  await page.locator('input[type=password]').fill(password)
  const logged=page.waitForResponse(r=>r.url().endsWith('/auth/login')&&r.request().method()==='POST',{timeout:30000})
  page.on('requestfailed',r=>console.log(role,'failed',new URL(r.url()).pathname.slice(0,20)))
  await page.locator('input[type=password]').press('Enter')
  await page.waitForTimeout(800)
  console.log(role,new URL(page.url()).pathname,await page.locator('.ant-form-item-explain-error').allTextContents(),errors)
  const result=await (await logged).json()
  const loginToken=(result.data??result).accessToken
  await page.waitForURL('**/'+role.toLowerCase()+'/**',{timeout:30000}).catch(async e=>{console.log(role,new URL(page.url()).pathname,(await page.locator('body').innerText()).slice(0,260),errors);throw e})
  await page.waitForLoadState('networkidle')
  if(role==='Manager'){
    const retry=await fetch('http://localhost:5184/api/v1/members/'+profiles.cancelId+'/memberships',{method:'POST',headers:{Authorization:'Bearer '+loginToken,'Idempotency-Key':sent[0],'Content-Type':'application/json'},body:original})
    assert.ok(retry.ok)
    assert.equal(await revenue(),before+2*plan.price)
    console.log('same request after relogin OK',retry.status)
  }
  console.log('relogin OK',role,page.viewportSize().width)
 }
 await P.locator('button.ant-dropdown-trigger').last().click()
 await P.getByText('Đăng xuất',{exact:true}).last().click()
 await P.waitForURL('**/login')
 await P.waitForLoadState('networkidle')
 await P.getByPlaceholder('name@sporthub.vn').fill(profiles.Member)
 await P.locator('input[type=password]').fill(password)
 await P.locator('input[type=password]').press('Enter')
 await P.waitForURL('**/member/**')
 await P.waitForLoadState('networkidle')
 const memberBody=await P.locator('body').innerText()
 assert.ok(!memberBody.includes('QA modal Manager')&&!memberBody.includes('Tổng tài khoản')&&memberBody.includes('Test Member '+suffix))
 console.log('manager to member on same tab OK')
 assert.deepEqual(errors,[])
 console.log('extended assertions complete')
}finally{await browser?.close();api.kill();web.httpServer.close()}
