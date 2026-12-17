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

 let finish,ready
 const hold=new Promise(ok=>{finish=ok})
 const committed=new Promise(ok=>{ready=ok})
 let submits=0
 await P.route(endpoint,async route=>{
  if(route.request().method()!=='POST')return route.continue()
  submits++
  const res=await route.fetch()
  assert.equal(res.status(),201)
  ready()
  await hold
  await route.fulfill({response:res}).catch(()=>{})
 })
 await confirm.click()
 await committed
 assert.equal(await revenue(),before+plan.price)
 await P.locator('.ant-modal:visible button.ant-btn-loading').first().waitFor()
 const refreshed=P.reload()
 await P.waitForEvent('framenavigated')
 finish()
 await refreshed
 await P.waitForLoadState('networkidle')
 assert.equal(submits,1)
 const current=await call('memberships?memberId='+profiles.cancelId)
 assert.equal((current.items??current).length,1)
 assert.equal(await revenue(),before+plan.price)
 assert.deepEqual(errors,[])
 console.log('Reload while payment response pending: one submit, one membership, one increase')
}finally{await browser?.close();api.kill();web.httpServer.close()}
