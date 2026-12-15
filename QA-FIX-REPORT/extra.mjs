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
 token=manager
 const total=(await call('reports/members')).totalMembers
 const second=await call('members?page=2&pageSize=100')
 const names=second.items??second
 const name=names.at(-1).fullName
 assert.ok(total>100)
 const mgr=pages.Manager
 await mgr.reload()
 await mgr.waitForLoadState('networkidle')
 assert.ok((await mgr.locator('body').innerText()).includes(total+' hội viên tổng'))
 const receptionist=pages.Receptionist
 await receptionist.goto('http://localhost:5173/receptionist/members')
 await receptionist.waitForLoadState('networkidle')
 await receptionist.getByText(String(total),{exact:true}).first().waitFor()
 await receptionist.getByPlaceholder('Tìm hội viên theo',{exact:false}).fill(names.at(-1).phoneNumber)
 await receptionist.getByText(name,{exact:true}).first().waitFor()
 console.log('dashboard and receptionist total + page 2 search',total)
 await mgr.goto('http://localhost:5173/manager/users')
 await mgr.waitForLoadState('networkidle')
 await mgr.getByPlaceholder('Tìm theo họ tên',{exact:false}).fill(names.at(-1).phoneNumber)
 await mgr.getByText(name,{exact:true}).first().waitFor()
 const [file]=await Promise.all([mgr.waitForEvent('download'),mgr.getByText('Xuất CSV',{exact:true}).first().click()])
 assert.ok((await readFile(await file.path(),'utf8')).includes(name))
 console.log('manager page 2 search + export OK')
 await mgr.route('**/reports/revenue*',r=>r.fulfill({status:500,json:{message:'QA failure'}}))
 await mgr.goto('http://localhost:5173/manager/dashboard')
 await mgr.getByText('Chưa tải đủ báo cáo',{exact:false}).waitFor()
 assert.ok(await mgr.getByRole('button',{name:'Xuất báo cáo CSV'}).isDisabled())
 console.log('dashboard API error, export disabled OK')
 await mgr.unroute('**/reports/revenue*')
 await mgr.goto('http://localhost:5173/manager/audit-logs')
 await mgr.waitForLoadState('networkidle')
 const [auditFile]=await Promise.all([mgr.waitForEvent('download'),mgr.getByText('Xuất CSV',{exact:true}).first().click()])
 const auditRows=(await readFile(await auditFile.path(),'utf8')).trim().split(/\r?\n/)
 const auditAPI=await fetch('http://localhost:5184/api/v1/audit-logs?page=1&pageSize=100',{headers:{Authorization:'Bearer '+manager}})
 const result=await auditAPI.json()
 const auditTotal=result.meta?.totalCount??result.totalCount??result.data?.totalCount
 console.log('audit API and CSV',auditTotal,auditRows.length-1)
 assert.equal(auditRows.length-1,auditTotal)
 assert.ok(!auditRows.some(r=>r.includes('IP:')))
 await mgr.setViewportSize({width:390,height:844})
 await mgr.getByPlaceholder('Tìm theo người',{exact:false}).fill('QA_NO_MATCH')
 await mgr.getByText('Xuất CSV',{exact:true}).first().waitFor()
 assert.ok(await mgr.getByRole('button',{name:'Xuất CSV'}).isDisabled())
 console.log('mobile empty filter OK')
 assert.deepEqual(errors,[])
}finally{await browser?.close();api.kill();web.httpServer.close()}
